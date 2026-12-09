using FluentAssertions;

namespace ProbHammer.Tests.Domain.Catalogue.Warmind;

public class WarmindSnapshotInvariantTests
{
    [Fact]
    public void EveryModelType_NamesOneOfItsDatasheetsStatlines()
    {
        var problems =
            from factionId in CheckedInSnapshot.Catalogue.FactionIds
            from unit in CheckedInSnapshot.Catalogue.FindFaction(factionId)!.Units
            from model in unit.Composition.Models
            where unit.Statlines.All(s => s.Label != model.Statline)
            select $"{factionId} / {unit.Id} / {model.Name} -> '{model.Statline}'";

        problems.Should().BeEmpty();
    }

    [Fact]
    public void EveryOption_CarriesWeaponsAGrantedAbilityOrItsOwnRuleText()
    {
        var problems =
            from factionId in CheckedInSnapshot.Catalogue.FactionIds
            from unit in CheckedInSnapshot.Catalogue.FindFaction(factionId)!.Units
            from model in unit.Composition.Models
            from @group in model.WeaponGroups
            from option in @group.Options
            where option.Weapons.Count == 0 && option.GrantsAbility.Count == 0 && string.IsNullOrWhiteSpace(option.Text)
            select $"{factionId} / {unit.Id} / {model.Name} / {@group.Name} / {option.Name}";

        problems.Should().BeEmpty();
    }
}