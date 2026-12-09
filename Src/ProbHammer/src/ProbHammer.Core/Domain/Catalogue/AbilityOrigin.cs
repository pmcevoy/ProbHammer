namespace ProbHammer.Core.Domain.Catalogue;

/// <summary>Distinguishes an intrinsic, always-true fact about a Datasheet from an optional,
/// player-selectable ability grant - see Datasheet's On-Demand Ability Resolution.</summary>
public enum AbilityOrigin
{
    Intrinsic,
    Enhancement,
    OptionalGrant,

    /// <summary>A datasheet-wide reference to a separately-defined Core rule (e.g. Deadly Demise,
    /// Firing Deck, Infiltrators). Always-exposed, like Intrinsic, not one of the on-demand
    /// optional grants.</summary>
    CoreRule,

    /// <summary>A datasheet-wide reference to a Core rule that IS one of the roster's Faction's
    /// known army-wide rules (Oath of Moment, a Chapter's own Vows, Nurgle's Gift (Aura), etc. -
    /// see <see cref="CoreRule"/> for how the distinction is made). Unlike every other Origin, an
    /// ArmyRule ability shared by multiple present components of one AttachedUnit is deduplicated
    /// into a single entry belonging to no component (see
    /// AttachedUnitAggregator.PromoteArmyRuleAbilities) and rendered in its own dedicated row,
    /// even for a standalone Unit with only one component - since it's an army-wide fact
    /// regardless of how many components in a given roster happen to reference it, not merely
    /// "shared by coincidence."</summary>
    ArmyRule,

    /// <summary>A synthesized Ability produced by matching a selected Detachment's own rule text
    /// (a <c>DetachmentRule</c>, not a Datasheet) against the resolved roster's units - see
    /// <see cref="ProbHammer.Core.Domain.Roster.DetachmentRuleInboundAbilityResolver"/>. Unlike
    /// every other value, this one is never produced by Datasheet resolution at all - it only ever
    /// enters an <c>ICombatUnit.InboundAbilities</c> list.</summary>
    DetachmentRule
}