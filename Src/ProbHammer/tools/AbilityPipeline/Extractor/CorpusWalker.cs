using System.Globalization;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Warmind;

namespace ProbHammer.Tools.AbilityPipeline.Extractor;

/// <summary>One raw Name+Text occurrence collected during a corpus walk - many of these collapse
/// into a single <see cref="AbilityCorpusRecord"/> once grouped by normalized-text hash.</summary>
public readonly record struct RawOccurrence(string Name, string Text, string SourceKind, string Location);

/// <summary>Walks the Warmind catalogue snapshot once: army rules, Detachment rules, Enhancements and
/// their grants, datasheet abilities (wargear grants as Optional grant) and the weapon-keyword glossary.
/// Legends datasheets are skipped, since import rejects them.</summary>
public static class CorpusWalker
{
    public static IEnumerable<RawOccurrence> Walk(string snapshotPath, TextWriter log, CorpusVocabulary vocabulary,
        IReadOnlyCollection<string>? factionIds = null)
    {
        var catalogue = new WarmindCatalogue(snapshotPath);

        foreach (var (key, keyword) in catalogue.WeaponKeywords)
        {
            var name = WarmindRuleGlossaryBuilder.KeywordName(keyword.Title);
            CorpusVocabulary.Count(vocabulary.AbilityNames, name);
            yield return new RawOccurrence(name, keyword.Text, SourceKinds.RawSharedRule, $"weapon keyword '{key}'");
        }

        foreach (var factionId in catalogue.FactionIds.Where(id => factionIds is null || factionIds.Contains(id)))
        {
            var faction = catalogue.FindFaction(factionId)!;
            log.WriteLine($"  {faction.Name}");

            foreach (var rule in faction.ArmyRules)
            {
                CorpusVocabulary.Count(vocabulary.AbilityNames, rule.Name);
                yield return new RawOccurrence(rule.Name, rule.Description, SourceKinds.ArmyRule,
                    $"{factionId} :: army rule '{rule.Name}'");
            }

            foreach (var detachment in faction.Detachments)
            {
                foreach (var rule in detachment.Rules)
                    yield return new RawOccurrence(rule.Name, rule.Description, SourceKinds.DetachmentRule,
                        $"{factionId} :: detachment '{detachment.Name}' :: '{rule.Name}'");

                foreach (var enhancement in detachment.Enhancements.Concat(detachment.Upgrades))
                {
                    CorpusVocabulary.Count(vocabulary.AbilityNames, enhancement.Name);
                    yield return new RawOccurrence(enhancement.Name, enhancement.Text, SourceKinds.Enhancement,
                        $"{factionId} :: detachment '{detachment.Name}' :: enhancement '{enhancement.Name}'");

                    foreach (var grant in enhancement.Grants)
                        yield return new RawOccurrence(grant.Name, grant.Description, SourceKinds.Enhancement,
                            $"{factionId} :: enhancement '{enhancement.Name}' grants '{grant.Name}'");
                }
            }

            foreach (var sheet in faction.Units.Where(u => !u.Legends))
            {
                foreach (var occurrence in WalkDatasheet(faction, sheet, vocabulary))
                    yield return occurrence;
            }
        }
    }

    private static IEnumerable<RawOccurrence> WalkDatasheet(WarmindFaction faction, WarmindDatasheet sheet,
        CorpusVocabulary vocabulary)
    {
        var datasheet = WarmindDatasheetFactory.Create(faction, sheet);
        CountDatasheetNames(vocabulary, datasheet);

        var options = sheet.Composition.Models.SelectMany(m => m.WeaponGroups).SelectMany(g => g.Options).ToList();
        var granted = options.SelectMany(o => o.GrantsAbility).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var location = $"{faction.Id} :: '{sheet.Name}'";

        foreach (var ability in datasheet.Abilities)
        {
            var kind = granted.Contains(ability.Name)
                ? SourceKinds.OptionalGrant
                : SourceKinds.ForOrigin(ability.Origin);
            yield return new RawOccurrence(ability.Name, ability.Text, kind, $"{location} ability '{ability.Name}'");
        }

        var abilityNames = sheet.Abilities.Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var option in options.Where(o => !string.IsNullOrWhiteSpace(o.Text)))
        {
            var names = option.GrantsAbility.Where(n => !abilityNames.Contains(n)).ToList();
            if (option.Weapons.Count == 0 && option.GrantsAbility.Count == 0)
                names.Add(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(option.Name));

            foreach (var name in names)
            {
                CorpusVocabulary.Count(vocabulary.AbilityNames, name);
                yield return new RawOccurrence(name, option.Text!, SourceKinds.OptionalGrant,
                    $"{location} option '{option.Name}' grants '{name}'");
            }
        }
    }

    private static void CountDatasheetNames(CorpusVocabulary vocabulary, Datasheet datasheet)
    {
        foreach (var keyword in datasheet.Keywords)
            CorpusVocabulary.Count(vocabulary.UnitKeywords, keyword);

        foreach (var ability in datasheet.Abilities)
            CorpusVocabulary.Count(vocabulary.AbilityNames, ability.Name);

        foreach (var weaponName in datasheet.WeaponNames)
        {
            CorpusVocabulary.Count(vocabulary.WeaponNames, weaponName);
            foreach (var keyword in datasheet.ResolveWeaponProfile(weaponName).KeywordsText)
                CorpusVocabulary.Count(vocabulary.WeaponKeywords, keyword);
        }
    }
}