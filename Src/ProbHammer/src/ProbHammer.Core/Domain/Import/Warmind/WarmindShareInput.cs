using System.Text.RegularExpressions;

namespace ProbHammer.Core.Domain.Import.Warmind;

public enum WarmindShareInputKind
{
    /// <summary>A 10-character code to resolve through Warmind's list-link service.</summary>
    Link,

    /// <summary>A <c>WMR1…</c> share code, decodable without a network call.</summary>
    Code
}

/// <summary>A recognized Warmind share link or share code. The patterns follow Warmind's own importer.</summary>
public sealed partial record WarmindShareInput(WarmindShareInputKind Kind, string Value)
{
    public const string CodePrefix = "WMR1";

    public const string UnrecognizedMessage =
        "Paste a Warmind share link (https://warmind.online/l/…) or a share code starting with WMR1. "
        + "You'll find both under Share on your list in Warmind.";

    public static WarmindShareInput Recognize(string? text) =>
        TryRecognize(text) ?? throw new WarmindImportException(UnrecognizedMessage);

    public static WarmindShareInput? TryRecognize(string? text)
    {
        var trimmed = (text ?? "").Trim();
        if (trimmed.Length == 0)
            return null;
        if (trimmed.StartsWith(CodePrefix, StringComparison.Ordinal))
            return new(WarmindShareInputKind.Code, trimmed);

        var link = LinkPattern().Match(trimmed) is { Success: true } byHost
            ? byHost
            : PrettyLinkPattern().Match(trimmed);
        if (link.Success)
        {
            var code = link.Groups[1].Value.ToUpperInvariant();
            return LinkCodePattern().IsMatch(code) ? new(WarmindShareInputKind.Link, code) : null;
        }

        if (PrettyCodePattern().Match(trimmed) is { Success: true } pretty)
        {
            try
            {
                var code = Uri.UnescapeDataString(pretty.Groups[1].Value);
                if (code.StartsWith(CodePrefix, StringComparison.Ordinal))
                    return new(WarmindShareInputKind.Code, code);
            }
            catch (UriFormatException)
            {
            }
        }

        return null;
    }

    [GeneratedRegex(@"\bwarmind\.online/l/([A-Za-z0-9]{10})(?![A-Za-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"#/pretty\?(?:[^#\s]*&)?l=([A-Za-z0-9]{10})(?![A-Za-z0-9])")]
    private static partial Regex PrettyLinkPattern();

    [GeneratedRegex(@"#/pretty\?(?:[^#\s]*&)?c=([^&\s#]+)")]
    private static partial Regex PrettyCodePattern();

    [GeneratedRegex("^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{10}$")]
    private static partial Regex LinkCodePattern();
}