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

/// <summary>Exercises `_UnitBlock.cshtml`'s weapon-name rendering directly against a hand-built
/// `AttachedUnitAggregateView` input, confirming a merged entry's composite `Name` (see
/// `name-weapon-group-contributions`) renders in the weapon-name cell, rather than an arbitrary single contributor's own
/// `Profile.Name`. Renders through the real `IRazorPartialRenderer`/`_UnitBlock.cshtml` path, the
/// same one `/LivePlay` and the casualty endpoint both use.</summary>
public class LivePlayWeaponNameRenderingTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public LivePlayWeaponNameRenderingTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private async Task<string> RenderAsync(AggregateWeaponEntry weaponEntry, int statlineCount)
    {
        using var scope = _factory.Services.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var renderer = scope.ServiceProvider.GetRequiredService<IRazorPartialRenderer>();

        var statlines = Enumerable.Range(0, statlineCount)
            .Select(i => new AggregateStatlineEntry(
                ComponentName: "Test Unit",
                StatlineName: $"Model {i}",
                Statline: new Statline(6, 4, 3, 4, 7, 1),
                RemainingCount: 1,
                InitialCount: 1,
                Loadouts: []))
            .ToList();

        var view = new AttachedUnitAggregateView(
            Name: "Test Unit",
            IsAttachedUnit: false,
            Statlines: statlines,
            Weapons: [weaponEntry],
            Abilities: [],
            Keywords: new HashSet<string>());

        var unitBlock = LivePlayModel.BuildUnitBlock(view);
        var glossary = RuleGlossary.BuildFrom([]);
        var model = new UnitBlockRenderModel(0, unitBlock, glossary);
        return await renderer.RenderAsync(httpContext, "/Pages/Shared/_UnitBlock.cshtml", model);
    }

    [Fact]
    public async Task MergedEntry_RendersItsCompositeNameInTheWeaponNameCell()
    {
        var profile = new RangedWeapon("Bolt rifle", 24, 1, 3, 4, -1, 1);
        var entry = new AggregateWeaponEntry(
            Profile: profile,
            TotalAttacks: DiceExpression.Fixed(2),
            Name: "Bolt rifle and Combat rifle",
            Contributions:
            [
                new WeaponContribution("Test Unit", "Model 0", 1, DiceExpression.Fixed(1), "Bolt rifle"),
                new WeaponContribution("Test Unit", "Model 1", 1, DiceExpression.Fixed(1), "Combat rifle")
            ]);

        var html = await RenderAsync(entry, statlineCount: 2);

        html.Should().Contain("Bolt rifle and Combat rifle").And.NotContain(">Bolt rifle<").And.NotContain(">Combat rifle<");
    }

    [Fact]
    public async Task MergedEntry_RendersItsCompositeName_AsAToggleOverItsFoldedContributionLines()
    {
        var profile = new RangedWeapon("Bolt rifle", 24, 1, 3, 4, -1, 1);
        var entry = new AggregateWeaponEntry(
            Profile: profile,
            TotalAttacks: DiceExpression.Fixed(2),
            Name: "Bolt rifle and Combat rifle",
            Contributions:
            [
                new WeaponContribution("Test Unit", "Model 0", 1, DiceExpression.Fixed(1), "Bolt rifle"),
                new WeaponContribution("Test Unit", "Model 1", 1, DiceExpression.Fixed(1), "Combat rifle")
            ]);

        var html = await RenderAsync(entry, statlineCount: 2);

        html.Should().Contain("<button type=\"button\" class=\"weapon-name-toggle\" aria-expanded=\"false\"><span class=\"weapon-name-text\">Bolt rifle and Combat rifle</span></button>")
            .And.MatchRegex("<tbody class=\"weapon-group \"")
            .And.MatchRegex("<tr class=\"contribution \"(?! hidden)");
    }

    [Fact]
    public async Task AWeaponWithNoContributionLines_HasAPlainName_NotAToggle()
    {
        var entry = new AggregateWeaponEntry(
            Profile: new RangedWeapon("Bolt rifle", 24, 1, 3, 4, -1, 1),
            TotalAttacks: DiceExpression.Fixed(1),
            Name: "Bolt rifle",
            Contributions: [new WeaponContribution("Test Unit", "Model 0", 1, DiceExpression.Fixed(1), "Bolt rifle")]);

        var html = await RenderAsync(entry, statlineCount: 1);

        html.Should().Contain("<td class=\"weapon-name\">").And.NotContain("weapon-name-toggle");
    }

    [Fact]
    public async Task AWeaponReachedOnlyByAConditionalEffect_HasAnUnmarkedName_AndItsValueIsAHighlightedTrigger()
    {
        var chanceForGlory = new Ability
        {
            Name = "Chance for Glory", Text = "Chance for Glory test text.",
            Scope = AbilityScope.Model, Origin = AbilityOrigin.Intrinsic
        };
        var weapon = new MeleeWeapon("Daemon hammer", A: 4, Ws: 2, S: 8, Ap: -2, D: 3);
        var entry = new AggregateWeaponEntry(weapon, DiceExpression.Fixed(4), weapon.Name,
            [new WeaponContribution("Test Unit", "Model 0", 1, DiceExpression.Fixed(4), weapon.Name)],
            NotAppliedEffects:
            [
                new NotAppliedWeaponEffect(chanceForGlory, "S", EffectVerb.Improve, 1,
                    new EffectCondition(UsageLimit.OncePerBattle, null, null, false))
            ]);

        var html = await RenderAsync(entry, statlineCount: 1);

        html.Should().Contain("class=\"provenance-tile provenance-cond\" data-sheet-target=")
            .And.Contain(">Chance for Glory</button>")
            .And.Contain("<td colspan=\"2\">Once per battle; not added</td>")
            .And.NotContain("Daemon hammer*")
            .And.NotContain("weapon-flag-legend-row");
    }

    [Fact]
    public async Task AValueWithAnAppliedChangeAndANotAddedEffect_StaysAmber()
    {
        Ability TestAbility(string name) => new()
        {
            Name = name, Text = $"{name} test text.", Scope = AbilityScope.Model, Origin = AbilityOrigin.Intrinsic
        };
        var weapon = new MeleeWeapon("Daemon hammer", A: 4, Ws: 2,
            S: ScalarCharacteristicView.Resolved(8, 9, [TestAbility("Applied Source")]), Ap: -2, D: 3);
        var entry = new AggregateWeaponEntry(weapon, DiceExpression.Fixed(4), weapon.Name,
            [new WeaponContribution("Test Unit", "Model 0", 1, DiceExpression.Fixed(4), weapon.Name)],
            NotAppliedEffects:
            [
                new NotAppliedWeaponEffect(TestAbility("Chance for Glory"), "S", EffectVerb.Improve, 1,
                    new EffectCondition(UsageLimit.OncePerBattle, null, null, false))
            ]);

        var html = await RenderAsync(entry, statlineCount: 1);

        html.Should().Contain("class=\"provenance-tile\" data-sheet-target=").And.NotContain("provenance-cond");
    }

    private static AggregateWeaponEntry SingleContributionEntry(WeaponProfile weapon,
        IReadOnlyList<NotAppliedWeaponEffect>? notApplied = null) =>
        new(weapon, DiceExpression.Fixed(1), weapon.Name,
            [new WeaponContribution("Test Unit", "Model 0", 1, DiceExpression.Fixed(1), weapon.Name)],
            NotAppliedEffects: notApplied ?? []);

    private static Ability SkillTestAbility(string name) => new()
    {
        Name = name, Text = $"{name} test text.", Scope = AbilityScope.Model, Origin = AbilityOrigin.Intrinsic
    };

    [Fact]
    public async Task AnAbilityModifiedWeaponSkill_RendersAsAnAmberTriggerShowingTheNewValue()
    {
        var weapon = new MeleeWeapon("Reaper chainsword", A: 4,
            Ws: ScalarCharacteristicView.Resolved(3, 2, [SkillTestAbility("Knight Diabolus")]), S: 12, Ap: -3, D: 6);

        var html = await RenderAsync(SingleContributionEntry(weapon), statlineCount: 1);

        html.Should().Contain("class=\"provenance-tile\" data-sheet-target=")
            .And.Contain("2+</button>")
            .And.Contain(">Knight Diabolus</button>");
    }

    [Fact]
    public async Task ANotAddedBallisticSkill_RendersInTheConditionalColour()
    {
        var weapon = new RangedWeapon("Radium carbine", 18, 3, 4, 3, 0, 1);

        var html = await RenderAsync(SingleContributionEntry(weapon,
        [
            new NotAppliedWeaponEffect(SkillTestAbility("Assisted Targeting"), "BS", EffectVerb.Improve, -1,
                new EffectCondition(null, null, "Within 6\" of this model", false))
        ]), statlineCount: 1);

        html.Should().Contain("class=\"provenance-tile provenance-cond\" data-sheet-target=")
            .And.Contain("4+</button>");
    }

    [Fact]
    public async Task AnUntouchedWeaponSkill_RendersPlain()
    {
        var weapon = new RangedWeapon("Radium carbine", 18, 3, 4, 3, 0, 1);

        var html = await RenderAsync(SingleContributionEntry(weapon), statlineCount: 1);

        html.Should().Contain("<td>4+</td>").And.NotContain("provenance-tile");
    }

    [Fact]
    public async Task ANotApplicableWeaponSkill_RendersAsNA()
    {
        var weapon = new RangedWeapon("Hand Flamer", 9, 3, 0, 4, 0, 1) { KeywordsText = ["Torrent"] };

        var html = await RenderAsync(SingleContributionEntry(weapon), statlineCount: 1);

        html.Should().Contain("<td>N/A</td>").And.NotContain("0+");
    }
}
