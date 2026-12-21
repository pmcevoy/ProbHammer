namespace ProbHammer.Tools.WarmindSnapshot.Tests;

internal static class BundleFixture
{
    public static string Source => Read("bundle.js");

    /// <summary>One named side table per line, <c>const &lt;name&gt;=...;</c>.</summary>
    public static string SideTables => Read("side-tables.js");

    public static IReadOnlyList<BundleChunk> Chunk(string name, string source) =>
        [new(name, source), new("side-tables.js", SideTables)];

    public static string SideTable(string constName) =>
        SideTables.Split('\n').Single(l => l.StartsWith($"const {constName}="));

    public static string WithoutSideTable(string constName) => SideTables.Replace(SideTable(constName), "");

    public static string RawDirectory(string snapshotDirectory) => snapshotDirectory + "-raw";

    public static string TempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "warmind-snapshot-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    public static Dictionary<string, byte[]> ReadAllFiles(string directory) =>
        Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(directory, f), File.ReadAllBytes);

    private static string Read(string fixture) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture));
}