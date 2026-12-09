using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ProbHammer.Core.Domain.Catalogue.Warmind;

/// <summary>
/// Reads the checked-in Warmind snapshot folder. A faction file is loaded on first use and cached
/// for the lifetime of this instance. Only ids listed in the manifest are read, since a faction id
/// arrives from a decoded share code.
/// </summary>
public sealed class WarmindCatalogue
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private readonly string _rootDirectory;
    private readonly ConcurrentDictionary<string, WarmindFaction> _factions = new(StringComparer.Ordinal);
    private readonly Lazy<IReadOnlyDictionary<string, WarmindWeaponKeyword>> _weaponKeywords;

    public WarmindCatalogue(string rootDirectory)
    {
        _rootDirectory = rootDirectory;
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(rootDirectory, "manifest.json")))!;
        FactionIds = manifest["factions"]!.AsObject().Select(f => f.Key).ToList();
        _weaponKeywords = new(() => Read<Dictionary<string, WarmindWeaponKeyword>>("weapon-keywords.json"));
    }

    public IReadOnlyList<string> FactionIds { get; }

    /// <summary>The weapon-keyword glossary, keyed by Warmind's lowercase key (<c>sustained hits</c>).</summary>
    public IReadOnlyDictionary<string, WarmindWeaponKeyword> WeaponKeywords => _weaponKeywords.Value;

    public WarmindFaction? FindFaction(string id) =>
        FactionIds.Contains(id)
            ? _factions.GetOrAdd(id, factionId => Read<WarmindFaction>(Path.Combine("factions", factionId + ".json")))
            : null;

    private T Read<T>(string relativePath) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(_rootDirectory, relativePath)), Options)
        ?? throw new InvalidDataException($"Warmind snapshot file '{relativePath}' is empty.");
}