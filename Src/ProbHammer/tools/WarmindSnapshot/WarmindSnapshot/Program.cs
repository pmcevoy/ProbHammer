using ProbHammer.Tools.WarmindSnapshot;

if (args.Length == 0 || args[0] != "refresh")
{
    Console.Error.WriteLine("usage: WarmindSnapshot refresh [--bundle <file>] [--out <dir>] [--overrides <file>]");
    return 2;
}

var repoRoot = FindRepoRoot();
var bundlePath = Option("--bundle");
var outDirectory = Option("--out") ?? Path.Combine(repoRoot, "src", "ProbHammer.Web", "Warmind");
var overridesPath = Option("--overrides") ??
                    Path.Combine(repoRoot, "tools", "WarmindSnapshot", "statline-overrides.json");

try
{
    string bundleName, bundleSource;
    if (bundlePath is not null)
    {
        bundleName = Path.GetFileName(bundlePath);
        bundleSource = await File.ReadAllTextAsync(bundlePath);
    }
    else
    {
        using var http = new HttpClient();
        (bundleName, bundleSource) = await BundleDownloader.DownloadAsync(http);
        Console.WriteLine($"Downloaded {bundleName} ({bundleSource.Length:N0} chars)");
    }

    var report = SnapshotRefresh.Run(bundleName, bundleSource, outDirectory,
        StatlineResolver.FromOverridesFile(overridesPath), DateTimeOffset.UtcNow);
    Console.WriteLine(report);
    return 0;
}
catch (SnapshotRefreshException e)
{
    Console.Error.WriteLine($"Refresh failed; the snapshot is unchanged.\n{e.Message}");
    return 1;
}

string? Option(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "ProbHammer.sln")))
            return dir.FullName;
    throw new SnapshotRefreshException("Run from inside the repository, or pass --out and --overrides.");
}