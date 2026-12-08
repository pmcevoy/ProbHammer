namespace ProbHammer.Tools.WarmindSnapshot.Tests;

internal static class BundleFixture
{
    public static string Source => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "bundle.js"));

    public static string TempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "warmind-snapshot-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    public static Dictionary<string, byte[]> ReadAllFiles(string directory) =>
        Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(directory, f), File.ReadAllBytes);
}