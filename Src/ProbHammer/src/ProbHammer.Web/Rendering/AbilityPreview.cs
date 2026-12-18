using System.Text.RegularExpressions;

namespace ProbHammer.Web.Rendering;

/// <summary>The first non-blank line of an ability's text with its emphasis and bracket markup
/// removed, for the Abilities section's one-line preview.</summary>
public static partial class AbilityPreview
{
    [GeneratedRegex(@"\[([^\[\]]+)\]")]
    private static partial Regex BracketPattern();

    public static string FirstLine(string text)
    {
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
        return BracketPattern().Replace(line, "$1").Replace("^^", "").Replace("*", "").Trim();
    }
}