using System.Globalization;
using System.Text.RegularExpressions;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Warmind;
using ProbHammer.Core.Domain.Roster;

namespace ProbHammer.Core.Domain.Import.Warmind;

/// <summary>Builds roster units from a decoded Warmind list and the catalogue snapshot.</summary>
public static partial class WarmindRosterMapper
{
    public static ArmyRoster Map(WarmindListDto list, WarmindCatalogue catalogue)
    {
        var faction = FindFaction(catalogue, list.Faction);
        var detachments = list.Detachments.Select(name =>
                faction.Detachments.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new WarmindImportException($"{faction.Name} has no Detachment '{name}'."))
            .ToList();

        var units = new List<Unit>();
        var pointsSpent = 0;
        foreach (var listUnit in list.Units)
        {
            var unitFaction = listUnit.AlliedFaction is { } allied ? FindFaction(catalogue, allied) : faction;
            var sheet = unitFaction.Units.FirstOrDefault(u => u.Id == listUnit.DatasheetId)
                        ?? throw new WarmindImportException(
                            $"Unknown datasheet '{listUnit.DatasheetId}' in {unitFaction.Name}; " +
                            "the Warmind catalogue snapshot may need a refresh.");
            if (sheet.Legends)
                throw new WarmindImportException(
                    $"{sheet.Name} is a Legends unit, and Legends units are not supported.");
            if (listUnit.Tier < 0 || listUnit.Tier >= sheet.Pricing.Count)
                throw new WarmindImportException($"{sheet.Name} has no pricing tier {listUnit.Tier}.");

            units.Add(BuildUnit(unitFaction, sheet, listUnit, FindEnhancement(listUnit, detachments)));
            pointsSpent += sheet.Pricing[listUnit.Tier].Points + (listUnit.WargearPoints ?? 0) +
                           (listUnit.EnhancementPoints ?? 0) + (listUnit.UpgradePoints ?? 0);
        }

        var pointsLimit = list.PointsLimit ?? 0;
        return new ArmyRoster(
            list.Name ?? "",
            pointsSpent,
            [faction.Name],
            detachments.Select(d =>
                new ResolvedDetachment(d.Name,
                    d.Rules.Select(r => new DetachmentRule(r.Name, r.Description)).ToList())),
            list.Disposition ?? "",
            pointsLimit switch { <= 1000 => "Incursion", <= 2000 => "Strike Force", _ => "Onslaught" },
            pointsLimit,
            CombatUnits(list, units));
    }

    private static WarmindFaction FindFaction(WarmindCatalogue catalogue, string id) =>
        catalogue.FindFaction(id) ?? throw new WarmindImportException(
            $"Unknown faction '{id}'; the Warmind catalogue snapshot may need a refresh.");

