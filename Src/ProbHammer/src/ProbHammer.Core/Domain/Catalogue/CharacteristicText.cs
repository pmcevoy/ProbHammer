using System.Text.RegularExpressions;

namespace ProbHammer.Core.Domain.Catalogue;

/// <summary>Parses catalogue characteristic text (<c>6"</c>, <c>3+</c>, <c>-</c>, <c>D6+1</c>) into values.</summary>
public static class CharacteristicText
{
    /// <summary>True for BSData's "not applicable" marker - confirmed on M (a Fortification/
    /// terrain piece that cannot move, e.g. Feculent Gnarlmaw), OC (a piece that can never
    /// contribute to objective control, e.g. Heldrake), and Sv (an unarmoured terrain piece).
    /// Parses as 0, the same "0 means absent" convention already used for
    /// Statline.InSv.</summary>
    internal static bool IsNotApplicable(string text) => text == "-";

    internal static bool IsNA(string text) => text.Equals("N/A", StringComparison.OrdinalIgnoreCase);

    /// <summary>Strips a trailing measurement mark and parses the number. Usually a trailing `"`
    /// (5", 18"), but some flyers print a minimum-move constraint as e.g. `12+` instead of a fixed
    /// distance (confirmed on Heldrake, Hell Talon, Raven Strike Fighter) - `+` is stripped too,
    /// losing the "minimum, not exact" nuance rather than failing to parse at all. "N/A" (confirmed
    /// on the Deathstrike missile's own Range - it targets by a different rule entirely) parses as
    /// 0, same as "-". A literal "Melee" (confirmed on one "Ranged Weapons"-typeName profile,
    /// Greater Blight Drone [Legends] - a data-entry classification quirk, not a real ranged
    /// weapon) also parses as 0, mirroring MeleeWeapon's own fixed Range=0.</summary>
    public static int ParseMeasurement(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        text = text.Trim();
        if (IsNotApplicable(text) || IsNA(text) || text.Equals("Melee", StringComparison.OrdinalIgnoreCase)) return 0;
        return int.Parse(text.TrimEnd('"', '+'));
    }


    /// <summary>Parses a single-value threshold characteristic (Sv, BS, WS, LD) against the shape
    /// permitted for that specific characteristic (see <see cref="CharacteristicPattern"/>):
    /// digits with an optional trailing "+". An empty string, "N/A" (BSData's no-hit-roll-required
    /// marker on e.g. a Torrent weapon's BS/WS), or "-" (not applicable) parses as 0 regardless of
    /// characteristic. Anything else throws <see cref="AmbiguousCharacteristicException"/> instead
    /// of silently keeping one value. InSv is deliberately not one of this method's callers - its
    /// caveated/multi-value forms need entry-scoped ability resolution, not a single regex; see
    /// the importer's own invulnerable-save resolution.</summary>
    public static int ParseThreshold(string? text, CharacteristicPattern expectedPattern)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        text = text.Trim();
        if (IsNotApplicable(text) || IsNA(text)) return 0;

        var match = expectedPattern.Pattern.Match(text);
        if (!match.Success)
            throw new AmbiguousCharacteristicException(expectedPattern.Characteristic, text);

        return int.Parse(match.Groups[1].Value);
    }

    /// <summary>Parses a plain integer characteristic (W, OC, S, AP - AP already carries its own
    /// negative sign in source data, matching WeaponProfile.Ap's convention). "-" (not applicable,
    /// confirmed on OC) parses as 0. A trailing "+" (confirmed on a Deathwatch Terminator Squad
    /// weapon's Strength, "8+") is stripped, same as the measurement/threshold parsers.</summary>
    public static int ParsePlainInt(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        text = text.Trim();
        return IsNotApplicable(text) ? 0 : int.Parse(text.TrimEnd('+'));
    }

    /// <summary>A plain integer, or dice when the text is a roll (the Zzap gun's Strength is 2D6).</summary>
    public static ScalarCharacteristicView ParseIntOrDice(string? text) =>
        text is not null && text.Trim() is var trimmed && trimmed.Contains('D', StringComparison.OrdinalIgnoreCase)
            ? ParseDamage(trimmed)
            : ParsePlainInt(text);

    /// <summary>Parses a weapon's Damage characteristic text into a fully-resolved (uncaveated,
    /// no contributing abilities) <see cref="ScalarCharacteristicView"/>, mirroring how every
    /// other <see cref="WeaponProfile"/> characteristic is already constructed at this call
    /// site.</summary>
    public static ScalarCharacteristicView ParseDamage(string? text)
    {
        var dice = DiceExpression.Parse(text ?? "0");
        return ScalarCharacteristicView.Resolved(dice, dice, []);
    }
}

/// <summary>Thrown by ParseThreshold when a threshold characteristic's text doesn't match its
/// allowed single-value shape (see <see cref="CharacteristicPattern"/>), and by
/// the importer's ResolveInvulnerableSave when InSv text matches none of its
/// recognized shapes, or a footnoted value has no resolvable candidate ability (see
/// the importer's ResolveCaveatAbility). Carries both the characteristic name
/// and the raw offending text as properties, not just baked into the message, so a catching
/// corpus-wide test can check a failure against a maintained "known limitation" allowlist without
/// needing to parse <see cref="Exception.Message"/>.</summary>
public class AmbiguousCharacteristicException(string characteristic, string text)
    : Exception($"Unexpected text for characteristic: {characteristic}={text}")
{
    public string Text { get; } = text;
    public string Characteristic { get; } = characteristic;
}

/// <summary>The exact single-value shape ParseThreshold
/// accepts for one named characteristic, plus that name for use in a thrown
/// <see cref="AmbiguousCharacteristicException"/>'s message and properties. Sv/BS/WS/LD each get
/// their own instance (identical patterns today) so a future divergence for one characteristic
/// doesn't silently affect the others. InSv is not one of these - it has its own, richer
/// resolution in the importer's ResolveInvulnerableSave, not a single
/// regex.</summary>
public partial class CharacteristicPattern
{
    private CharacteristicPattern(string characteristic, Regex pattern)
    {
        Characteristic = characteristic;
        Pattern = pattern;
    }

    internal static readonly CharacteristicPattern Ws = new("Ws", WsRegex());
    internal static readonly CharacteristicPattern Bs = new("Bs", BsRegex());
    internal static readonly CharacteristicPattern Sv = new("Sv", SvRegex());
    internal static readonly CharacteristicPattern Ld = new("Ld", LdRegex());

    public string Characteristic { get; init; }
    public Regex Pattern { get; init; }

    [GeneratedRegex(@"^(\d+)[+]?$")]
    private static partial Regex WsRegex();

    [GeneratedRegex(@"^(\d+)[+]?$")]
    private static partial Regex BsRegex();

    [GeneratedRegex(@"^(\d+)[+]?$")]
    private static partial Regex SvRegex();

    [GeneratedRegex(@"^(\d+)[+]?$")]
    private static partial Regex LdRegex();
}
