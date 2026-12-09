using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;

namespace ProbHammer.Tests.Domain.Import.Warmind;

public static class WarmindTestData
{
    /// <summary>The share code captured from https://warmind.online/l/YV99UC46Y2 (the December Templars list).</summary>
    public static string DecemberTemplarsCode { get; } = File.ReadAllText(RepoPath("data", "warmind-templars-multi-weapons-2026-12.wmr1")).Trim();

    /// <summary>Encodes list JSON the way Warmind does: <c>WMR1</c> + base64 of raw deflate.</summary>
    public static string Encode(string json)
    {
        using var compressed = new MemoryStream();
        using (var deflate = new DeflateStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
            deflate.Write(Encoding.UTF8.GetBytes(json));
        return "WMR1" + Convert.ToBase64String(compressed.ToArray());
    }

    public static string RepoPath(string folder, string file, [CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "..", "..", folder, file));
}
