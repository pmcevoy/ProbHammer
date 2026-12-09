using System.Text.Json.Serialization;

namespace ProbHammer.Core.Domain.Import;

/// <summary>What the session stores for an imported list: the source-level input, never a built roster.
/// A stored discriminator this type no longer knows loads as no list.</summary>
[JsonPolymorphic]
[JsonDerivedType(typeof(WarmindArmyImport), "warmind")]
public abstract record StoredArmyImport;

/// <summary>A Warmind list, stored as its share code (a link is stored as the code it resolved to).</summary>
public sealed record WarmindArmyImport(string ShareCode) : StoredArmyImport;
