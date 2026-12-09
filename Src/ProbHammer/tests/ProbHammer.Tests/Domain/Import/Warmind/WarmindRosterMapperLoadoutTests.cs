using FluentAssertions;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Warmind;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Tests.Domain.Catalogue.Warmind;

namespace ProbHammer.Tests.Domain.Import.Warmind;

public class WarmindRosterMapperLoadoutTests
{
    private static readonly WarmindFaction BlackTemplars = CheckedInSnapshot.Catalogue.FindFaction("black-templars")!;

    private static readonly WarmindListDto DecemberTemplars =
        WarmindShareCode.Decode(WarmindTestData.DecemberTemplarsCode);

    [Fact]
    public void AModelType_SplitsByLoadout()
    {
        var unit = BuildDecemberUnit(3);

        var initiates = unit.ModelLines.Where(l => l.DisplayName == "Initiates").ToList();
        initiates.Select(l => l.Count).Should().Equal(2, 1);
        initiates.Should().OnlyContain(l => l.StatlineName == "Initiate");
        initiates[0].Weapons.Should()
            .BeEquivalentTo("Bolt Pistol", "Knives and Fists", "Heavy Bolt Pistol", "Initiate Chainsword");
        initiates[1].Weapons.Should().BeEquivalentTo("Bolt Pistol", "Knives and Fists", "➤ Bolt Rifle - Focused Fire",
            "➤ Bolt Rifle - Saturation");
    }

    [Fact]
    public void AZeroCountModelType_ContributesNothing()
    {
        var unit = Build("scout-squad", Counts(("Scout Sergeant", 1), ("Scout", 4), ("Scout with Heavy Weapon", 0)));

        unit.ModelLines.Select(l => l.DisplayName).Should().Equal("Scout Sergeant", "Scout");
    }

    [Fact]
    public void FixedWeapons_AreAlwaysPresent()
    {
        var unit = BuildDecemberUnit(8);

        unit.ModelLines.Single().Weapons.Should().Contain([
            "Armoured Hull", "Defensive Array",
            "Heavy Onslaught Gatling Cannon", "Twin Heavy Bolter", "Heavy Laser Destroyer", "Multi-melta"
        ]);
    }

    [Fact]
    public void ACombinedOption_ContributesAllItsWeapons()
    {
        var unit = BuildDecemberUnit(1);

        unit.ModelLines.Single(l => l.DisplayName == "Initiate with Special Weapon").Weapons
            .Should().BeEquivalentTo("Bolt Pistol", "Knives and Fists", "Heavy Bolt Pistol", "Power Fist");
    }

    [Fact]
    public void ARetiredOptionName_StillResolves()
    {
        var unit = Build("crusader-squad", Counts(("Sword Brother", 1), ("Initiates", 5), ("Neophytes", 4)),
            weapons: new()
                { ["Initiates"] = new Dictionary<string, int> { ["heavy bolt pistol and Astartes chainsword"] = 5 } });

        unit.ModelLines.Single(l => l.DisplayName == "Initiates").Weapons
            .Should().Contain(["Heavy Bolt Pistol", "Initiate Chainsword"]);
    }

    [Fact]
    public void AnUnknownOption_FailsNamingUnitModelTypeAndOption()
    {
        var act = () => Build("crusader-squad", Counts(("Initiates", 5)),
            weapons: new() { ["Initiates"] = new Dictionary<string, int> { ["lascannon"] = 1 } });

        act.Should().Throw<WarmindImportException>().WithMessage("*Crusader Squad*Initiates*lascannon*");
    }

    [Fact]
    public void AnUnchosenWargearAbility_IsHidden()
    {
        var unit = Build("lieutenant", Counts(("Lieutenant", 1)));

        AllAbilityNames(unit).Should().NotContain("Storm Shield");
    }

    [Fact]
    public void AChosenWargearAbility_UsesTheDatasheetText()
    {
        var unit = Build("lieutenant", Counts(("Lieutenant", 1)),
            weapons: new() { ["Lieutenant"] = new Dictionary<string, int> { ["Storm Shield"] = 1 } });

        var shield = unit.ModelLines.Single().Abilities.Single(a => a.Name == "Storm Shield");
        shield.Text.Should().Be("This model has 4+ InSv.");
        shield.Origin.Should().Be(AbilityOrigin.OptionalGrant);
    }

    [Fact]
    public void WargearWithOnlyItsOwnText_BecomesAnAbility()
    {
        var votann = CheckedInSnapshot.Catalogue.FindFaction("leagues-of-votann")!;
        var unit = WarmindRosterMapper.BuildUnit(votann, votann.Units.Single(u => u.Id == "kahl"),
            Unit("kahl", Counts(("Kâhl", 1))));

        unit.ModelLines.Single().Abilities.Should().ContainSingle(a => a.Name == "Rampart Crest").Which.Text
            .Should().Be("While this model leads a unit, every model in that unit has a 5+ invulnerable save.");
    }

    [Fact]
    public void PerModelLoadouts_ShareModelLinesWhenIdentical()
    {
        var unit = BuildDecemberUnit(5);

        unit.ModelLines.Select(l => l.Count).Should().Equal(3, 1);
        unit.ModelLines[0].Weapons.Should().BeEquivalentTo("Heavy Bolt Pistol", "Master-crafted Power Weapon");
        unit.ModelLines[1].Weapons.Should().BeEquivalentTo("Heavy Bolt Pistol", "Thunder Hammer");
    }

    [Fact]
    public void EveryDecemberTemplarsUnit_Builds()
    {
        var units = DecemberTemplars.Units.Select((_, i) => BuildDecemberUnit(i)).ToList();

        units.Select(u => u.ModelLines.Sum(l => l.Count)).Should().Equal(4, 20, 1, 10, 1, 4, 1, 1, 1, 5, 4);
    }

    private static Unit BuildDecemberUnit(int index)
    {
        var unit = DecemberTemplars.Units[index];
        return WarmindRosterMapper.BuildUnit(BlackTemplars, BlackTemplars.Units.Single(u => u.Id == unit.DatasheetId),
            unit);
    }

    private static Unit Build(string id, Dictionary<string, int> counts,
        Dictionary<string, IReadOnlyDictionary<string, int>>? weapons = null) =>
        WarmindRosterMapper.BuildUnit(BlackTemplars, BlackTemplars.Units.Single(u => u.Id == id),
            Unit(id, counts, weapons));

    private static WarmindListUnitDto Unit(string id, Dictionary<string, int> counts,
        Dictionary<string, IReadOnlyDictionary<string, int>>? weapons = null) =>
        new()
        {
            DatasheetId = id,
            Composition = new WarmindListCompositionDto { Counts = counts, Weapons = weapons ?? [] }
        };

    private static Dictionary<string, int> Counts(params (string ModelType, int Count)[] counts) =>
        counts.ToDictionary(c => c.ModelType, c => c.Count);

    private static IEnumerable<string> AllAbilityNames(Unit unit) =>
        unit.Datasheet.Abilities.Concat(unit.ModelLines.SelectMany(l => l.Abilities)).Select(a => a.Name);
}