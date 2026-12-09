using System.Text.Json.Nodes;

namespace ProbHammer.Tools.WarmindSnapshot;

/// <summary>Projects the bundle's tables onto the snapshot layout: chosen fields in a fixed order, source order kept.</summary>
public static class SnapshotNormalizer
{
    public static NormalizedSnapshot Normalize(BundleTables tables, StatlineResolver statlines)
    {
        var unmatched = new List<string>();
        var factions = tables.Factions.Select(f => Faction(f, statlines, unmatched)).ToList();
        if (unmatched.Count > 0)
            throw new SnapshotRefreshException(
                "Model types with no matching statline (add them to statline-overrides.json):\n  "
                + string.Join("\n  ", unmatched));

        var weaponKeywords = new JsonObject();
        foreach (var (key, entry) in tables.WeaponKeywords)
            weaponKeywords[key] = Pick(entry!.AsObject(), $"weapon keyword '{key}'", ["title", "kind", "text"], []);

        return new NormalizedSnapshot(factions, weaponKeywords);
    }

    private static JsonObject Faction(JsonObject source, StatlineResolver statlines, List<string> unmatched)
    {
        var id = Text(source, "id", "faction");
        var context = $"faction '{id}'";
        var faction = Pick(source, context, ["id", "name", "version", "generatedAt"], []);
        faction["armyRules"] = Map(source, "armyRules", context, (r, c) => Pick(r, c, ["name", "description"], []));
        faction["detachments"] = Map(source, "detachments", context, Detachment);
        faction["units"] = Map(source, "units", context, (u, c) => Unit(u, c, id, statlines, unmatched));
        return faction;
    }

    private static JsonObject Detachment(JsonObject source, string parent)
    {
        var context = $"{parent} Detachment '{Text(source, "name", parent)}'";
        var detachment = Pick(source, context, ["name"], []);
        detachment["rules"] = Map(source, "rules", context, (r, c) => Pick(r, c, ["name", "description"], []));
        detachment["stratagems"] = MapOptional(source, "stratagems", context,
            (s, c) => Pick(s, c, ["name", "cost", "turn", "when", "effect"], ["target", "category"]));
        detachment["enhancements"] = Map(source, "enhancements", context, Enhancement);
        detachment["upgrades"] = MapOptional(source, "upgrades", context, Enhancement);
        return detachment;
    }

    private static JsonObject Enhancement(JsonObject source, string parent)
    {
        var context = $"{parent} Enhancement '{Text(source, "name", parent)}'";
        var enhancement = Pick(source, context, ["name", "points", "text", "restrictedTo"], []);
        if (source["grants"] is JsonArray)
            enhancement["grants"] = Map(source, "grants", context, (g, c) => Pick(g, c, ["name", "description"], []));
        if (source["grantsWeapon"] is JsonArray)
            enhancement["grantsWeapon"] = Map(source, "grantsWeapon", context, Weapon);
        return enhancement;
    }

