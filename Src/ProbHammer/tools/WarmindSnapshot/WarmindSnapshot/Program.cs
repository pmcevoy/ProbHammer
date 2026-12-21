using ProbHammer.Tools.WarmindSnapshot;

if (args.Length == 0 || args[0] != "refresh")
{
    Console.Error.WriteLine(
        "usage: WarmindSnapshot refresh [--bundle <file>]... [--out <dir>] [--raw <dir>] [--overrides <file>]");
    return 2;
}

var repoRoot = FindRepoRoot();
var bundlePaths = Options("--bundle");
var outDirectory = Option("--out") ?? Path.Combine(repoRoot, "src", "ProbHammer.Web", "Warmind");
var rawDirectory = Option("--raw") ?? Path.Combine(repoRoot, "tools", "WarmindSnapshot", "raw");
var overridesPath = Option("--overrides") ??
                    Path.Combine(repoRoot, "tools", "WarmindSnapshot", "statline-overrides.json");

try
{
    IReadOnlyList<BundleChunk> chunks;
    if (bundlePaths.Count > 0)
    {
        chunks = bundlePaths.Select(p => new BundleChunk(Path.GetFileName(p), File.ReadAllText(p))).ToList();
    }
    else
    {
        using var http = new HttpClient();
        chunks = await BundleDownloader.DownloadAsync(http);
        foreach (var chunk in chunks)
            Console.WriteLine($"Downloaded {chunk.Name} ({chunk.Source.Length:N0} chars)");
    }

    var report = SnapshotRefresh.Run(chunks, outDirectory, rawDirectory,
        StatlineResolver.FromOverridesFile(overridesPath),
        DateTimeOffset.UtcNow);
    Console.WriteLine(report);
    return 0;
}
catch (SnapshotRefreshException e)
{
    Console.Error.WriteLine($"Refresh failed; the snapshot is unchanged.\n{e.Message}");
    return 1;
}

string? Option(string name) => Options(name).LastOrDefault();

List<string> Options(string name) =>
    Enumerable.Range(0, args.Length - 1).Where(i => args[i] == name).Select(i => args[i + 1]).ToList();

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "ProbHammer.sln")))
            return dir.FullName;
    throw new SnapshotRefreshException("Run from inside the repository, or pass --out and --overrides.");
}