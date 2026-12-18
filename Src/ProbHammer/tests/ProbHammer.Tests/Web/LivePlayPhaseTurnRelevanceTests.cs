using FluentAssertions;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Web.Pages;

namespace ProbHammer.Tests.Web;

/// <summary>LivePlayModel.ExpandedSections/ForcedSections against every one of the ten phase/turn
/// selections, plus the stored row-label fallback.</summary>
public class LivePlayPhaseTurnRelevanceTests
{
    private static readonly UnitBlockSection[] AllPhaseSections =
        [UnitBlockSection.Models, UnitBlockSection.Ranged, UnitBlockSection.Melee, UnitBlockSection.Keywords];

    public static IEnumerable<object[]> EverySelection() =>
        from turn in new[] { GameTurn.Mine, GameTurn.Theirs }
        from phase in Enum.GetValues<GamePhase>()
        select new object[] { new PhaseTurnSelection(turn, phase) };

    [Theory]
    [MemberData(nameof(EverySelection))]
    public void EverySelection_ForcesAndExpandsModels_AndNeverForcesAbilities(PhaseTurnSelection selection)
    {
        LivePlayModel.ExpandedSections(selection).Should().Contain(UnitBlockSection.Models);
        LivePlayModel.ForcedSections(selection).Should().Contain(UnitBlockSection.Models)
            .And.NotContain(UnitBlockSection.Abilities);
    }

    [Theory]
    [InlineData(GamePhase.Command)]
    [InlineData(GamePhase.Movement)]
    [InlineData(GamePhase.Charge)]
    public void MyTurn_CommandMovementCharge_ForcesOnlyModels(GamePhase phase)
    {
        var selection = new PhaseTurnSelection(GameTurn.Mine, phase);

        LivePlayModel.ExpandedSections(selection).Should().BeEquivalentTo([UnitBlockSection.Models]);
        LivePlayModel.ForcedSections(selection).Should().BeEquivalentTo([UnitBlockSection.Models]);
    }

    [Fact]
    public void MyTurn_Shooting_ExpandsModelsAndRanged_ForcesMeleeClosedToo()
    {
        var selection = new PhaseTurnSelection(GameTurn.Mine, GamePhase.Shooting);

        LivePlayModel.ExpandedSections(selection).Should()
            .BeEquivalentTo([UnitBlockSection.Models, UnitBlockSection.Ranged]);
        LivePlayModel.ForcedSections(selection).Should()
            .BeEquivalentTo([UnitBlockSection.Models, UnitBlockSection.Ranged, UnitBlockSection.Melee]);
    }

    [Fact]
    public void MyTurn_Fight_ExpandsModelsAndMelee_ForcesRangedClosedToo()
    {
        var selection = new PhaseTurnSelection(GameTurn.Mine, GamePhase.Fight);

        LivePlayModel.ExpandedSections(selection).Should()
            .BeEquivalentTo([UnitBlockSection.Models, UnitBlockSection.Melee]);
        LivePlayModel.ForcedSections(selection).Should()
            .BeEquivalentTo([UnitBlockSection.Models, UnitBlockSection.Ranged, UnitBlockSection.Melee]);
    }

    [Theory]
    [InlineData(GamePhase.Command)]
    [InlineData(GamePhase.Movement)]
    [InlineData(GamePhase.Shooting)]
    [InlineData(GamePhase.Charge)]
    public void TheirTurn_BeforeFight_ExpandsOnlyModels_ForcesAllFour(GamePhase phase)
    {
        var selection = new PhaseTurnSelection(GameTurn.Theirs, phase);

        LivePlayModel.ExpandedSections(selection).Should().BeEquivalentTo([UnitBlockSection.Models]);
        LivePlayModel.ForcedSections(selection).Should().BeEquivalentTo(AllPhaseSections);
    }

    [Fact]
    public void TheirTurn_Fight_ExpandsModelsAndMelee_ForcesAllFour()
    {
        var selection = new PhaseTurnSelection(GameTurn.Theirs, GamePhase.Fight);

        LivePlayModel.ExpandedSections(selection).Should()
            .BeEquivalentTo([UnitBlockSection.Models, UnitBlockSection.Melee]);
        LivePlayModel.ForcedSections(selection).Should().BeEquivalentTo(AllPhaseSections);
    }

    [Theory]
    [InlineData(GameTurn.Mine)]
    [InlineData(GameTurn.Theirs)]
    public void AStoredTurnOnlySelection_IsReadAsThatTurnsCommandPhase(GameTurn turn)
    {
        var stored = new PhaseTurnSelection(turn, null);

        LivePlayModel.Normalize(stored).Should().Be(new PhaseTurnSelection(turn, GamePhase.Command));
        LivePlayModel.ForcedSections(stored).Should()
            .BeEquivalentTo(LivePlayModel.ForcedSections(new PhaseTurnSelection(turn, GamePhase.Command)));
    }

    [Fact]
    public void NoStoredSelection_IsMyTurnCommand()
    {
        LivePlayModel.Normalize(null).Should().Be(new PhaseTurnSelection(GameTurn.Mine, GamePhase.Command));
    }

    [Fact]
    public void SectionName_MapsEveryUnitBlockSectionToItsDataSectionToken()
    {
        LivePlayModel.SectionName(UnitBlockSection.Models).Should().Be("models");
        LivePlayModel.SectionName(UnitBlockSection.Abilities).Should().Be("abilities");
        LivePlayModel.SectionName(UnitBlockSection.Ranged).Should().Be("ranged");
        LivePlayModel.SectionName(UnitBlockSection.Melee).Should().Be("melee");
        LivePlayModel.SectionName(UnitBlockSection.Keywords).Should().Be("keywords");
    }
}
