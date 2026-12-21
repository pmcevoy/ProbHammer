using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ProbHammer.Tools.WarmindSnapshot;

/// <summary>A named 40K side table, found by its shape, and the raw capture path it is written to.</summary>
public sealed record RawTable(string Path, bool SplitPerFaction, Func<JsonNode, IReadOnlySet<string>, bool> Matches);

/// <summary>Every named side table's shape predicate, and the faction-keyed tables deliberately not captured.</summary>
public static partial class RawTables
{
    public static readonly IReadOnlyList<RawTable> Named =
    [
        new("rule-timing", true, (t, ids) => Each(FactionMap(t, ids), v =>
            v is JsonObject o && o["armyRules"] is JsonArray && o["detachments"] is JsonObject
            && o["units"] is JsonObject && o["enhancements"] is JsonObject)),
        new("army-rule-effects.json", false, (t, ids) => Each(FactionMap(t, ids), v => ListOf(v, IsRuleEffect))),
        new("detachment-rule-effects", true, (t, ids) => Each(FactionMap(t, ids), v =>
            v is JsonObject { Count: > 0 } o && o.All(kv => ListOf(kv.Value, IsRuleEffect)))),
        new("cp-gains/units.json", false, (t, ids) => CpGains(t, ids, e => Text(e!["unitId"]) is { Length: > 0 })),
        new("cp-gains/enhancements.json", false,
            (t, ids) => CpGains(t, ids, e => Text(e!["ruleId"])?.StartsWith("en_") == true)),
        new("points-changes.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            Has(v, "units", "newUnits", "goneUnits", "newDetachments", "goneDetachments"))),
        new("config/faction-keywords.json", false, (t, ids) =>
            FactionMap(t, ids)?.Count == ids.Count && Each(FactionMap(t, ids), IsKeywordList)),
        new("config/parent-faction-keywords.json", false, (t, ids) =>
            FactionMap(t, ids)?.Count < ids.Count && Each(FactionMap(t, ids), IsKeywordList)),
        new("config/faction-aliases.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            ListOf(v, e => Text(e) is { } s && s == s.ToLowerInvariant()))),
        new("config/faction-codes.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            Text(v) is { } s && FactionCode().IsMatch(s))),
        new("config/parent-faction.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            Text(v) is { } s && ids.Contains(s))),
        new("config/grand-alliance.json", false, (t, ids) =>
            Each(FactionMap(t, ids), v => Text(v) is { } s && AllianceName().IsMatch(s))
            && !Each(FactionMap(t, ids), v => ids.Contains(Text(v)!))),
        new("config/detachment-army-keywords.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            Has(v, "detachment", "keywords", "requires"))),
        new("config/detachment-allies.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            Has(v, "label", "detachment", "caps") && !Has(v, "units"))),
        new("config/allied-units.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            Has(v, "label", "units", "caps") && !Has(v, "detachment"))),
        new("config/allied-factions.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            v is JsonObject { Count: > 0 } o && o.All(kv => Has(kv.Value, "factionId", "caps")))),
        new("config/detachment-unit-copy-limits.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            v is JsonObject { Count: > 0 } o && o.All(kv => kv.Value is JsonObject { Count: > 0 } limits
                && limits.All(l => l.Value?.GetValueKind() == JsonValueKind.Number)))),
        new("config/unit-name-groups.json", false, (t, ids) => Each(FactionMap(t, ids), v =>
            v is JsonObject { Count: > 0 } o && o.All(kv => ListOf(kv.Value, e => Text(e) is not null)))),
    ];

    /// <summary>The 10e Crucible of Champions custom-character table.</summary>
    public static bool IsIgnored(JsonNode table, IReadOnlySet<string> factionIds) =>
        Each(FactionMap(table, factionIds), v => v is JsonObject o && o["archetypes"] is JsonArray);

    /// <summary>The faction-id-keyed object of a table keyed by faction directly or under <c>"11e"</c>.</summary>
    public static JsonObject? FactionKeyed(JsonNode table, IReadOnlySet<string> factionIds) =>
        FactionMap(table, factionIds) ?? FactionMap((table as JsonObject)?["11e"], factionIds);

    private static JsonObject? FactionMap(JsonNode? node, IReadOnlySet<string> factionIds) =>
        node is JsonObject { Count: > 0 } map && map.All(kv => factionIds.Contains(kv.Key)) ? map : null;

    private static bool Each(JsonObject? map, Func<JsonNode?, bool> predicate) =>
        map is not null && map.All(kv => predicate(kv.Value));

    private static bool CpGains(JsonNode table, IReadOnlySet<string> factionIds, Func<JsonNode?, bool> entry) =>
        Each(FactionMap((table as JsonObject)?["11e"], factionIds), v =>
            v is JsonObject { Count: > 0 } units && units.All(kv => ListOf(kv.Value, e =>
                Has(e, "unitId", "ruleId", "amount", "windows") && entry(e))));

    private static bool IsRuleEffect(JsonNode? entry) => Has(entry, "ruleName") && entry!["specs"] is JsonArray;

    private static bool IsKeywordList(JsonNode? list) =>
        ListOf(list, e => Text(e) is { Length: > 0 } s && char.IsUpper(s[0]));

    private static bool ListOf(JsonNode? node, Func<JsonNode?, bool> element) =>
        node is JsonArray { Count: > 0 } list && list.All(element);

    private static bool Has(JsonNode? node, params string[] keys) =>
        node is JsonObject o && keys.All(o.ContainsKey);

    private static string? Text(JsonNode? node) =>
        node?.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : null;

    [GeneratedRegex("^[A-Z]+$")]
    private static partial Regex FactionCode();

    [GeneratedRegex("^[a-z]+$")]
    private static partial Regex AllianceName();
}
