using System.Text.RegularExpressions;
using ProbHammer.Core.Domain.Catalogue.Rules;

namespace ProbHammer.Core.Domain.Catalogue.Warmind;

/// <summary>
/// Builds a roster's rule glossary from the snapshot: the faction's army rules and selected
/// Detachments' rules first, so they win a name clash, then the weapon-keyword glossary, then every
/// datasheet ability of the faction (first text per name).
/// </summary>
public static partial class WarmindRuleGlossaryBuilder
{
    public static RuleGlossary Build(WarmindFaction faction, IEnumerable<string> selectedDetachments,
        IReadOnlyDictionary<string, WarmindWeaponKeyword> weaponKeywords)
    {
        var selected = selectedDetachments.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var factionRules = faction.ArmyRules
            .Concat(faction.Detachments.Where(d => selected.Contains(d.Name)).SelectMany(d => d.Rules));
        var keywordRules = weaponKeywords.Select(entry =>
            new RuleDefinition(KeywordName(entry.Value.Title), [entry.Key], entry.Value.Text, []));
        var abilities = faction.Units.SelectMany(u => u.Abilities);

        return RuleGlossary.BuildFrom(factionRules.Select(Definition)
            .Concat(keywordRules)
            .Concat(abilities.Select(Definition)));
    }

    /// <summary>A keyword title without its placeholders: "Anti-{KW} {Y}" → "Anti", "Sustained Hits {X}" → "Sustained Hits".</summary>
    public static string KeywordName(string title) => Placeholder().Replace(title, "").TrimEnd(' ', '-');

    private static RuleDefinition Definition(WarmindRule rule) => new(rule.Name, [], rule.Description, []);

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex Placeholder();
}