    /// <summary>An Enhancement is looked up in its recorded Detachment when there is one, otherwise in every selected one.</summary>
    private static WarmindEnhancement? FindEnhancement(WarmindListUnitDto unit,
        IReadOnlyList<WarmindDetachment> detachments)
    {
        var name = unit.Enhancement ?? unit.Upgrade;
        if (name is null)
            return null;

        var searched = unit is { Enhancement: not null, EnhancementDetachment: { } recorded }
            ? detachments.Where(d => string.Equals(d.Name, recorded, StringComparison.OrdinalIgnoreCase))
            : detachments;
        return searched.SelectMany(d => d.Enhancements.Concat(d.Upgrades))
                   .FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))
               ?? throw new WarmindImportException($"No selected Detachment has the Enhancement or upgrade '{name}'.");
    }

    /// <summary>Units attached to another become Leaders in that unit's Attached Unit; the rest stand alone.</summary>
    private static List<ICombatUnit> CombatUnits(WarmindListDto list, IReadOnlyList<Unit> units)
    {
        for (var i = 0; i < list.Units.Count; i++)
        {
            if (list.Units[i].AttachedTo is { } target &&
                (target < 0 || target >= units.Count || target == i || list.Units[target].AttachedTo is not null))
                throw new WarmindImportException($"{units[i].Name} is attached to a unit that is not in the list.");
        }

        var result = new List<ICombatUnit>();
        for (var i = 0; i < units.Count; i++)
        {
            if (list.Units[i].AttachedTo is not null)
                continue;
            var leaders = Enumerable.Range(0, units.Count).Where(j => list.Units[j].AttachedTo == i)
                .Select(j => units[j]).ToList();
            result.Add(leaders.Count == 0 ? units[i] : new AttachedUnit(units[i], leaders));
        }

        return result;
    }

    /// <summary>
    /// One unit's datasheet and model lines. Each model gets its type's fixed weapons plus its chosen
    /// options; models of one type with the same weapons and wargear abilities share a model line.
    /// An Enhancement's granted weapons go to the first model line.
    /// </summary>
    public static Unit BuildUnit(WarmindFaction faction, WarmindDatasheet sheet, WarmindListUnitDto unit,
        WarmindEnhancement? enhancement = null)
    {
        var models = sheet.Composition.Models;
        var grantedNames = models
            .SelectMany(m => m.WeaponGroups).SelectMany(g => g.Options).SelectMany(o => o.GrantsAbility)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var grantedWeapons = enhancement?.GrantsWeapon ?? [];
        var squadLeaders = SquadLeaders(sheet);
        var datasheet = WarmindDatasheetFactory.Create(faction, sheet with
        {
            Abilities = sheet.Abilities.Where(a => !grantedNames.Contains(a.Name)).ToList(),
            Weapons = [.. sheet.Weapons, .. grantedWeapons],
            Statlines = sheet.Statlines
                .SelectMany(s => squadLeaders
                    .Where(l => string.Equals(l.Statline, s.Label, StringComparison.OrdinalIgnoreCase))
                    .Select(l => s with { Label = l.Name })
                    .Append(s))
                .ToList()
        });

        foreach (var name in unit.Composition.Counts.Keys.Where(name => FindModelType(sheet, name) is null))
            throw new WarmindImportException($"{sheet.Name} has no model type '{name}'.");

        var recorded = MigrateRecordedOptions(sheet, unit.Composition.Weapons);
        var modelLines = new List<ModelLine>();
        foreach (var modelType in models)
        {
            var count = unit.Composition.Counts
                .FirstOrDefault(c => string.Equals(c.Key, modelType.Name, StringComparison.OrdinalIgnoreCase)).Value;
            if (count <= 0)
                continue;

            var loadouts = unit.Composition.Instances.TryGetValue(modelType.Name, out var instances)
                ? InstanceLoadouts(sheet, modelType, instances, count)
                : AssignedLoadouts(sheet, modelType, recorded.GetValueOrDefault(modelType.Name, []), count);

            modelLines.AddRange(loadouts
                .Select(options => ModelLoadout(sheet, modelType, options))
                .GroupBy(loadout => loadout.Key)
                .Select(group => new ModelLine(squadLeaders.Contains(modelType) ? modelType.Name : modelType.Statline,
                    group.First().Weapons, group.Count(),
                    group.First().Abilities, displayName: modelType.Name)));
        }

        if (grantedWeapons.Count > 0 && modelLines.Count > 0)
        {
            var first = modelLines[0];
            modelLines[0] = new ModelLine(first.StatlineName, [.. first.Weapons, .. grantedWeapons.Select(w => w.Name)],
                first.Count, first.Abilities, first.Keywords, first.DisplayName);
        }

        return new Unit(datasheet, EnhancementAbilities(enhancement), modelLines);
    }

    // A squad leader (a Sergeant, Champion and the like) is the one model type fixed at exactly one
    // model on a profile other types share, unless its name is just that profile plus a weapon. It
    // gets its own copy of the profile, so it lists apart from the models it leads.
    private static IReadOnlySet<WarmindModelType> SquadLeaders(WarmindDatasheet sheet) =>
        sheet.Composition.Models
            .GroupBy(m => m.Statline, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Where(m => m is { Min: 1, Max: 1 } && !IsWeaponVariant(m)).ToList())
            .Where(fixedAtOne => fixedAtOne.Count == 1)
            .Select(fixedAtOne => fixedAtOne[0])
            .Where(l => !sheet.Statlines.Any(s => string.Equals(s.Label, l.Name, StringComparison.OrdinalIgnoreCase)))
            .ToHashSet();

    private static bool IsWeaponVariant(WarmindModelType model) =>
        model.Name.StartsWith(model.Statline + " with ", StringComparison.OrdinalIgnoreCase) ||
        model.Name.StartsWith(model.Statline + " w/ ", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<Ability> EnhancementAbilities(WarmindEnhancement? enhancement) =>
        enhancement is null
            ? []
            :
            [
                WarmindDatasheetFactory.MapAbility(
                    new WarmindRule { Name = enhancement.Name, Description = enhancement.Text },
                    AbilityOrigin.Enhancement),
                .. enhancement.Grants.Select(g => WarmindDatasheetFactory.MapAbility(g, AbilityOrigin.Enhancement))
            ];

    private sealed record Loadout(string Key, IReadOnlyList<string> Weapons, IReadOnlyList<Ability> Abilities);

    private sealed record Choice(int GroupIndex, WarmindOption Option);

    private static Loadout ModelLoadout(WarmindDatasheet sheet, WarmindModelType modelType, IEnumerable<Choice> choices)
    {
        var options = choices.Select(c => c.Option).ToList();
        var weapons = modelType.FixedWeapons.Select(w => w.Name)
            .Concat(options.SelectMany(o =>
                Enumerable.Repeat(o.Weapons.Select(w => w.Name), o.Count ?? 1).SelectMany(n => n)))
            .ToList();
        var abilities = options.SelectMany(o => WargearAbilities(sheet, o)).DistinctBy(a => a.Name).ToList();
        var key = string.Join("|", weapons.Order(StringComparer.OrdinalIgnoreCase)) + "||" +
                  string.Join("|", abilities.Select(a => a.Name).Order(StringComparer.OrdinalIgnoreCase));
        return new Loadout(key, weapons, abilities);
    }

    private static IEnumerable<Ability> WargearAbilities(WarmindDatasheet sheet, WarmindOption option)
    {
        foreach (var name in option.GrantsAbility)
        {
            var text = sheet.Abilities
                .FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase))
                ?.Description ?? option.Text ?? "";
            yield return GrantedAbility(name, text);
        }

        if (option.Weapons.Count == 0 && option.GrantsAbility.Count == 0 && !string.IsNullOrWhiteSpace(option.Text))
            yield return GrantedAbility(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(option.Name), option.Text);
    }

    private static Ability GrantedAbility(string name, string text) =>
        new() { Name = name, Text = text, Scope = AbilityScope.Unit, Origin = AbilityOrigin.OptionalGrant };

    /// <summary>Recorded per-model loadouts are taken as they are; models past the recorded ones take group defaults.</summary>
    private static List<List<Choice>> InstanceLoadouts(WarmindDatasheet sheet, WarmindModelType modelType,
        IReadOnlyList<IReadOnlyDictionary<string, int>> instances, int count)
    {
        var loadouts = instances.Take(count)
            .Select(instance => Migrate(sheet, modelType.Name, instance)
                .Where(r => string.Equals(r.ModelType, modelType.Name, StringComparison.OrdinalIgnoreCase))
                .SelectMany(r => Enumerable.Repeat(Resolve(sheet, modelType, r.Option), r.Count))
                .ToList())
            .ToList();
        while (loadouts.Count < count)
            loadouts.Add([]);
        foreach (var loadout in loadouts.Skip(instances.Count))
            AddDefaults(modelType, loadout);
        return loadouts;
    }

    /// <summary>
    /// Hands each recorded option to models in order, within its own group: a model takes one option
    /// per group, or up to the group's maximum for a <c>multi</c> group. A <c>one</c> group's models
    /// left without a choice take its first option.
    /// </summary>
    private static List<List<Choice>> AssignedLoadouts(WarmindDatasheet sheet, WarmindModelType modelType,
        IReadOnlyList<(string Option, int Count)> recorded, int count)
    {
        var loadouts = Enumerable.Range(0, count).Select(_ => new List<Choice>()).ToList();
        var choices = recorded.SelectMany(r => Enumerable.Repeat(Resolve(sheet, modelType, r.Option), r.Count))
            .ToList();

        foreach (var groupChoices in choices.GroupBy(c => c.GroupIndex))
        {
            var group = modelType.WeaponGroups[groupChoices.Key];
            var perModel = group.Kind == "multi" ? group.Max ?? int.MaxValue : 1;
            var model = 0;
            foreach (var choice in groupChoices)
            {
                while (model < count && loadouts[model].Count(c => c.GroupIndex == groupChoices.Key) >= perModel)
                    model++;
                if (model == count)
                    throw new WarmindImportException(
                        $"{sheet.Name}: more '{group.Name}' choices than {modelType.Name} models can take.");
                loadouts[model].Add(choice);
            }
        }

        foreach (var loadout in loadouts)
            AddDefaults(modelType, loadout);
        return loadouts;
    }

    private static void AddDefaults(WarmindModelType modelType, List<Choice> loadout)
    {
        for (var g = 0; g < modelType.WeaponGroups.Count; g++)
        {
            var group = modelType.WeaponGroups[g];
            if (group.Kind == "one" && group.Options.Count > 0 && loadout.All(c => c.GroupIndex != g))
                loadout.Add(new Choice(g, group.Options[0]));
        }
    }

    /// <summary>An option name, optionally suffixed <c>#n</c> to pick group n when several groups offer that name.</summary>
    private static Choice Resolve(WarmindDatasheet sheet, WarmindModelType modelType, string recordedName)
    {
        var suffix = GroupSuffix().Match(recordedName);
        var name = suffix.Success ? recordedName[..suffix.Index] : recordedName;
        int? groupIndex = suffix.Success ? int.Parse(suffix.Groups[1].Value) : null;

        for (var g = 0; g < modelType.WeaponGroups.Count; g++)
        {
            if (groupIndex is not null && g != groupIndex)
                continue;
            var option = modelType.WeaponGroups[g].Options
                .FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase));
            if (option is not null)
                return new Choice(g, option);
        }

        throw new WarmindImportException($"{sheet.Name}: {modelType.Name} has no option '{recordedName}'.");
    }

    private static Dictionary<string, List<(string Option, int Count)>> MigrateRecordedOptions(
        WarmindDatasheet sheet, IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> weapons)
    {
        var result = new Dictionary<string, List<(string Option, int Count)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (modelTypeName, options) in weapons)
        foreach (var (target, option, count) in Migrate(sheet, modelTypeName, options))
        {
            if (!result.TryGetValue(target, out var list))
                result[target] = list = [];
            list.Add((option, count));
        }

        return result;
    }

    /// <summary>
    /// Maps retired option names to current ones. A migration naming several old options applies once,
    /// pairing names by position when both sides have the same length; an empty target drops the
    /// option. A migration with a <c>fromModel</c> moves the option to its <c>model</c>.
    /// </summary>
    private static IEnumerable<(string ModelType, string Option, int Count)> Migrate(
        WarmindDatasheet sheet, string modelTypeName, IReadOnlyDictionary<string, int> recorded)
    {
        var modelType = FindModelType(sheet, modelTypeName);
        var applied = new HashSet<WarmindOptionMigration>();
        foreach (var (name, count) in recorded.Where(r => r.Value > 0))
        {
            var migration = modelType is null || IsCurrentOption(modelType, name)
                ? null
                : sheet.Composition.OptionMigrations.FirstOrDefault(m =>
                    Matches(m.FromModel ?? m.Model, modelTypeName) &&
                    m.From.Contains(name, StringComparer.OrdinalIgnoreCase));

            if (migration is null)
            {
                yield return (modelTypeName, name, count);
                continue;
            }

            var target = migration.FromModel is null ? modelTypeName : migration.Model ?? modelTypeName;
            if (migration.From.Count == migration.To.Count)
            {
                var index = migration.From.ToList()
                    .FindIndex(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase));
                yield return (target, migration.To[index], count);
            }
            else if (applied.Add(migration))
            {
                foreach (var to in migration.To)
                    yield return (target, to, count);
            }
        }
    }

    private static bool Matches(string? migrationModel, string modelTypeName) =>
        migrationModel is null || string.Equals(migrationModel, modelTypeName, StringComparison.OrdinalIgnoreCase);

    private static bool IsCurrentOption(WarmindModelType modelType, string recordedName)
    {
        var suffix = GroupSuffix().Match(recordedName);
        var name = suffix.Success ? recordedName[..suffix.Index] : recordedName;
        return modelType.WeaponGroups.SelectMany(g => g.Options)
            .Any(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private static WarmindModelType? FindModelType(WarmindDatasheet sheet, string name) =>
        sheet.Composition.Models.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"#(\d+)$")]
    private static partial Regex GroupSuffix();
}