using System.Text.Json.Serialization;

namespace ProbHammer.Core.Domain.Import.Warmind;

/// <summary>
/// A decoded Warmind share code, in Warmind's compact field names. Nicknames, keyword choices,
/// character upgrades, per-model names, wargear lists and battle-ready/open-play flags are not read.
/// </summary>
public sealed record WarmindListDto
{
    [JsonPropertyName("n")] public string? Name { get; init; }
    [JsonPropertyName("f")] public required string Faction { get; init; }

    /// <summary><c>10e</c> or <c>11e</c>; Warmind treats a missing edition as 11e.</summary>
    [JsonPropertyName("e")] public string? Edition { get; init; }

    [JsonPropertyName("l")] public int? PointsLimit { get; init; }
    [JsonPropertyName("d")] public IReadOnlyList<string> Detachments { get; init; } = [];
    [JsonPropertyName("di")] public string? Disposition { get; init; }

    /// <summary>Absent for a standard list; <c>cp</c> (Combat Patrol) or another special game type otherwise.</summary>
    [JsonPropertyName("g")] public string? GameType { get; init; }

    [JsonPropertyName("u")] public required IReadOnlyList<WarmindListUnitDto> Units { get; init; }
}

public sealed record WarmindListUnitDto
{
    [JsonPropertyName("i")] public required string DatasheetId { get; init; }

    /// <summary>Index into the datasheet's <c>pricing</c> tiers.</summary>
    [JsonPropertyName("t")] public int Tier { get; init; }

    [JsonPropertyName("af")] public string? AlliedFaction { get; init; }
    [JsonPropertyName("c")] public WarmindListCompositionDto Composition { get; init; } = new();

    /// <summary>Index in the list's units of the unit this one is attached to.</summary>
    [JsonPropertyName("at")] public int? AttachedTo { get; init; }

    [JsonPropertyName("wl")] public int? Warlord { get; init; }
    [JsonPropertyName("en")] public string? Enhancement { get; init; }
    [JsonPropertyName("ep")] public int? EnhancementPoints { get; init; }
    [JsonPropertyName("ed")] public string? EnhancementDetachment { get; init; }
    [JsonPropertyName("ug")] public string? Upgrade { get; init; }
    [JsonPropertyName("up")] public int? UpgradePoints { get; init; }
    [JsonPropertyName("w")] public int? WargearPoints { get; init; }
}

public sealed record WarmindListCompositionDto
{
    /// <summary>Model count per composition model type.</summary>
    [JsonPropertyName("counts")]
    public IReadOnlyDictionary<string, int> Counts { get; init; } = new Dictionary<string, int>();

    /// <summary>Per model type, how many models took each option.</summary>
    [JsonPropertyName("weapons")]
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> Weapons { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, int>>();

    /// <summary>Per model type, each model's own options, recorded when models' loadouts differ.</summary>
    [JsonPropertyName("inst")]
    public IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, int>>> Instances { get; init; } =
        new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, int>>>();
}
