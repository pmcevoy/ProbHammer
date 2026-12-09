using FluentAssertions;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Tests.Domain.Catalogue.Warmind;

namespace ProbHammer.Tests.Domain.Import.Warmind;

public class WarmindRosterMapperTests
{
    private static readonly WarmindListDto DecemberTemplars = WarmindShareCode.Decode(WarmindTestData.DecemberTemplarsCode);

    private static ArmyRoster Map(WarmindListDto list) => WarmindRosterMapper.Map(list, CheckedInSnapshot.Catalogue);

    [Fact]
    public void EveryUnitOfTheDecemberList_Resolves()
    {
        var roster = Map(DecemberTemplars);

        roster.Units.SelectMany(u => u.Components).Should().HaveCount(11);
        roster.Faction.Should().Equal("Black Templars");
    }

    [Fact]
    public void LeadersJoinTheirBodyguards()
    {
        var roster = Map(DecemberTemplars);

        var attached = roster.Units.OfType<AttachedUnit>().ToList();
        attached.Select(a => (a.Bodyguard.Name, a.Attached.Single().Name)).Should().Equal(
            ("Crusader Squad", "Chaplain Grimaldus"),
            ("Crusader Squad", "Marshal"),
            ("Sword Brethren Squad", "High Marshal Helbrecht"));
        roster.Units.OfType<Unit>().Should().HaveCount(5);
    }

    [Fact]
    public void PointsAddUpAsWarmindShowsThem()
    {
        var roster = Map(DecemberTemplars);

        roster.PointsSpent.Should().Be(1550);
        roster.PointsLimit.Should().Be(2000);
        roster.BattleSize.Should().Be("Strike Force");
        roster.ForceDisposition.Should().Be("Take and Hold");
        roster.Name.Should().Be("Templars November");
    }

    [Fact]
    public void ThreeDetachments_ReachTheRoster_WithTheirRuleText()
    {
        var roster = Map(DecemberTemplars);

        roster.Detachments.Select(d => d.Name)
            .Should().Equal("Assault Brethren", "Fist of the God-Emperor", "Marshal's Household");
        roster.Detachments.Select(d => d.Rules.Single().Name)
            .Should().Equal("Assault Mastery", "Purge and Sanctify", "Faith-Fuelled Resolve");
        roster.Detachments.Should().OnlyContain(d => d.Rules.Single().Text.Length > 0);
    }

    [Fact]
    public void AnUpgradesText_ReachesTheUnit()
    {
        var roster = Map(DecemberTemplars);

        var bearer = roster.Units.OfType<Unit>().Single(u => u.Enhancements.Count > 0);
        bearer.Name.Should().Be("Sword Brethren Squad");
        var furiousAssault = bearer.Enhancements.Single();
        furiousAssault.Name.Should().Be("Furious Assault");
        furiousAssault.Origin.Should().Be(AbilityOrigin.Enhancement);
        furiousAssault.Text.Should().Contain("[SUSTAINED HITS 1: non-MONSTER/VEHICLE]");
    }

    [Fact]
    public void AGrantedWeapon_IsAddedToTheBearer()
    {
        var list = List(["Assault Brethren"],
            Unit("captain", ("Captain", 1)) with { Enhancement = "Imperium's Sword", EnhancementDetachment = "Assault Brethren" });

        var captain = (Unit)Map(list).Units.Single();

        captain.ModelLines.Single().Weapons.Should().Contain("Imperium's Sword");
        captain.Datasheet.TryResolveWeaponProfile("Imperium's Sword", out _).Should().BeTrue();
        captain.Enhancements.Select(e => e.Name).Should().Equal("Imperium's Sword");
    }

    [Fact]
    public void AnAlliedUnit_ResolvesInItsOwnFaction()
    {
        var list = List([], Unit("callidus-assassin", ("Callidus Assassin", 1)) with { AlliedFaction = "imperial-agents" });

        Map(list).Units.Single().Name.Should().Be("Callidus Assassin");
    }

    [Fact]
    public void AUnitNewerThanTheSnapshot_IsReported()
    {
        var act = () => Map(List([], Unit("primaris-space-dragon", ("Dragon", 1))));

        act.Should().Throw<WarmindImportException>().WithMessage("*primaris-space-dragon*refresh*");
    }

    [Fact]
    public void ALegendsUnit_IsReported()
    {
        var list = List([], Unit("big-gunz", ("Big Gun", 1))) with { Faction = "orks" };

        var act = () => Map(list);

        act.Should().Throw<WarmindImportException>().WithMessage("*Big Gunz*Legends units are not supported*");
    }

    [Fact]
    public void AnUnknownDetachment_IsReported()
    {
        var act = () => Map(List(["Gladius Strike Force"]));

        act.Should().Throw<WarmindImportException>().WithMessage("*Gladius Strike Force*");
    }

    [Fact]
    public void AnEnhancementInNoSelectedDetachment_IsReported()
    {
        var act = () => Map(List(["Assault Brethren"], Unit("captain", ("Captain", 1)) with { Enhancement = "Artificer Armour" }));

        act.Should().Throw<WarmindImportException>().WithMessage("*Artificer Armour*");
    }

    [Fact]
    public void AnAttachmentToNoUnit_IsReported()
    {
        var act = () => Map(List([], Unit("captain", ("Captain", 1)) with { AttachedTo = 4 }));

        act.Should().Throw<WarmindImportException>().WithMessage("*Captain*attached*");
    }

    private static WarmindListDto List(string[] detachments, params WarmindListUnitDto[] units) =>
        new() { Faction = "black-templars", Detachments = detachments, PointsLimit = 1000, Units = units };

    private static WarmindListUnitDto Unit(string id, params (string ModelType, int Count)[] counts) =>
        new()
        {
            DatasheetId = id,
            Composition = new WarmindListCompositionDto { Counts = counts.ToDictionary(c => c.ModelType, c => c.Count) }
        };
}
