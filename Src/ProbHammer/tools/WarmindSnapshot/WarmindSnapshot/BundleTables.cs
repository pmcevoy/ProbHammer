using System.Text.Json.Nodes;

namespace ProbHammer.Tools.WarmindSnapshot;

public sealed record BundleTables(IReadOnlyList<JsonObject> Factions, JsonObject WeaponKeywords)
{
    /// <summary>Parses each chunk on its own and searches the static tables of all of them.</summary>
    public static BundleTables Locate(params IReadOnlyList<string> chunkSources) =>
        Locate(StaticTables(chunkSources));

    public static IReadOnlyList<JsonNode> StaticTables(IEnumerable<string> chunkSources) =>
        chunkSources.SelectMany(StaticLiteralWalker.StaticInitializers).ToList();

    public static BundleTables Locate(IReadOnlyList<JsonNode> staticTables)
    {
        var catalogue = Single(staticTables.Where(IsCatalogue).ToList(), "11e datasheet catalogue");
        var glossary = Single(staticTables.Where(IsWeaponKeywordGlossary).ToList(), "weapon-keyword glossary");

        var factions = catalogue.AsArray()
            .Select(f => f!.AsObject())
            .Where(f => f["edition"]?.GetValue<string>() == "11e")
            .ToList();
        if (factions.Count == 0)
            throw new SnapshotRefreshException("The datasheet catalogue holds no 11e factions.");

        return new BundleTables(factions, glossary.AsObject());
    }

    private static JsonNode Single(List<JsonNode> matches, string what) => matches.Count switch
    {
        1 => matches[0],
        0 => throw new SnapshotRefreshException($"Could not find the {what} in the bundle."),
        _ => throw new SnapshotRefreshException(
            $"Found {matches.Count} tables matching the {what}'s shape; expected exactly one."),
    };

    private static bool IsCatalogue(JsonNode table) =>
        table is JsonArray { Count: > 0 } array
        && array.All(e => e is JsonObject o
                          && o["id"] is JsonValue
                          && o["edition"] is JsonValue
                          && o["units"] is JsonArray
                          && o["armyRules"] is JsonArray
                          && o["detachments"] is JsonArray);

    private static bool IsWeaponKeywordGlossary(JsonNode table) =>
        table is JsonObject { Count: > 0 } obj
        && obj.All(kv => kv.Value is JsonObject entry
                         && entry["title"] is JsonValue
                         && entry["text"] is JsonValue
                         && entry["kind"]?.GetValue<string>() is "weapon" or "keyword");
}