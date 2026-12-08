using System.Text;
using System.Text.Json.Nodes;

namespace ProbHammer.Tools.WarmindSnapshot;

/// <summary>What a refresh changed against the snapshot it replaced.</summary>
public static class RefreshReport
{
    public static string Describe(IReadOnlyDictionary<string, JsonObject> previous, NormalizedSnapshot current)
    {
        var report = new StringBuilder();
        var currentIds = current.Factions.Select(f => f["id"]!.GetValue<string>()).ToHashSet();

        foreach (var faction in current.Factions)
        {
            var id = faction["id"]!.GetValue<string>();
            if (!previous.TryGetValue(id, out var before))
            {
                report.AppendLine($"{id}: new faction");
                continue;
            }

            var dateBefore = before["generatedAt"]?.GetValue<string>();
            var dateNow = faction["generatedAt"]?.GetValue<string>();
            if (dateBefore == dateNow)
                continue;

            report.AppendLine($"{id}: catalogue date {dateBefore} -> {dateNow}");
            Diff(report, "datasheets", Names(before["units"], "id"), Names(faction["units"], "id"));
            Diff(report, "Detachments", Names(before["detachments"], "name"), Names(faction["detachments"], "name"));
            Diff(report, "Enhancements", Enhancements(before), Enhancements(faction));
        }

        foreach (var removed in previous.Keys.Where(k => !currentIds.Contains(k)).Order(StringComparer.Ordinal))
            report.AppendLine($"{removed}: faction removed");

        return report.Length == 0 ? "No changes." : report.ToString().TrimEnd();
    }

    private static void Diff(StringBuilder report, string what, IReadOnlyList<string> before,
        IReadOnlyList<string> now)
    {
        var added = now.Except(before).ToList();
        var removed = before.Except(now).ToList();
        if (added.Count > 0)
            report.AppendLine($"  added {what}: {string.Join(", ", added)}");
        if (removed.Count > 0)
            report.AppendLine($"  removed {what}: {string.Join(", ", removed)}");
    }

    private static List<string> Names(JsonNode? list, string field) =>
        list?.AsArray().Select(e => e![field]!.GetValue<string>()).ToList() ?? [];

    private static List<string> Enhancements(JsonObject faction) =>
        faction["detachments"]!.AsArray()
            .SelectMany(d => Names(d!["enhancements"], "name").Concat(Names(d["upgrades"], "name"))
                .Select(e => $"{d["name"]!.GetValue<string>()} / {e}"))
            .ToList();
}
