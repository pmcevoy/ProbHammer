namespace ProbHammer.Tools.WarmindSnapshot;

public static class SnapshotRefresh
{
    /// <summary>Extracts and normalizes the snapshot and the raw capture, then writes both, returning the refresh report.</summary>
    public static string Run(IReadOnlyList<BundleChunk> chunks, string outDirectory, string rawDirectory,
        StatlineResolver statlines, DateTimeOffset now)
    {
        var tables = BundleTables.StaticTables(chunks.Select(c => c.Source));
        var located = BundleTables.Locate(tables);
        var snapshot = SnapshotNormalizer.Normalize(located, statlines);
        var raw = RawCapture.Build(tables, located.Factions);
        var report = RefreshReport.Describe(SnapshotStore.ReadFactions(outDirectory), snapshot);

        SnapshotStore.Write(outDirectory, snapshot, chunks, now);
        raw.Write(rawDirectory);
        return string.Join("\n", [report, .. raw.Report]);
    }
}