using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ProbHammer.Tools.WarmindSnapshot;

/// <summary>Reads and writes the snapshot folder: <c>factions/&lt;id&gt;.json</c>, <c>weapon-keywords.json</c>, <c>manifest.json</c>.</summary>
public static class SnapshotStore
{
    private const string FactionsFolder = "factions";
    private const string ManifestFile = "manifest.json";
    private const string WeaponKeywordsFile = "weapon-keywords.json";

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Renders every file in memory, then replaces the snapshot; nothing is written if rendering fails.</summary>
    public static void Write(string directory, NormalizedSnapshot snapshot, IReadOnlyList<BundleChunk> chunks,
        DateTimeOffset now)
    {
        var chunkList = new JsonArray(chunks.OrderBy(c => c.Name, StringComparer.Ordinal)
            .Select(c => (JsonNode)new JsonObject
            {
                ["name"] = c.Name,
                ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(c.Source))),
            })
            .ToArray());
        var previous = ReadManifest(directory);
        var refreshedAt = previous?["chunks"] is { } previousChunks && JsonNode.DeepEquals(previousChunks, chunkList)
            ? previous["refreshedAt"]!.GetValue<string>()
            : now.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");

        var factionDates = new JsonObject();
        foreach (var faction in snapshot.Factions)
            factionDates[Id(faction)] = faction["generatedAt"]!.DeepClone();
        var manifest = new JsonObject
        {
            ["chunks"] = chunkList,
            ["refreshedAt"] = refreshedAt,
            ["factions"] = factionDates,
        };

        var files = snapshot.Factions.ToDictionary(f => Path.Combine(FactionsFolder, Id(f) + ".json"), Render);
        files[WeaponKeywordsFile] = Render(snapshot.WeaponKeywords);
        files[ManifestFile] = Render(manifest);

        var factionsDirectory = Path.Combine(directory, FactionsFolder);
        Directory.CreateDirectory(factionsDirectory);
        foreach (var stale in Directory.GetFiles(factionsDirectory, "*.json")
                     .Where(f => !files.ContainsKey(Path.Combine(FactionsFolder, Path.GetFileName(f)))))
            File.Delete(stale);
        foreach (var (path, content) in files)
            File.WriteAllBytes(Path.Combine(directory, path), content);
    }

    public static JsonObject? ReadManifest(string directory) => ReadObject(Path.Combine(directory, ManifestFile));

    public static IReadOnlyDictionary<string, JsonObject> ReadFactions(string directory)
    {
        var factionsDirectory = Path.Combine(directory, FactionsFolder);
        if (!Directory.Exists(factionsDirectory))
            return new Dictionary<string, JsonObject>();
        return Directory.GetFiles(factionsDirectory, "*.json")
            .Select(f => ReadObject(f)!)
            .ToDictionary(Id);
    }

    private static JsonObject? ReadObject(string path) =>
        File.Exists(path) ? JsonNode.Parse(File.ReadAllBytes(path))?.AsObject() : null;

    /// <summary>Indented JSON, LF line endings, a trailing newline, key order kept.</summary>
    public static byte[] Render(JsonNode node)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
            node.WriteTo(writer);
        buffer.WriteByte((byte)'\n');
        return buffer.ToArray();
    }

    private static string Id(JsonObject faction) => faction["id"]!.GetValue<string>();
}