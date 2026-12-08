namespace ProbHammer.Tools.WarmindSnapshot;

public static class SnapshotRefresh
{
    /// <summary>Extracts, normalizes and writes the snapshot, returning the refresh report.</summary>
    public static string Run(string bundleName, string bundleSource, string outDirectory, StatlineResolver statlines,
        DateTimeOffset now)
    {
        var snapshot = SnapshotNormalizer.Normalize(BundleTables.Locate(bundleSource), statlines);
        var report = RefreshReport.Describe(SnapshotStore.ReadFactions(outDirectory), snapshot);
        SnapshotStore.Write(outDirectory, snapshot, bundleName, bundleSource, now);
        return report;
    }
}
