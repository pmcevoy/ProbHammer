using ProbHammer.Core.Domain.Catalogue;

namespace ProbHammer.Tools.AbilityPipeline.Extractor;

/// <summary>The extraction corpus's source-kind vocabulary. "Optional grant" is an ability a wargear
/// option grants (Impulsor's "Shield Dome"); "Core rule" is no longer produced, since Warmind inlines
/// core abilities as datasheet abilities.</summary>
public static class SourceKinds
{
    public const string DatasheetAbility = "Datasheet ability";
    public const string Enhancement = "Enhancement";
    public const string OptionalGrant = "Optional grant";
    public const string DetachmentRule = "Detachment rule";
    public const string CoreRule = "Core rule";
    public const string ArmyRule = "Army rule";
    public const string RawSharedRule = "raw shared rule";

    /// <summary>When one normalized text is seen under several kinds, the most specific (lowest) wins in
    /// <see cref="AbilityCorpusAggregator"/>.</summary>
    public static readonly IReadOnlyDictionary<string, int> Specificity = new Dictionary<string, int>
    {
        [DetachmentRule] = 0,
        [ArmyRule] = 1,
        [CoreRule] = 2,
        [Enhancement] = 3,
        [OptionalGrant] = 4,
        [DatasheetAbility] = 5,
        [RawSharedRule] = 6
    };

    public static string ForOrigin(AbilityOrigin origin) => origin switch
    {
        AbilityOrigin.Intrinsic => DatasheetAbility,
        AbilityOrigin.Enhancement => Enhancement,
        AbilityOrigin.OptionalGrant => OptionalGrant,
        AbilityOrigin.CoreRule => CoreRule,
        AbilityOrigin.ArmyRule => ArmyRule,
        AbilityOrigin.DetachmentRule => DetachmentRule,
        _ => throw new ArgumentOutOfRangeException(nameof(origin), origin, "Unrecognized AbilityOrigin")
    };
}
