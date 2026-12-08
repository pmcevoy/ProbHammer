using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProbHammer.Tools.WarmindSnapshot;

/// <summary>Maps a composition model type to one of its datasheet's statline labels.</summary>
public sealed partial class StatlineResolver(IReadOnlyDictionary<string, string> overrides)
{
    public static readonly StatlineResolver NoOverrides = new(new Dictionary<string, string>());

    /// <summary>Overrides are keyed <c>faction-id/datasheet-id/model type</c>, valued with a statline label.</summary>
    public static StatlineResolver FromOverridesFile(string? path)
    {
        if (path is null || !File.Exists(path))
            return NoOverrides;
        var overrides = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))
                        ?? new Dictionary<string, string>();
        return new StatlineResolver(overrides);
    }

    public static string OverrideKey(string factionId, string datasheetId, string modelType) =>
        $"{factionId}/{datasheetId}/{modelType}";

    /// <param name="statMatch">Warmind's own statline hint for the model type, when it has one.</param>
    public string? Resolve(string factionId, string datasheetId, string modelType, IReadOnlyList<string> labels,
        string? statMatch = null)
    {
        if (overrides.TryGetValue(OverrideKey(factionId, datasheetId, modelType), out var forced))
            return labels.Contains(forced) ? forced : null;
        if (statMatch is not null && labels.Contains(statMatch))
            return statMatch;

        var model = Normalize(modelType);
        var normalized = labels.Select(l => (Label: l, Key: Normalize(l))).ToList();

        var exact = normalized.Where(l => l.Key == model).ToList();
        if (exact.Count == 1)
            return exact[0].Label;

        var containing = normalized.Where(l => model.Contains(l.Key) || l.Key.Contains(model)).ToList();
        if (containing.Count == 1)
            return containing[0].Label;

        return labels.Count == 1 ? labels[0] : null;
    }

    private static string Normalize(string name)
    {
        var text = name.ToLowerInvariant().Replace("*", "").Replace('’', '\'').Replace('‘', '\'');
        text = Whitespace().Replace(text, " ").Trim();
        return text.EndsWith('s') ? text[..^1] : text;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}