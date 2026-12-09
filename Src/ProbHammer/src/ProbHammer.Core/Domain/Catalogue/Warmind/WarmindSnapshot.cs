using System.Text.Json.Serialization;

namespace ProbHammer.Core.Domain.Catalogue.Warmind;

/// <summary>One <c>factions/&lt;id&gt;.json</c> file of the checked-in Warmind snapshot.</summary>
public sealed record WarmindFaction
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string Version { get; init; } = "";
    public string GeneratedAt { get; init; } = "";
    public IReadOnlyList<WarmindRule> ArmyRules { get; init; } = [];
    public IReadOnlyList<WarmindDetachment> Detachments { get; init; } = [];
    public IReadOnlyList<WarmindDatasheet> Units { get; init; } = [];
}

/// <summary>A named rule text: an army rule, Detachment rule, datasheet ability or granted ability.</summary>
public sealed record WarmindRule
{
    public required string Name { get; init; }
    public required string Description { get; init; }
}

public sealed record WarmindDetachment
{
    public required string Name { get; init; }
    public IReadOnlyList<WarmindRule> Rules { get; init; } = [];
    public IReadOnlyList<WarmindStratagem> Stratagems { get; init; } = [];
    public IReadOnlyList<WarmindEnhancement> Enhancements { get; init; } = [];
    public IReadOnlyList<WarmindEnhancement> Upgrades { get; init; } = [];
}

public sealed record WarmindStratagem
{
    public required string Name { get; init; }
    public int Cost { get; init; }
    public string Turn { get; init; } = "";
    public string When { get; init; } = "";
    public string? Target { get; init; }
    public string Effect { get; init; } = "";
    public string? Category { get; init; }
}

/// <summary>An Enhancement or a Detachment upgrade: both share this shape.</summary>
public sealed record WarmindEnhancement
{
    public required string Name { get; init; }
    public int Points { get; init; }
    public string Text { get; init; } = "";
    public IReadOnlyList<string> RestrictedTo { get; init; } = [];
    public IReadOnlyList<WarmindRule> Grants { get; init; } = [];
    public IReadOnlyList<WarmindWeapon> GrantsWeapon { get; init; } = [];
}

public sealed record WarmindDatasheet
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string Role { get; init; } = "";
    public IReadOnlyList<string> Keywords { get; init; } = [];
    public IReadOnlyList<string> FactionKeywords { get; init; } = [];

    /// <summary>Warmind's Legends flag; ProbHammer does not import Legends units.</summary>
    public bool Legends { get; init; }
    public IReadOnlyList<WarmindStatline> Statlines { get; init; } = [];
    public IReadOnlyList<WarmindWeapon> Weapons { get; init; } = [];
    public IReadOnlyList<WarmindRule> Abilities { get; init; } = [];
    public WarmindComposition Composition { get; init; } = new();
    public IReadOnlyList<WarmindPricing> Pricing { get; init; } = [];
    public IReadOnlyList<string> AttachTo { get; init; } = [];
}

/// <summary>Characteristics stay as Warmind's text (<c>6"</c>, <c>3+</c>, <c>-</c>).</summary>
public sealed record WarmindStatline
{
    public required string Label { get; init; }
    public string M { get; init; } = "";
    public string T { get; init; } = "";
    public string Sv { get; init; } = "";
    public string W { get; init; } = "";
    public string Ld { get; init; } = "";
    [JsonPropertyName("OC")] public string Oc { get; init; } = "";
    public string? InvSv { get; init; }
}

public sealed record WarmindWeapon
{
    public required string Name { get; init; }

    /// <summary><c>ranged</c> or <c>melee</c>.</summary>
    public required string Kind { get; init; }

    public string Range { get; init; } = "";
    [JsonPropertyName("a")] public string Attacks { get; init; } = "";
    public string Skill { get; init; } = "";
    [JsonPropertyName("s")] public string Strength { get; init; } = "";
    [JsonPropertyName("ap")] public string ArmourPenetration { get; init; } = "";
    [JsonPropertyName("d")] public string Damage { get; init; } = "";
    public IReadOnlyList<string> Keywords { get; init; } = [];
}

public sealed record WarmindComposition
{
    public IReadOnlyList<WarmindModelType> Models { get; init; } = [];
    public IReadOnlyList<WarmindOptionMigration> OptionMigrations { get; init; } = [];
}

public sealed record WarmindModelType
{
    public required string Name { get; init; }

    /// <summary>The label of the datasheet statline this model type uses, resolved at refresh time.</summary>
    public required string Statline { get; init; }

    public int? Min { get; init; }
    public int? Max { get; init; }
    public IReadOnlyList<WarmindWeapon> FixedWeapons { get; init; } = [];
    public IReadOnlyList<WarmindWeaponGroup> WeaponGroups { get; init; } = [];
}

public sealed record WarmindWeaponGroup
{
    public required string Name { get; init; }

    /// <summary><c>one</c>, <c>multi</c> or <c>optional</c>.</summary>
    public string Kind { get; init; } = "one";

    public int? Min { get; init; }
    public int? Max { get; init; }
    public IReadOnlyList<WarmindOption> Options { get; init; } = [];
}

public sealed record WarmindOption
{
    public required string Name { get; init; }
    public int? Count { get; init; }
    public IReadOnlyList<WarmindWeapon> Weapons { get; init; } = [];

    /// <summary>Wargear rule text, or for an option with weapons only a loadout instruction.</summary>
    public string? Text { get; init; }

    /// <summary>Names of the abilities this option gives, e.g. <c>Storm Shield</c>.</summary>
    public IReadOnlyList<string> GrantsAbility { get; init; } = [];
}

/// <summary>Maps retired option names to current ones; a missing <see cref="Model"/> applies to every model type.</summary>
public sealed record WarmindOptionMigration
{
    public IReadOnlyList<string> From { get; init; } = [];
    public IReadOnlyList<string> To { get; init; } = [];
    public string? Model { get; init; }
    public string? FromModel { get; init; }
}

public sealed record WarmindPricing
{
    public int Models { get; init; }
    public int Points { get; init; }
    public IReadOnlyDictionary<string, int>? Counts { get; init; }
}

/// <summary>One <c>weapon-keywords.json</c> entry; <see cref="Kind"/> is <c>weapon</c> or <c>keyword</c>.</summary>
public sealed record WarmindWeaponKeyword
{
    public required string Title { get; init; }
    public required string Kind { get; init; }
    public required string Text { get; init; }
}