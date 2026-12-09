using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProbHammer.Core.Domain.Import.Warmind;

/// <summary>Decodes a <c>WMR1</c> share code: base64 of raw-deflate compressed JSON.</summary>
public static partial class WarmindShareCode
{
    /// <summary>Warmind's own cap on a decompressed list.</summary>
    public const int MaxDecodedBytes = 512 * 1024;

    public const string UnreadableMessage =
        "That Warmind share code could not be read. Copy it again from Warmind, or paste the share link instead.";

    public const string NotStandardListMessage =
        "Only standard army lists are supported, not Combat Patrol or other special game types.";

    public static WarmindListDto Decode(string code)
    {
        var list = TryRead(code) ?? throw new WarmindImportException(UnreadableMessage);
        if (list.Edition is { } edition && edition != "11e")
            throw new WarmindImportException(
                $"Only 11th edition lists are supported; this list was made for {EditionName(edition)}.");
        if (list.GameType is not null)
            throw new WarmindImportException(NotStandardListMessage);
        return list;
    }

    private static WarmindListDto? TryRead(string code)
    {
        if (!code.StartsWith(WarmindShareInput.CodePrefix, StringComparison.Ordinal))
            return null;
        var json = Inflate(code[WarmindShareInput.CodePrefix.Length..]);
        if (json is null)
            return null;

        try
        {
            var list = JsonSerializer.Deserialize<WarmindListDto>(json);
            return list is { Faction.Length: > 0 } ? list : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Inflate(string base64)
    {
        var digits = NonBase64().Replace(base64, "");
        if (digits.Length % 4 == 1)
            return null;
        digits = digits.PadRight(digits.Length + (4 - digits.Length % 4) % 4, '=');

        try
        {
            using var deflate = new DeflateStream(new MemoryStream(Convert.FromBase64String(digits)),
                CompressionMode.Decompress);
            var buffer = new byte[MaxDecodedBytes];
            var length = 0;
            int read;
            while (length < buffer.Length && (read = deflate.Read(buffer, length, buffer.Length - length)) > 0)
                length += read;
            if (length >= MaxDecodedBytes)
                return null;
            return Encoding.UTF8.GetString(buffer, 0, length);
        }
        catch (Exception e) when (e is FormatException or InvalidDataException)
        {
            return null;
        }
    }

    private static string EditionName(string edition) => edition switch
    {
        "10e" => "10th edition",
        _ => $"edition '{edition}'"
    };

    [GeneratedRegex("[^A-Za-z0-9+/]")]
    private static partial Regex NonBase64();
}
