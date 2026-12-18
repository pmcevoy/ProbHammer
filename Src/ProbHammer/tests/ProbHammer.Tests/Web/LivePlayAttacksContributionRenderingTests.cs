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

public class LivePlayAttacksContributionRenderingTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public LivePlayAttacksContributionRenderingTests(WebApplicationFactory<Program> factory) => _factory = factory;

    // Contribution line classes in document order: "contribution" for a base row, then
    // "contribution-ability row-bound|group-wide" for an ability line.
    private async Task<IReadOnlyList<string>> RenderContributionLineClassesAsync(AggregateWeaponEntry weaponEntry) =>
        Regex.Matches(await RenderAsync(weaponEntry), "<tr class=\"(contribution(?:-ability)?\\b[^\"]*)\"")
            .Select(m => m.Groups[1].Value.Trim())
            .ToList();

    private async Task<string> RenderAsync(AggregateWeaponEntry weaponEntry)
    {
        using var scope = _factory.Services.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var renderer = scope.ServiceProvider.GetRequiredService<IRazorPartialRenderer>();

        var statlines = weaponEntry.Contributions
            .Select(c => new AggregateStatlineEntry(
                ComponentName: c.ComponentName,
                StatlineName: c.StatlineName,
                Statline: new Statline(6, 4, 3, 4, 7, 1),
                RemainingCount: c.Count,
                InitialCount: c.Count,
                Loadouts: []))
            .ToList();

        var view = new AttachedUnitAggregateView(
            Name: "Squad A",
            IsAttachedUnit: false,
            Statlines: statlines,
            Weapons: [weaponEntry],
            Abilities: [],
            Keywords: new HashSet<string>());

        var model = new UnitBlockRenderModel(0, LivePlayModel.BuildUnitBlock(view),
            RuleGlossary.BuildFrom([]));
        return await renderer.RenderAsync(httpContext, "/Pages/Shared/_UnitBlock.cshtml", model);
    }

    private static Ability TestAbility(string name) =>
        new() { Name = name, Text = "...", Scope = AbilityScope.Unit, Origin = AbilityOrigin.Intrinsic };

    [Fact]
    public async Task EachContributionLine_ShowsItsCountTimesAttacks_AndItsShareOfTheTotalUnderA()
    {
        var entry = new AggregateWeaponEntry(
            Profile: new RangedWeapon("Boltgun", 24, DiceExpression.Fixed(2), 3, 4, 0, 1),
            TotalAttacks: DiceExpression.Fixed(10),
            Name: "Boltgun",
            Contributions:
            [
                new WeaponContribution("Squad A", "Plague Champion", 1, DiceExpression.Fixed(2), "Boltgun"),
                new WeaponContribution("Squad A", "Plague Marine", 4, DiceExpression.Fixed(2), "Boltgun")
            ]);

        var html = await RenderAsync(entry);

        html.Should().MatchRegex("Plague Champion \\(<span class=\"contribution-count\">1</span>&times;2\\)</span></td>\\s*<td class=\"contribution-subtotal\">2</td>")
            .And.MatchRegex("Plague Marine \\(<span class=\"contribution-count\">4</span>&times;2\\)</span></td>\\s*<td class=\"contribution-subtotal\">8</td>")
            .And.MatchRegex("<td class=\"contribution-name\" colspan=\"2\">");
    }

    [Fact]
    public async Task GroupWideAttacksLine_RendersAfterEveryBaseContributorRow()
    {
        var ability = TestAbility("Aura Buff");
        var entry = new AggregateWeaponEntry(
            Profile: new MeleeWeapon("Test Blade", DiceExpression.Fixed(1), 3, 4, 0, 1),
            TotalAttacks: DiceExpression.Fixed(10),
            Name: "Test Blade",
            Contributions:
            [
                new WeaponContribution("Squad A", "Trooper", 3, DiceExpression.Fixed(1), "Test Blade",
                    AttacksContributions: [new AttacksContribution(ability, 1)]),
                new WeaponContribution("Squad A", "Gunner", 1, DiceExpression.Fixed(3), "Test Blade",
                    AttacksContributions: [new AttacksContribution(ability, 1)])
            ]);

        var rows = await RenderContributionLineClassesAsync(entry);

        rows.Should().HaveCount(3);
        rows.Take(2).Should().OnlyContain(c => c == "contribution");
        rows.Last().Should().Be("contribution-ability group-wide");
    }

    [Fact]
    public async Task RowBoundAttacksLine_RendersDirectlyUnderTheBaseRowItReaches()
    {
        var ability = TestAbility("Squad Boost");
        var entry = new AggregateWeaponEntry(
            Profile: new MeleeWeapon("Test Blade", DiceExpression.Fixed(1), 3, 4, 0, 1),
            TotalAttacks: DiceExpression.Fixed(8),
            Name: "Test Blade",
            Contributions:
            [
                new WeaponContribution("Squad A", "Trooper", 3, DiceExpression.Fixed(1), "Test Blade",
                    AttacksContributions: [new AttacksContribution(ability, 1)]),
                new WeaponContribution("Squad A", "Sarge", 1, DiceExpression.Fixed(2), "Test Blade")
            ]);

        var rows = await RenderContributionLineClassesAsync(entry);

        var rowBoundIndex = rows.ToList().FindIndex(c => c.Contains("row-bound"));
        rowBoundIndex.Should().BePositive();
        rows[rowBoundIndex - 1].Should().Be("contribution");
        rows.Should().NotContain(c => c.Contains("group-wide"));
    }

    [Fact]
    public async Task HighlightedTotalAttacks_KeepsItsNumberSpanInsideTheTrigger_AndTheBreakdownStillListsTheAbilityLine()
    {
        var ability = TestAbility("Crusade of Wrath");
        var entry = new AggregateWeaponEntry(
            Profile: new MeleeWeapon("Power fist", DiceExpression.Fixed(3), 3, 8, -2, 2),
            TotalAttacks: DiceExpression.Fixed(8),
            Name: "Power fist",
            Contributions:
            [
                new WeaponContribution("Squad A", "Initiate", 2, DiceExpression.Fixed(3), "Power fist",
                    AttacksContributions: [new AttacksContribution(ability, 1)])
            ]);

        var html = await RenderAsync(entry);

        html.Should().Contain("<td class=\"weapon-attacks-value\"><button type=\"button\"")
            .And.Contain("class=\"provenance-tile\" data-sheet-target=")
            .And.Contain("<span class=\"weapon-attacks-number\">8</span></button>")
            .And.Contain("<span data-prov-original>6</span>")
            .And.Contain("<span data-prov-total>8</span>");
        (await RenderContributionLineClassesAsync(entry)).Should().Contain(c => c.StartsWith("contribution-ability"));
    }
}
