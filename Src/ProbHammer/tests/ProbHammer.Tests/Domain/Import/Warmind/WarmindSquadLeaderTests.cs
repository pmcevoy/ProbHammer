using FluentAssertions;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Tests.Domain.Catalogue.Warmind;

namespace ProbHammer.Tests.Domain.Import.Warmind;

/// <summary>A squad leader (the one model type fixed at exactly one on a profile other types share)
/// gets its own copy of that profile, so it lists apart from the models it leads.</summary>
public class WarmindSquadLeaderTests
{
    private static Unit Build(string faction, string datasheetId, Action<WarmindListBuilder.UnitBuilder> configure) =>
        WarmindRosterMapper.Map(
                WarmindShareCode.Decode(new WarmindListBuilder(faction).Unit(datasheetId, configure).Encode()),
                CheckedInSnapshot.Catalogue)
            .Units.OfType<Unit>().Single();

    [Fact]
    public void APlagueChampion_GetsItsOwnProfile_AheadOfThePlagueMarinesItLeads()
    {
        var unit = Build("death-guard", "plague-marines", u => u
            .Models("Plague Champion", 1).Models("Plague Marines", 4)
            .Models("Plague Marine with Blight Launcher", 1));

        unit.ModelLines[0].StatlineName.Should().Be("Plague Champion");
        unit.ModelLines.Skip(1).Select(ml => ml.StatlineName).Should().OnlyContain(n => n == "Plague Marine");
        unit.Datasheet.Statlines.Select(s => s.Name).Should().Equal("Plague Champion", "Plague Marine");
        unit.Datasheet.Statlines.First().Statline.Should().Be(unit.Datasheet.Statlines.Last().Statline);
    }

    [Fact]
    public void ASergeantWithItsOwnProfile_AndTheVariantsOfAProfile_AreUnchanged()
    {
        var unit = Build("black-templars", "crusader-squad", u => u
            .Models("Sword Brother", 1).Models("Initiates", 5).Models("Initiate with Special Weapon", 1)
            .Models("Neophytes", 4));

        unit.ModelLines.Select(ml => ml.StatlineName).Distinct()
            .Should().Equal("Sword Brother", "Initiate", "Neophytes");
    }

    [Fact]
    public void AOneOffWeaponVariant_IsNotASquadLeader()
    {
        var unit = Build("tyranids", "hyperadapted-raveners", u => u
            .Models("Ravener Prime", 1).Models("Raveners", 3).Models("Ravener with Venom Bolt", 1));

        unit.ModelLines.Select(ml => ml.StatlineName).Distinct().Should().Equal("Ravener Prime", "Ravener");
        unit.Datasheet.Statlines.Select(s => s.Name).Should().NotContain("Ravener with Venom Bolt");
    }

    [Fact]
    public void SeveralOneOfOneTypesOnAProfile_HaveNoSquadLeader()
    {
        var unit = Build("imperial-agents", "aquila-kill-team", u => u
            .Models("Kill Team Sergeant", 1).Models("Gravis Veteran", 1)
            .Models("Deathwatch Veteran w/ Stalker Rifle", 1).Models("Deathwatch Veteran w/ Thunder Hammer", 1)
            .Models("Deathwatch Veteran w/ Marksman Carbine", 1));

        unit.ModelLines.Select(ml => ml.StatlineName).Distinct()
            .Should().Equal("Kill Team Sergeant", "Gravis Veteran", "Deathwatch Veteran");
    }
}
