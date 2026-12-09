using System.Text.RegularExpressions;

namespace ProbHammer.Core.Domain.Catalogue.Rules;

/// <summary>A normalized-key index of rule definitions by name and alias, for rule-text popovers.</summary>
public sealed partial class RuleGlossary
{
    private readonly IReadOnlyDictionary<string, RuleDefinition> _byNormalizedKey;

    private RuleGlossary(IReadOnlyDictionary<string, RuleDefinition> byNormalizedKey)
    {
        _byNormalizedKey = byNormalizedKey;
    }

    /// <summary>Indexes each definition by its normalized Name and every normalized Alias; the first
    /// definition for a key wins.</summary>
    public static RuleGlossary BuildFrom(IEnumerable<RuleDefinition> definitions)
    {
        var index = new Dictionary<string, RuleDefinition>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            index.TryAdd(Normalize(definition.Name), definition);
            foreach (var alias in definition.Aliases)
                index.TryAdd(Normalize(alias), definition);
        }

        return new RuleGlossary(index);
    }

    /// <summary>Resolves a normalized bracket token (per <see cref="RuleTextTokenizer"/>) or a
    /// literal weapon-keyword tag (per `WeaponAbilityTags()`) by comparing its own
    /// <see cref="Normalize"/>d form against every rule's Name/Alias, normalized the same way -
    /// mirroring <see cref="Datasheet.TryGetStatline"/>/<see cref="Datasheet.TryResolveWeaponProfile"/>'s
    /// existing non-throwing-lookup convention.</summary>
    public RuleDefinition? TryResolve(string nameOrAlias) =>
        _byNormalizedKey.TryGetValue(Normalize(nameOrAlias), out var definition) ? definition : null;

    // A generic mechanic's Name/Alias appears bare in the glossary (e.g. "Sustained Hits"/
    // "SUSTAINED HITS", "Anti"/"ANTI"), but real ability/weapon text always appends a value or
    // (for Anti only) a target category to it (e.g. "SUSTAINED HITS 1", "ANTI-VEHICLE 3+") -
    // confirmed by Sustained Hits' and Anti's own rule text, which each document their referenced
    // form explicitly ("**[SUSTAINED HITS X]**", "**[ANTI-X Y+]**"). Normalize applies a small,
    // ordered pipeline so both sides of a comparison land on the same key regardless of that
    // appended value, casing, or punctuation. Order matters at every step:
    //   1. Drop a ": qualifier" (e.g. "LETHAL HITS: non-MONSTER/VEHICLE"), via the same split
    //      WeaponKeyword uses - the qualifier narrows the targets, it never names a different rule.
    //   2. Strip a trailing value/threshold/dice/placeholder suffix (a bare "x" placeholder, a
    //      digit run, a digit run with a trailing "+", or "d" + digits with an optional
    //      "+"-suffix, e.g. "d3") - must run before step 4, while the whitespace separator it
    //      matches on is still present.
    //   3. Collapse anything starting with "anti" followed by a space/hyphen boundary to bare
    //      "anti" - Anti's real referenced shape is two-part ("category" + "value", not just a
    //      trailing value), so trailing-suffix removal alone can't recover it. A
    //      blanket "cut at the first hyphen" rule was rejected as unsafe - "Twin-linked"'s hyphen
    //      is part of the rule's own name, not a category separator - so Anti gets this one named
    //      exception instead. The boundary check matters: without it, an
    //      unrelated word merely starting with "anti" (e.g. "Antimatter") would wrongly collapse
    //      too - and it must run before step 4 removes that same boundary character, or there
    //      would be nothing left to check.
    //   4. Strip everything that isn't a letter or digit (spaces, hyphens, slashes, "+")
    //      - this is also what makes a casing/hyphenation variant like "Twin-Linked" collapse to
    //      the same key as "TWIN-LINKED" with no separate casing rule needed.
    // Lowercasing happens first so every pattern below can use plain lowercase literals.
    private static string Normalize(string text)
    {
        var normalized = WeaponKeyword.SplitQualifier(text.ToLowerInvariant()).Head;
        foreach (var (pattern, replacement) in NormalizationSteps)
            normalized = pattern().Replace(normalized, replacement);

        return normalized;
    }

    private static readonly (Func<Regex> Pattern, string Replacement)[] NormalizationSteps =
    [
        (TrailingValueSuffixPattern, ""),
        (AntiPrefixPattern, "anti"),
        (PunctuationAndWhitespacePattern, ""),
    ];

    [GeneratedRegex(@"\s+(?:d\d+(?:\+\d+)?|\d+\+?|x)$")]
    private static partial Regex TrailingValueSuffixPattern();

    [GeneratedRegex(@"^anti[\s\-].*")]
    private static partial Regex AntiPrefixPattern();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex PunctuationAndWhitespacePattern();
}