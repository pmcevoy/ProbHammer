using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Rules;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Web.Pages;
using ProbHammer.Web.Services;

namespace ProbHammer.Tests.Web;

/// <summary>Exercises `_UnitBlock.cshtml`'s ability-name rendering directly against a hand-built
/// `AttachedUnitAggregateView` - specifically the `display-resolved-enhancements` visual indicator
/// (a leading "✦ " on an Enhancement-classified ability's rendered name), which lives entirely in
/// the `.cshtml`'s `AbilityDisplayName` helper. Same real-Razor-path harness as
/// `LivePlayInvulnerableSaveRenderingTests`.</summary>
public class LivePlayAbilityRenderingTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public LivePlayAbilityRenderingTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private async Task<string> RenderAsync(IReadOnlyList<AggregateAbilityEntry> abilities)
    {
        using var scope = _factory.Services.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var renderer = scope.ServiceProvider.GetRequiredService<IRazorPartialRenderer>();

        var view = new AttachedUnitAggregateView(
            Name: "Test Unit",
            IsAttachedUnit: false,
            Statlines:
            [
                new AggregateStatlineEntry(
                    ComponentName: "Test Unit",
                    StatlineName: "Test Unit",
                    Statline: new Statline(6, 4, 3, 4, 7, 1),
                    RemainingCount: 1,
                    InitialCount: 1,
                    Loadouts: [])
            ],
            Weapons: [],
            Abilities: abilities,
            Keywords: new HashSet<string>());

        var unitBlock = LivePlayModel.BuildUnitBlock(view);
        var glossary = RuleGlossary.BuildFrom([]);
        var model = new UnitBlockRenderModel(0, unitBlock, glossary);
        return await renderer.RenderAsync(httpContext, "/Pages/Shared/_UnitBlock.cshtml", model);
    }

    [Fact]
    public async Task EnhancementClassifiedAbility_RendersWithTheStarPrefix()
    {
        var enhancement = new Ability
        {
            Name = "Oathbound Exemplar", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.Enhancement
        };
        var html = await RenderAsync([new AggregateAbilityEntry("Test Unit", StatlineName: null, enhancement)]);

        html.Should().Contain("✦ Oathbound Exemplar");
    }

    [Fact]
    public async Task NonEnhancementAbility_RendersWithNoPrefix()
    {
        var intrinsic = new Ability
        {
            Name = "Righteous Zeal", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.Intrinsic
        };
        var html = await RenderAsync([new AggregateAbilityEntry("Test Unit", StatlineName: null, intrinsic)]);

        html.Should().Contain("Righteous Zeal").And.NotContain("✦");
    }

    private static List<string> RowTags(string html) =>
        System.Text.RegularExpressions.Regex.Matches(html, "<span class=\"ability-tag\">([^<]*)</span>")
            .Select(m => m.Groups[1].Value).ToList();

    [Fact]
    public async Task AnAbilityRow_ShowsItsTag_ItsName_AndAPlainTextPreviewOfItsFirstLine()
    {
        var exemplar = new Ability
        {
            Name = "Inspirational Exemplar",
            Text = "While this model is leading a unit, add 1 to [^^Objective Control^^] of **models** in that unit.\nSecond line.",
            Scope = AbilityScope.Unit, Origin = AbilityOrigin.Intrinsic
        };
        var html = await RenderAsync([new AggregateAbilityEntry("Test Unit", StatlineName: null, exemplar)]);

        html.Should().Contain("<span class=\"ability-tag\">Test Unit</span>")
            .And.Contain("<span class=\"ability-row-name\">Inspirational Exemplar</span>")
            .And.Contain("<span class=\"ability-preview\">While this model is leading a unit, add 1 to Objective Control of models in that unit.</span>");
    }

    [Fact]
    public async Task AnAbilityRow_IsASheetTrigger_NotAnInlineExpansion()
    {
        var zeal = new Ability
            { Name = "Righteous Zeal", Text = "Zeal text.", Scope = AbilityScope.Unit, Origin = AbilityOrigin.Intrinsic };
        var html = await RenderAsync([new AggregateAbilityEntry("Test Unit", StatlineName: null, zeal)]);

        html.Should().MatchRegex("<button type=\"button\" id=\"t-u0-\\d+\" class=\"ability-row\" data-sheet-target=\"p-u0-\\d+\">")
            .And.MatchRegex("<div id=\"p-u0-\\d+\" class=\"rule-popover\" hidden data-depth=\"0\"><div class=\"rule-popover-title\">Righteous Zeal</div>")
            .And.NotContain("<details class=\"ability");
    }

    [Fact]
    public async Task AComponentLessAbility_IsTaggedAll_AndListedFirst()
    {
        var vow = new Ability
            { Name = "Templar Vows", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.ArmyRule };
        var zeal = new Ability
            { Name = "Righteous Zeal", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.Intrinsic };
        var html = await RenderAsync([
            new AggregateAbilityEntry("Test Unit", StatlineName: null, zeal),
            new AggregateAbilityEntry(
                ComponentName: null, StatlineName: null, Ability: vow, ContributingComponentNames: ["Test Unit"])
        ]);

        RowTags(html).Should().Equal("All", "Test Unit");
        html.IndexOf("Templar Vows", StringComparison.Ordinal)
            .Should().BeLessThan(html.IndexOf("Righteous Zeal", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARowBoundAbility_IsTaggedWithItsEntry()
    {
        var shieldDome = new Ability
            { Name = "Shield Dome", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.OptionalGrant };
        var transport = new Ability
            { Name = "Transport", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.Intrinsic };
        var html = await RenderAsync(
        [
            new AggregateAbilityEntry("Test Unit", StatlineName: "Test Unit", shieldDome),
            new AggregateAbilityEntry("Test Unit", StatlineName: null, transport)
        ]);

        html.Should().Contain("Shield Dome").And.Contain("Transport");
        System.Text.RegularExpressions.Regex.Matches(html, "class=\"ability-row\"").Count.Should().Be(2);
    }

    [Fact]
    public async Task TwoSimultaneousComponentLessAbilities_EachGetTheirOwnRowTaggedAll()
    {
        // Regression (implementation-notes.md, "WholeUnitAbilitySpans"): two ComponentName-null
        // entries on one unit must both render, once each.
        var vow = new Ability
            { Name = "Templar Vows", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.CoreRule };
        var inboundAbility = new Ability
        {
            Name = "Faith-Fuelled Resolve", Text = "...", Scope = AbilityScope.Unit,
            Origin = AbilityOrigin.DetachmentRule
        };
        var html = await RenderAsync([
            new AggregateAbilityEntry(
                ComponentName: null, StatlineName: null, Ability: vow, ContributingComponentNames: ["Test Unit"]),
            new AggregateAbilityEntry(
                ComponentName: null, StatlineName: null, Ability: inboundAbility,
                ContributingComponentNames: ["Test Unit"])
        ]);

        RowTags(html).Should().Equal("All", "All");
        System.Text.RegularExpressions.Regex.Matches(html, ">Templar Vows</span>").Count.Should().Be(1);
        System.Text.RegularExpressions.Regex.Matches(html, ">Faith-Fuelled Resolve</span>").Count.Should().Be(1);
    }

    [Fact]
    public async Task AnAbilitySheet_NamesItsSourceInFull_AndAComponentLessOneAsWholeUnit()
    {
        var own = new Ability
            { Name = "Litanies of the Devout", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.Intrinsic };
        var inbound = new Ability
            { Name = "Faith-Fuelled Resolve", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.DetachmentRule };
        var html = await RenderAsync([
            new AggregateAbilityEntry(ComponentName: null, StatlineName: null, Ability: inbound,
                ContributingComponentNames: ["Test Unit"]),
            new AggregateAbilityEntry(ComponentName: "Test Unit", StatlineName: null, Ability: own,
                ContributingComponentNames: ["Test Unit"])
        ]);

        html.Should().Contain("<div class=\"rule-source\">Whole unit</div>")
            .And.Contain("<div class=\"rule-source\">Test Unit</div>");
    }

    [Fact]
    public async Task AComponentLessAbility_WithContributingComponentNamesSetToEveryComponent_IsNotDimmed()
    {
        // Regression: an empty ContributingComponentNames made an .All() liveness check vacuously
        // true, hiding a fully alive unit's ability.
        var inboundAbility = new Ability
        {
            Name = "Faith-Fuelled Resolve", Text = "...", Scope = AbilityScope.Unit,
            Origin = AbilityOrigin.DetachmentRule
        };
        var html = await RenderAsync([
            new AggregateAbilityEntry(
                ComponentName: null, StatlineName: null, Ability: inboundAbility,
                ContributingComponentNames: ["Test Unit"])
        ]);

        html.Should().Contain("Faith-Fuelled Resolve").And.Contain("class=\"ability-row\"").And.NotContain("is-dead");
    }

    [Fact]
    public async Task ADeadSourcesAbilityRow_RendersDimmed()
    {
        using var scope = _factory.Services.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var renderer = scope.ServiceProvider.GetRequiredService<IRazorPartialRenderer>();
        var exemplar = new Ability
            { Name = "Inspirational Exemplar", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.Intrinsic };
        var zeal = new Ability
            { Name = "Righteous Zeal", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.Intrinsic };
        var view = new AttachedUnitAggregateView(
            Name: "Crusader Squad with Marshal",
            IsAttachedUnit: true,
            Statlines:
            [
                new AggregateStatlineEntry("Marshal", "Marshal", new Statline(6, 4, 3, 5, 6, 1), 0, 1, []),
                new AggregateStatlineEntry("Crusader Squad", "Initiate", new Statline(6, 4, 3, 1, 7, 2), 5, 5, [])
            ],
            Weapons: [],
            Abilities:
            [
                new AggregateAbilityEntry("Marshal", null, exemplar),
                new AggregateAbilityEntry("Crusader Squad", null, zeal)
            ],
            Keywords: new HashSet<string>());

        var html = await renderer.RenderAsync(httpContext, "/Pages/Shared/_UnitBlock.cshtml",
            new UnitBlockRenderModel(0, LivePlayModel.BuildUnitBlock(view), RuleGlossary.BuildFrom([])));

        html.Should().MatchRegex("class=\"ability-row is-dead\"[^>]*><span class=\"ability-tag\">Marshal</span>")
            .And.MatchRegex("class=\"ability-row\"[^>]*><span class=\"ability-tag\">Crusader Squad</span>");
    }
}
