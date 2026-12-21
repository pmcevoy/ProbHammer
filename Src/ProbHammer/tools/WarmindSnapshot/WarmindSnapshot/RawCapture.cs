using System.Text.Json;
using System.Text.Json.Nodes;

namespace ProbHammer.Tools.WarmindSnapshot;

/// <summary>The raw capture's files, keyed by '/'-separated relative path, and its report lines.</summary>
public sealed record RawCapture(IReadOnlyDictionary<string, byte[]> Files, IReadOnlyList<string> Report)
{
    public static RawCapture Build(IReadOnlyList<JsonNode> staticTables, IReadOnlyList<JsonObject> factions)
    {
        var factionIds = factions.Select(f => f["id"]!.GetValue<string>()).ToHashSet();
        var files = factions.ToDictionary(f => $"catalogue/{f["id"]!.GetValue<string>()}.json",
            f => SnapshotStore.Render(f));
        var report = new List<string>();
        var claimed = new HashSet<JsonNode>(ReferenceEqualityComparer.Instance);

        foreach (var named in RawTables.Named)
        {
            var matches = staticTables.Where(t => named.Matches(t, factionIds)).ToList();
            claimed.UnionWith(matches);
            var distinct = DistinctByContent(matches);
            if (distinct.Count == 0)
            {
                report.Add($"raw table not found: {named.Path}");
                continue;
            }

            if (distinct.Count > 1)
            {
                report.Add($"raw table {named.Path}: {distinct.Count} different tables match its shape; none written");
                continue;
            }

            if (named.SplitPerFaction)
                foreach (var (faction, slice) in distinct[0].AsObject())
                    files[$"{named.Path}/{faction}.json"] = SnapshotStore.Render(slice!);
            else
                files[named.Path] = SnapshotStore.Render(distinct[0]);
        }

        var unclaimed = staticTables
            .Where(t => RawTables.FactionKeyed(t, factionIds) is not null)
            .Where(t => !claimed.Contains(t) && !RawTables.IsIgnored(t, factionIds));
        foreach (var table in DistinctByContent(unclaimed))
            report.Add(Describe(table, RawTables.FactionKeyed(table, factionIds)!));

        return new RawCapture(files, report);
    }

    /// <summary>Clears the raw capture folder and writes every file.</summary>
    public void Write(string directory)
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
        foreach (var (path, content) in Files)
        {
            var fullPath = Path.Combine([directory, .. path.Split('/')]);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllBytes(fullPath, content);
        }
    }

    private static List<JsonNode> DistinctByContent(IEnumerable<JsonNode> tables) =>
        tables.DistinctBy(t => t.ToJsonString()).ToList();

    private static string Describe(JsonNode table, JsonObject keyed)
    {
        var where = ReferenceEquals(table, keyed) ? "" : " (under \"11e\")";
        var first = keyed.First().Value;
        var fields = first switch
        {
            JsonObject o => string.Join(", ", o.Select(kv => kv.Key)),
            JsonArray { Count: > 0 } a when a[0] is JsonObject e => "list of { " +
                                                                    string.Join(", ", e.Select(kv => kv.Key)) + " }",
            JsonArray a => $"list of {(a.Count > 0 ? a[0]?.GetValueKind() : JsonValueKind.Undefined)}",
            _ => first?.GetValueKind().ToString() ?? "null",
        };
        return $"unclaimed faction-keyed table{where}: keys {string.Join(", ", keyed.Select(kv => kv.Key))}; "
               + $"first entry: {fields}";
    }
}