    private static JsonObject Unit(JsonObject source, string parent, string factionId, StatlineResolver statlines,
        List<string> unmatched)
    {
        var unitId = Text(source, "id", parent);
        var context = $"{parent} datasheet '{unitId}'";
        var unit = Pick(source, context, ["id", "name", "role", "keywords"], []);
        unit["factionKeywords"] = source["cardFactionKeywords"] is JsonArray factionKeywords
            ? factionKeywords.DeepClone()
            : new JsonArray();
        if (source["legends"] is JsonValue legends && legends.TryGetValue<bool>(out var isLegends) && isLegends)
            unit["legends"] = true;
        unit["statlines"] = Map(source, "statlines", context,
            (s, c) => Pick(s, c, ["label", "M", "T", "Sv", "W", "Ld", "OC"], ["InvSv"]));
        unit["weapons"] = Map(source, "weapons", context, Weapon);
        unit["abilities"] = Map(source, "abilities", context, (a, c) => Pick(a, c, ["name", "description"], []));

        var labels = unit["statlines"]!.AsArray().Select(s => s!["label"]!.GetValue<string>()).ToList();
        var composition = Required(source, "composition", context).AsObject();
        var compositionContext = $"{context} composition";
        unit["composition"] = new JsonObject
        {
            ["models"] = Map(composition, "models", compositionContext, (m, c) =>
            {
                var model = ModelType(m, c);
                var modelType = model["name"]!.GetValue<string>();
                var label = statlines.Resolve(factionId, unitId, modelType, labels,
                    m["statMatch"]?.GetValue<string>());
                if (label is null)
                    unmatched.Add($"{factionId} / {unitId} / {modelType} (statlines: {string.Join(", ", labels)})");
                model.Insert(1, "statline", label);
                return model;
            }),
            ["optionMigrations"] = MapOptional(composition, "optionMigrations", compositionContext,
                (m, c) =>
                {
                    var migration = Pick(m, c, ["from", "to"], ["model", "fromModel"]);
                    foreach (var field in new[] { "from", "to" })
                        if (migration[field] is JsonValue single)
                            migration[field] = new JsonArray(single.DeepClone());
                    return migration;
                }),
        };
        unit["pricing"] = Map(source, "pricing", context, (p, c) => Pick(p, c, ["models", "points"], ["counts"]));
        unit["attachTo"] = source["attachTo"] is JsonArray attachTo ? attachTo.DeepClone() : new JsonArray();
        return unit;
    }

    private static JsonObject ModelType(JsonObject source, string parent)
    {
        var context = $"{parent} model type '{Text(source, "name", parent)}'";
        var model = Pick(source, context, ["name"], ["min", "max"]);
        model["fixedWeapons"] = Map(source, "fixedWeapons", context, Weapon);
        model["weaponGroups"] = Map(source, "weaponGroups", context, (g, c) =>
        {
            var groupContext = $"{c} weapon group '{Text(g, "name", c)}'";
            var group = Pick(g, groupContext, ["name", "kind"], ["min", "max"]);
            group["options"] = Map(g, "options", groupContext, (o, oc) =>
            {
                var optionContext = $"{oc} option '{Text(o, "name", oc)}'";
                var option = Pick(o, optionContext, ["name"], ["count"]);
                option["weapons"] = Map(o, "weapons", optionContext, Weapon);
                foreach (var field in new[] { "text", "grantsAbility" })
                    if (o[field] is { } value)
                        option[field] = value.DeepClone();
                return option;
            });
            return group;
        });
        return model;
    }

    private static JsonObject Weapon(JsonObject source, string parent) =>
        Pick(source, $"{parent} weapon '{Text(source, "name", parent)}'",
            ["name", "kind", "range", "a", "skill", "s", "ap", "d", "keywords"], []);

    private static JsonObject Pick(JsonObject source, string context, string[] required, string[] optional)
    {
        var result = new JsonObject();
        foreach (var field in required)
            result[field] = Required(source, field, context).DeepClone();
        foreach (var field in optional)
            if (source[field] is { } value)
                result[field] = value.DeepClone();
        return result;
    }

    private static JsonArray Map(JsonObject source, string field, string context,
        Func<JsonObject, string, JsonObject> project)
    {
        if (Required(source, field, context) is not JsonArray array)
            throw new SnapshotRefreshException($"{context}: field '{field}' is not a list.");
        return new JsonArray(array.Select(e => (JsonNode?)project(e!.AsObject(), context)).ToArray());
    }

    private static JsonArray MapOptional(JsonObject source, string field, string context,
        Func<JsonObject, string, JsonObject> project) =>
        source[field] is null ? [] : Map(source, field, context, project);

    private static JsonNode Required(JsonObject source, string field, string context) =>
        source[field] ?? throw new SnapshotRefreshException($"{context}: missing field '{field}'.");

    private static string Text(JsonObject source, string field, string context) =>
        Required(source, field, context).GetValue<string>();
}

public sealed record NormalizedSnapshot(IReadOnlyList<JsonObject> Factions, JsonObject WeaponKeywords);