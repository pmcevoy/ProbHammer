using System.Text.RegularExpressions;

namespace ProbHammer.Tools.WarmindSnapshot;

public sealed record BundleChunk(string Name, string Source);

public static partial class BundleDownloader
{
    private static readonly Uri BuilderPage = new("https://warmind.online/builder/index.html");

    public static async Task<IReadOnlyList<BundleChunk>> DownloadAsync(HttpClient http)
    {
        var page = await http.GetStringAsync(BuilderPage);
        var names = ChunkNames(page);
        if (names.Count == 0)
            throw new SnapshotRefreshException("The builder page names no module scripts under /builder/assets/.");

        var chunks = new List<BundleChunk>();
        foreach (var name in names)
            chunks.Add(new BundleChunk(name, await http.GetStringAsync(new Uri(BuilderPage, $"assets/{name}"))));
        return chunks;
    }

    /// <summary>The <c>/builder/assets/*.js</c> files the page loads as a module script or a module preload.</summary>
    public static IReadOnlyList<string> ChunkNames(string builderPage) =>
        ChunkReference().Matches(builderPage).Select(m => m.Groups["name"].Value).Distinct().ToList();

    [GeneratedRegex("""<script\b(?=[^>]*\btype=["']module["'])[^>]*\bsrc=["'](?:/builder/)?assets/(?<name>[\w.-]+\.js)["']|<link\b(?=[^>]*\brel=["']modulepreload["'])[^>]*\bhref=["'](?:/builder/)?assets/(?<name>[\w.-]+\.js)["']""")]
    private static partial Regex ChunkReference();
}
