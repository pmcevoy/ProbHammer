using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Rules;
using ProbHammer.Core.Domain.Catalogue.Warmind;
using ProbHammer.Core.Domain.Import;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Core.Domain.Roster;

namespace ProbHammer.Web.Services;

/// <summary>Builds a live <see cref="ArmyRoster"/> and its <see cref="RuleGlossary"/> from a stored import. Used by
/// the import page to validate before saving and by `/LivePlay` to rebuild on every request.</summary>
public interface IArmyRosterProvider
{
    ArmyRosterBuildResult Build(StoredArmyImport import);
}

public sealed record ArmyRosterBuildResult(ArmyRoster Roster, RuleGlossary Glossary);

public sealed class ArmyRosterProvider(
    WarmindCatalogue warmind,
    AbilityClassificationCatalogue classifications)
    : IArmyRosterProvider
{
    public ArmyRosterBuildResult Build(StoredArmyImport import)
    {
        var result = import switch
        {
            WarmindArmyImport warmindImport => BuildFromWarmind(warmindImport.ShareCode),
            _ => throw new ArgumentOutOfRangeException(nameof(import), import,
                "Unrecognized StoredArmyImport variant.")
        };

        DetachmentRuleInboundAbilityResolver.Apply(result.Roster.Units, result.Roster.Detachments, classifications);
        return result;
    }

    private ArmyRosterBuildResult BuildFromWarmind(string shareCode)
    {
        var list = WarmindShareCode.Decode(shareCode);
        var roster = WarmindRosterMapper.Map(list, warmind);
        var glossary = WarmindRuleGlossaryBuilder.Build(warmind.FindFaction(list.Faction)!, list.Detachments,
            warmind.WeaponKeywords);
        return new ArmyRosterBuildResult(roster, glossary);
    }
}