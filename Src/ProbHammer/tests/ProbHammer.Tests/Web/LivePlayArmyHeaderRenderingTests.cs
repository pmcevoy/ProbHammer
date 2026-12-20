using System.Text.RegularExpressions;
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

/// <summary>Exercises `_ArmyHeader.cshtml` against hand-built `ArmyRoster`s - roster metadata,
/// Detachment rule rows (zero/one/many rules per Detachment), the roster-wide `ArmyRule`
/// rows (including the two-simultaneous-abilities case, architecturally sound but otherwise
/// unexercised since no real captured export in the repo is Drukhari), and that the existing
/// per-unit `ArmyRule` box is unaffected. Same real-Razor-path harness as
/// `LivePlayAbilityRenderingTests`.</summary>
public class LivePlayArmyHeaderRenderingTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public LivePlayArmyHeaderRenderingTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private async Task<string> RenderAsync(string partialPath, object model)
    {
        using var scope = _factory.Services.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var renderer = scope.ServiceProvider.GetRequiredService<IRazorPartialRenderer>();
        return await renderer.RenderAsync(httpContext, partialPath, model);
    }

    private async Task<string> RenderHeaderAsync(ArmyRoster roster)
    {
        var header = LivePlayModel.BuildArmyHeader(roster);
        var glossary = RuleGlossary.BuildFrom([]);
        return await RenderAsync("/Pages/Shared/_ArmyHeader.cshtml", new ArmyHeaderRenderModel(header, glossary));
    }

    private static ArmyRoster Roster(IEnumerable<ICombatUnit> units, IEnumerable<ResolvedDetachment> detachments) =>
        new(
            name: "Sons of the Emperor",
            pointsSpent: 750,
            faction: ["Test Codex", "Test Sub-Faction"],
            detachments: detachments,
            forceDisposition: "Bringers of Fire",
            battleSize: "Incursion",
            pointsLimit: 1000,
            units: units);

    private static Unit UnitWithAbility(string name, Ability ability)
    {
        var statline = new Statline(6, 4, 3, 2, 6, 1);
        var datasheet = new Datasheet(
            name: name,
            keywords: [],
            abilities: [ability],
            statlines: [(name, statline)],
            weaponProfiles: []);

        return new Unit(datasheet, enhancements: [], modelLines: [new ModelLine(name, [], count: 1)]);
    }

    [Fact]
    public async Task HeaderRendersRosterMetadata()
    {
        var roster = Roster([], [new ResolvedDetachment("Test Detachment", [])]);

        var html = await RenderHeaderAsync(roster);

        html.Should().Contain("Sons of the Emperor");
        html.Should().Contain("Test Codex - Test Sub-Faction");
        html.Should().Contain("Incursion");
        html.Should().Contain("750").And.Contain("1000");
        html.Should().Contain("Bringers of Fire");
    }

    [Fact]
    public async Task ADetachmentRule_IsAnAbilityRowTaggedWithItsDetachment()
    {
        var detachment = new ResolvedDetachment("Marshal's Household",
            [new DetachmentRule("Faith-Fuelled Resolve", "Full text.")]);
        var roster = Roster([], [detachment]);

        var html = await RenderHeaderAsync(roster);

        // Razor HTML-encodes the apostrophe in "Marshal's Household" (@detachment.Name is a plain
        // encoded expression, not @Html.Raw) - matched loosely rather than asserting the exact
        // entity form.
        html.Should().MatchRegex("<span class=\"ability-tag\">Marshal.{1,6}s Household</span>");
        html.Should().Contain("<span class=\"ability-row-name\">Faith-Fuelled Resolve</span>");
        html.Should().Contain("<span class=\"ability-preview\">Full text.</span>");
        Regex.Matches(html, "class=\"ability-row\" data-sheet-target=").Count.Should().Be(1);
        html.Should().MatchRegex("<div class=\"rule-source\">Detachment rule .{1,8} Marshal.{1,6}s Household</div>");
    }

    [Fact]
    public async Task ADetachmentWithMoreThanOneRule_ShowsOneRowPerRule()
    {
        var detachment = new ResolvedDetachment("Black Spear Task Force",
            [new DetachmentRule("Kill Teams", "..."), new DetachmentRule("Mission Tactics", "...")]);
        var roster = Roster([], [detachment]);

        var html = await RenderHeaderAsync(roster);

        html.Should().Contain("Black Spear Task Force");
        html.Should().Contain("Kill Teams");
        html.Should().Contain("Mission Tactics");
        Regex.Matches(html, "class=\"ability-row\" data-sheet-target=").Count.Should().Be(2);
    }

    [Fact]
    public async Task AZeroRuleDetachment_ShowsAPlainRowWithNoSheetTrigger()
    {
        var detachment = new ResolvedDetachment("Warhost", []);
        var roster = Roster([], [detachment]);

        var html = await RenderHeaderAsync(roster);

        html.Should().Contain("class=\"ability-row is-plain\"").And.Contain("Warhost");
        html.Should().NotContain("data-sheet-target");
    }

    [Fact]
    public async Task TwoSimultaneousArmyRuleAbilities_EachGetTheirOwnRowTaggedArmy()
    {
        // "Corsairs and Travelling Players" is a mustering rule (composition eligibility for
        // allied units), never genuinely ArmyRule-origin in real data - using Tyranids' own real,
        // confirmed pair instead, "Synapse" and "Shadow in the Warp",
        // a genuine single-faction case of two simultaneous ArmyRule-origin abilities.
        var synapse = new Ability
            { Name = "Synapse", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.ArmyRule };
        var shadowInTheWarp = new Ability
        {
            Name = "Shadow in the Warp", Text = "...", Scope = AbilityScope.Unit,
            Origin = AbilityOrigin.ArmyRule
        };
        var roster = Roster(
            [UnitWithAbility("Hive Tyrant", synapse), UnitWithAbility("Norn Emissary", shadowInTheWarp)],
            [new ResolvedDetachment("Test Detachment", [])]);

        var html = await RenderHeaderAsync(roster);

        Regex.Matches(html, "<span class=\"ability-tag\">Army</span>").Count.Should().Be(2);
        Regex.Matches(html, "<div class=\"rule-source\">Army rule</div>").Count.Should().Be(2);
        html.Should().Contain("Synapse");
        html.Should().Contain("Shadow in the Warp");
    }

    [Fact]
    public async Task NoArmyRuleAbility_RendersNoArmyRow()
    {
        var roster = Roster([], [new ResolvedDetachment("Test Detachment", [])]);

        var html = await RenderHeaderAsync(roster);

        html.Should().NotContain(">Army<");
    }

    [Fact]
    public async Task ArmyRuleAbility_RendersBothInTheHeaderAndOnItsOwnUnit()
    {
        var vow = new Ability
            { Name = "Templar Vows", Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.ArmyRule };
        var unit = UnitWithAbility("Crusader Squad", vow);
        var roster = Roster([unit], [new ResolvedDetachment("Test Detachment", [])]);

        var headerHtml = await RenderHeaderAsync(roster);
        headerHtml.Should().Contain("Templar Vows");

        var unitBlocks = LivePlayModel.BuildUnitBlocks(roster, AbilityClassificationCatalogue.Empty);
        var glossary = RuleGlossary.BuildFrom([]);
        var unitHtml = await RenderAsync("/Pages/Shared/_UnitBlock.cshtml",
            new UnitBlockRenderModel(0, unitBlocks[0], glossary));
        unitHtml.Should().Contain("Templar Vows");
    }

    [Fact]
    public async Task NoDpCostAndNoUnitPointsCostRenderAnywhereInTheHeader()
    {
        var detachment = new ResolvedDetachment("Test Detachment", [new DetachmentRule("Some Rule", "...")]);
        var roster = Roster([], [detachment]);

        var html = await RenderHeaderAsync(roster);

        html.Should().NotContain("Detachment Points").And.NotContain("DP");
    }
}