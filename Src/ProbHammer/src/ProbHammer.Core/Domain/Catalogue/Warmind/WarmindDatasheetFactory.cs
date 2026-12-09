using System.Text.RegularExpressions;

namespace ProbHammer.Core.Domain.Catalogue.Warmind;

/// <summary>Builds a <see cref="Datasheet"/> from a snapshot datasheet.</summary>
public static partial class WarmindDatasheetFactory
{
    public const string InvulnerableSaveAbilityName = "Invulnerable Save";

    public static Datasheet Create(WarmindFaction faction, WarmindDatasheet sheet)
    {
        var armyRuleNames = faction.ArmyRules.Select(r => r.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var invulnerableSaveAbility = sheet.Abilities
            .Where(a => IsInvulnerableSave(a.Name))
            .Select(a => MapAbility(a, AbilityOrigin.Intrinsic))
            .FirstOrDefault();

        var abilities = sheet.Abilities
            .Where(a => !IsInvulnerableSave(a.Name))
            .Select(a => MapAbility(a, armyRuleNames.Contains(a.Name) ? AbilityOrigin.ArmyRule : AbilityOrigin.Intrinsic));

        var statlines = sheet.Statlines
            .Select(s => (s.Label, MapStatline(s, invulnerableSaveAbility)))
            .ToList();

        return new Datasheet(
            sheet.Name,
            keywords: sheet.Keywords.Concat(sheet.FactionKeywords),
            abilities: abilities,
            statlines: statlines,
            weaponProfiles: AllWeapons(sheet).Select(MapWeapon));
    }

    public static WeaponProfile MapWeapon(WarmindWeapon weapon)
    {
        WeaponProfile profile = weapon.Kind == "melee"
            ? new MeleeWeapon(
                weapon.Name,
                DiceExpression.Parse(weapon.Attacks),
                CharacteristicText.ParseThreshold(weapon.Skill, CharacteristicPattern.Ws),
                CharacteristicText.ParseIntOrDice(weapon.Strength),
                CharacteristicText.ParsePlainInt(weapon.ArmourPenetration),
                CharacteristicText.ParseDamage(weapon.Damage))
            : new RangedWeapon(
                weapon.Name,
                CharacteristicText.ParseMeasurement(weapon.Range),
                DiceExpression.Parse(weapon.Attacks),
                CharacteristicText.ParseThreshold(weapon.Skill, CharacteristicPattern.Bs),
                CharacteristicText.ParseIntOrDice(weapon.Strength),
                CharacteristicText.ParsePlainInt(weapon.ArmourPenetration),
                CharacteristicText.ParseDamage(weapon.Damage));

        return profile with
        {
            KeywordsText = weapon.Keywords.Select(k => k.Trim()).Where(k => k.Length > 0).ToList()
        };
    }

    /// <summary>The statline's InvSv when it has one; otherwise what the "Invulnerable Save" ability's text says.</summary>
    public static InvulnerableSaveCharacteristicView ResolveInvulnerableSave(string? statlineValue, Ability? ability)
    {
        if (!string.IsNullOrWhiteSpace(statlineValue))
            return CharacteristicText.ParseThreshold(statlineValue, CharacteristicPattern.Sv) is var value and > 0
                ? InvulnerableSaveCharacteristicView.Resolved(value, value)
                : InvulnerableSaveCharacteristicView.None;
        if (ability is null)
            return InvulnerableSaveCharacteristicView.None;

        var text = ability.Text.Trim();
        if (AllAttacksPhrasing().Match(text) is { Success: true } allAttacks)
            return InvulnerableSaveCharacteristicView.Resolved(Digit(allAttacks), Digit(allAttacks));
        if (RangedOnlyPhrasing().Match(text) is { Success: true } rangedOnly)
            return InvulnerableSaveCharacteristicView.Resolved(0, Digit(rangedOnly));

        var firstValue = AnySaveValue().Match(text);
        if (!firstValue.Success)
            throw new InvalidOperationException(
                $"'{InvulnerableSaveAbilityName}' text names no save value: '{ability.Text}'.");
        return InvulnerableSaveCharacteristicView.Caveated(Digit(firstValue), Digit(firstValue), ability);
    }

    private static IEnumerable<WarmindWeapon> AllWeapons(WarmindDatasheet sheet)
    {
        var models = sheet.Composition.Models;
        return sheet.Weapons
            .Concat(models.SelectMany(m => m.FixedWeapons))
            .Concat(models.SelectMany(m => m.WeaponGroups).SelectMany(g => g.Options).SelectMany(o => o.Weapons))
            .DistinctBy(w => w.Name, StringComparer.OrdinalIgnoreCase);
    }

    private static Statline MapStatline(WarmindStatline statline, Ability? invulnerableSaveAbility) =>
        new(
            M: CharacteristicText.ParseMeasurement(statline.M),
            T: CharacteristicText.ParsePlainInt(statline.T),
            Sv: CharacteristicText.ParseThreshold(statline.Sv, CharacteristicPattern.Sv),
            W: CharacteristicText.ParsePlainInt(statline.W),
            Ld: CharacteristicText.ParseThreshold(statline.Ld, CharacteristicPattern.Ld),
            Oc: CharacteristicText.ParsePlainInt(statline.Oc))
        {
            InSv = ResolveInvulnerableSave(statline.InvSv, invulnerableSaveAbility)
        };

    public static Ability MapAbility(WarmindRule rule, AbilityOrigin origin) =>
        new() { Name = rule.Name, Text = rule.Description, Scope = AbilityScope.Unit, Origin = origin };

    private static bool IsInvulnerableSave(string name) =>
        string.Equals(name, InvulnerableSaveAbilityName, StringComparison.OrdinalIgnoreCase);

    private static int Digit(Match match) => int.Parse(match.Groups["v"].Value);

    [GeneratedRegex(@"^(?:(?<v>\d)\+|This model has a (?<v>\d)\+ invulnerable save\.|Every model in this unit has a (?<v>\d)\+ invulnerable save\.)$")]
    private static partial Regex AllAttacksPhrasing();

    [GeneratedRegex(@"^(?:Against ranged attacks(?: only)?, this model has a (?<v>\d)\+ invulnerable save\.|Models in this unit have a (?<v>\d)\+ invulnerable save, but only against ranged attacks\.)$")]
    private static partial Regex RangedOnlyPhrasing();

    [GeneratedRegex(@"(?<v>\d)\+")]
    private static partial Regex AnySaveValue();
}
