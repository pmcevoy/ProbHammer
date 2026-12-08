using System.Text.RegularExpressions;

namespace ProbHammer.Tools.WarmindSnapshot;

public static partial class BundleDownloader
{
    private static readonly Uri BuilderPage = new("https://warmind.online/builder/index.html");

    public static async Task<(string Name, string Source)> DownloadAsync(HttpClient http)
    {
        var page = await http.GetStringAsync(BuilderPage);
        var name = BundleName(page)
                   ?? throw new SnapshotRefreshException("The builder page names no assets/index-*.js bundle.");
        var source = await http.GetStringAsync(new Uri(BuilderPage, $"assets/{name}"));
        return (name, source);
    }

    public static string? BundleName(string builderPage) =>
        BundleReference().Match(builderPage) is { Success: true } match ? match.Groups[1].Value : null;

    [GeneratedRegex(@"assets/(index-[A-Za-z0-9_-]+\.js)")]
    private static partial Regex BundleReference();
}
