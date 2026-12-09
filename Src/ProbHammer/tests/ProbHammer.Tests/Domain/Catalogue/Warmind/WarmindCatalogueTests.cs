using FluentAssertions;
using ProbHammer.Core.Domain.Catalogue.Warmind;

namespace ProbHammer.Tests.Domain.Catalogue.Warmind;

public class WarmindCatalogueTests
{
    [Fact]
    public void FindFaction_LoadsTheCheckedInBlackTemplarsFile()
    {
        var faction = CheckedInSnapshot.Catalogue.FindFaction("black-templars")!;

        faction.Name.Should().Be("Black Templars");
        var squad = faction.Units.Single(u => u.Name == "Crusader Squad");
        squad.Statlines.Select(s => s.Label).Should().Equal("Neophytes", "Initiate", "Sword Brother");
        squad.FactionKeywords.Should().Equal("Adeptus Astartes", "Black Templars");
        squad.Composition.Models.Single(m => m.Name == "Initiate with Special Weapon").Statline.Should().Be("Initiate");
        squad.Weapons.Should().Contain(w => w.Name == "Bolt Pistol" && w.Strength == "5" && w.ArmourPenetration == "-1");
        faction.Detachments.Single(d => d.Name == "Assault Brethren").Enhancements
            .Single(e => e.Name == "Imperium's Sword").GrantsWeapon.Should().ContainSingle();
    }

    [Fact]
    public void FindFaction_ReturnsTheCachedFaction_OnASecondCall()
    {
        var catalogue = new WarmindCatalogue(CheckedInSnapshot.Root);

        catalogue.FindFaction("necrons").Should().BeSameAs(catalogue.FindFaction("necrons"));
    }

    [Theory]
    [InlineData("not-a-faction")]
    [InlineData("../manifest")]
    public void FindFaction_ReturnsNull_ForAnIdTheManifestDoesNotList(string id)
    {
        CheckedInSnapshot.Catalogue.FindFaction(id).Should().BeNull();
    }

    [Fact]
    public void WeaponKeywords_HoldsTheGlossary()
    {
        var keywords = CheckedInSnapshot.Catalogue.WeaponKeywords;

        keywords.Should().HaveCount(29);
        keywords["sustained hits"].Title.Should().Be("Sustained Hits {X}");
    }

    [Fact]
    public void FactionIds_ListsAll28Factions()
    {
        CheckedInSnapshot.Catalogue.FactionIds.Should().HaveCount(28).And.Contain("black-templars");
    }
}
