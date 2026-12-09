using FluentAssertions;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Warmind;

namespace ProbHammer.Tests.Domain.Catalogue.Warmind;

public class WarmindDatasheetFactoryTests
{
    private static readonly WarmindFaction BlackTemplars = CheckedInSnapshot.Catalogue.FindFaction("black-templars")!;

    private static WarmindDatasheet Sheet(string id) => BlackTemplars.Units.Single(u => u.Id == id);

    [Fact]
    public void AStatlineValue_IsUsedDirectly()
    {
        var datasheet = WarmindDatasheetFactory.Create(BlackTemplars, Sheet("chaplain-grimaldus"));

        var inSv = datasheet.GetStatline("Grimaldus").InSv;
        inSv.IsCaveated.Should().BeFalse();
        inSv.Value.Should().Be(new InvulnerableSave(4, 4));
    }

    [Theory]
    [InlineData("This model has a 4+ invulnerable save.")]
    [InlineData("Every model in this unit has a 4+ invulnerable save.")]
    [InlineData("4+")]
    public void AnAllAttacksPhrasing_GivesAPlainValue_AndIsNotAGeneralAbility(string text)
    {
        var datasheet = WarmindDatasheetFactory.Create(BlackTemplars, WithInvulnerableSaveText(text));

        var inSv = datasheet.Statlines[0].Statline.InSv;
        inSv.IsCaveated.Should().BeFalse();
        inSv.Value.Should().Be(new InvulnerableSave(4, 4));
        datasheet.Abilities.Select(a => a.Name).Should().NotContain(WarmindDatasheetFactory.InvulnerableSaveAbilityName);
    }

    [Theory]
    [InlineData("Against ranged attacks, this model has a 5+ invulnerable save.")]
    [InlineData("Against ranged attacks only, this model has a 5+ invulnerable save.")]
    [InlineData("Models in this unit have a 5+ invulnerable save, but only against ranged attacks.")]
    public void ARangedOnlyPhrasing_GivesARangedOnlyValue(string text)
    {
        var inSv = WarmindDatasheetFactory.ResolveInvulnerableSave(null, InvulnerableSaveAbility(text));

        inSv.IsCaveated.Should().BeFalse();
        inSv.Value.Should().Be(new InvulnerableSave(0, 5));
    }

    [Fact]
    public void AnyOtherPhrasing_IsCaveated()
    {
        var ability = InvulnerableSaveAbility(
            "Models in this unit have a 5+ invulnerable save, improved to 4+ against melee attacks.");

        var inSv = WarmindDatasheetFactory.ResolveInvulnerableSave(null, ability);

        inSv.IsCaveated.Should().BeTrue();
        inSv.OriginalValue.Should().Be(new InvulnerableSave(5, 5));
        inSv.ContributingAbilities.Should().Equal(ability);
    }

    [Fact]
    public void AnArmyRuleOnADatasheet_HasArmyRuleOrigin()
    {
        var datasheet = WarmindDatasheetFactory.Create(BlackTemplars, Sheet("chaplain-grimaldus"));

        datasheet.Abilities.Single(a => a.Name == "Combat Doctrines").Origin.Should().Be(AbilityOrigin.ArmyRule);
        datasheet.Abilities.Single(a => a.Name == "Litanies of the Devout").Origin.Should().Be(AbilityOrigin.Intrinsic);
    }

    [Fact]
    public void Keywords_IncludeFactionKeywords()
    {
        var datasheet = WarmindDatasheetFactory.Create(BlackTemplars, Sheet("crusader-squad"));

        datasheet.Keywords.Should().Contain(["Infantry", "Adeptus Astartes", "Black Templars"]);
        datasheet.Keywords.Contains("ADEPTUS ASTARTES").Should().BeTrue();
    }

    [Fact]
    public void EveryWeaponOfTheDatasheet_ResolvesWithItsCharacteristics()
    {
        var datasheet = WarmindDatasheetFactory.Create(BlackTemplars, Sheet("chaplain-grimaldus"));

        var supercharge = datasheet.ResolveWeaponProfile("➤ Plasma Pistol - Supercharge");
        supercharge.Should().BeOfType<RangedWeapon>();
        supercharge.Range.Should().Be(12);
        supercharge.Ap.Value.Should().Be(new NumericCharacteristicValue(-3));
        supercharge.KeywordsText.Should().Equal("Hazardous", "Close-quarters");
        datasheet.ResolveWeaponProfile("Artificer Crozius").Should().BeOfType<MeleeWeapon>();
    }

    [Fact]
    public void EveryNonLegendsDatasheetInTheSnapshot_Builds()
    {
        var failures = new List<string>();
        foreach (var factionId in CheckedInSnapshot.Catalogue.FactionIds)
        {
            var faction = CheckedInSnapshot.Catalogue.FindFaction(factionId)!;
            foreach (var sheet in faction.Units.Where(u => !u.Legends))
            {
                try
                {
                    WarmindDatasheetFactory.Create(faction, sheet);
                }
                catch (Exception e)
                {
                    failures.Add($"{factionId}/{sheet.Id}: {e.Message}");
                }
            }
        }

        failures.Should().BeEmpty();
    }

    private static Ability InvulnerableSaveAbility(string text) => new()
    {
        Name = WarmindDatasheetFactory.InvulnerableSaveAbilityName,
        Text = text,
        Scope = AbilityScope.Unit,
        Origin = AbilityOrigin.Intrinsic
    };

    private static WarmindDatasheet WithInvulnerableSaveText(string text)
    {
        var sheet = Sheet("crusader-squad");
        return sheet with
        {
            Statlines = sheet.Statlines.Select(s => s with { InvSv = null }).ToList(),
            Abilities = [.. sheet.Abilities, new WarmindRule { Name = "Invulnerable Save", Description = text }]
        };
    }
}
