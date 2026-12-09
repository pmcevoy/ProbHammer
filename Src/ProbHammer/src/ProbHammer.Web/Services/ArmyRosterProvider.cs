using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Bsdata;
using ProbHammer.Core.Domain.Catalogue.Rules;
using ProbHammer.Core.Domain.Catalogue.Warmind;
using ProbHammer.Core.Domain.Import;
using ProbHammer.Core.Domain.Import.BattleScribe;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Core.Domain.Roster;

namespace ProbHammer.Web.Services;

/// <summary>Builds a live <see cref="ArmyRoster"/> from a <see cref="StoredArmyImport"/>, dispatching
/// internally on which pipeline produced it: a <see cref="TextArmyImport"/> resolves its faction's
/// starting catalogue file, fetches (or builds and caches) its
/// <see cref="ResolvedBsdataCatalogue"/> via the app-wide <see cref="BsdataCatalogueCache"/>, then
/// runs <see cref="ArmyRosterEnricher"/>; a <see cref="BattleScribeArmyImport"/> runs
/// <see cref="BattleScribeRosterMapper"/> directly, with no BSData catalogue involvement at all.
/// Shared by the import page (to validate before committing to session) and
/// `/LivePlay`'s own rebuild-fresh-every-request path (the session stores the
/// intermediate, not the graph) so both call sites share one orchestration instead of duplicating
/// it, regardless of which format was originally submitted.</summary>
public interface IArmyRosterProvider
{
    ArmyRosterBuildResult Build(StoredArmyImport import);
}

/// <summary>Bundles the built <see cref="ArmyRoster"/> with a <see cref="RuleGlossary"/> - a
/// BSData-faction-closure-sourced one for a <see cref="TextArmyImport"/>, a roster-scoped one (see
/// <see cref="BattleScribeRuleGlossaryBuilder"/>) for a <see cref="BattleScribeArmyImport"/> -
/// either way giving callers that need to look up ability/weapon-keyword rule text
/// one, without needing to know which pipeline produced it.</summary>
public sealed record ArmyRosterBuildResult(ArmyRoster Roster, RuleGlossary Glossary);

public sealed class ArmyRosterProvider(
    BsdataCatalogueCache cache,
    IBsdataCatalogueSource source,
    WarmindCatalogue warmind,
    AbilityClassificationCatalogue classifications)
    : IArmyRosterProvider
{
    public ArmyRosterBuildResult Build(StoredArmyImport import)
    {
        var result = import switch
        {
            TextArmyImport text => BuildFromText(text.ParsedArmyList),
            BattleScribeArmyImport battleScribe => BuildFromBattleScribe(battleScribe),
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

    private ArmyRosterBuildResult BuildFromText(ParsedArmyList parsedArmyList)
    {
        var startingFile =
            BsdataFactionResolver.ResolveStartingFileName(parsedArmyList.Faction, source.ListFileNames());
        var catalogue = cache.GetOrBuild(startingFile);
        var roster = ArmyRosterEnricher.Enrich(parsedArmyList, catalogue);
        return new ArmyRosterBuildResult(roster, catalogue.Glossary);
    }

    private ArmyRosterBuildResult BuildFromBattleScribe(BattleScribeArmyImport import)
    {
        var roster = BattleScribeRosterMapper.Map(import.Roster);
        var glossary = BattleScribeRuleGlossaryBuilder.Build(import.Roster);
        if (cache.GetGameSystemGlossary(import.Roster.GameSystemId) is { } coreRules)
            glossary = glossary.WithFallback(coreRules);

        return new ArmyRosterBuildResult(roster, glossary);
    }
}