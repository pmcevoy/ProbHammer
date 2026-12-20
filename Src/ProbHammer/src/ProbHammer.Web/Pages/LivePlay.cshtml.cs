using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Rules;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Web.Services;

[assembly: InternalsVisibleTo("ProbHammer.Tests")]

namespace ProbHammer.Web.Pages;

public class LivePlayModel(
    ISessionArmyListStore sessionStore,
    IArmyRosterProvider rosterProvider,
    IPhaseTurnStore phaseTurnStore,
    AbilityClassificationCatalogue abilityClassifications)
    : PageModel
{
    public List<UnitBlockViewModel> Units { get; private set; } = [];

    // The roster's own metadata/rules header. Set alongside Units/Glossary in OnGet so all three
    // come from the same ArmyRosterBuildResult.
    public ArmyHeaderViewModel Header { get; private set; } = null!;

    // Consumed by _UnitBlock.cshtml (via UnitBlockRenderModel) to decide whether a weapon-keyword
    // chip or ability name is a resolvable rules-glossary reference. Set alongside Units in OnGet
    // so both come from the same ArmyRosterBuildResult.
    public RuleGlossary Glossary { get; private set; } = null!;

    // The player-asserted current phase/turn selection - loaded via IPhaseTurnStore alongside the
    // rest of OnGet's build, defaulting when the session has never recorded one. Consumed by
    // _ArmyHeader.cshtml (to render _PhaseTurnTracker) and by LivePlay.cshtml (to compute each
    // unit block's initial ExpandedSections).
    public PhaseTurnSelection PhaseTurn { get; private set; } = PhaseTurnSelection.Default;

    // Rendered on the page so live-play.js can drop browser state recorded for a different import.
    public string ImportId { get; private set; } = "";

    // A session with no successfully imported army list has nothing to render, so it's sent to
    // the import page instead of rendering an empty/erroring page.
    public IActionResult OnGet()
    {
        var import = sessionStore.Load(HttpContext.Session);
        if (import is null)
            return LocalRedirect("/Import");

        var result = rosterProvider.Build(import);
        Units = BuildUnitBlocks(result.Roster, abilityClassifications);
        Header = BuildArmyHeader(result.Roster);
        Glossary = result.Glossary;
        PhaseTurn = Normalize(phaseTurnStore.Load(HttpContext.Session));
        ImportId = sessionStore.GetOrAssignImportId(HttpContext.Session);
        return Page();
    }

    // A stored turn with no phase (a row-label selection from before the unit bar) reads as that
    // turn's Command phase.
    internal static PhaseTurnSelection Normalize(PhaseTurnSelection? selection) =>
        selection is null ? PhaseTurnSelection.Default
        : selection.Phase is null ? selection with { Phase = GamePhase.Command }
        : selection;

    // The sections a selection renders open: Models always, plus Ranged in My Turn / Shooting and
    // Melee in either turn's Fight phase.
    internal static IReadOnlySet<UnitBlockSection> ExpandedSections(PhaseTurnSelection selection)
    {
        var normalized = Normalize(selection);
        return normalized.Phase switch
        {
            GamePhase.Shooting when normalized.Turn == GameTurn.Mine =>
                new HashSet<UnitBlockSection> { UnitBlockSection.Models, UnitBlockSection.Ranged },
            GamePhase.Fight => new HashSet<UnitBlockSection> { UnitBlockSection.Models, UnitBlockSection.Melee },
            _ => new HashSet<UnitBlockSection> { UnitBlockSection.Models }
        };
    }

    // The sections a selection dictates the state of (a superset of ExpandedSections); Abilities is
    // never among them.
    internal static IReadOnlySet<UnitBlockSection> ForcedSections(PhaseTurnSelection selection)
    {
        var normalized = Normalize(selection);
        if (normalized.Turn == GameTurn.Theirs)
            return new HashSet<UnitBlockSection>
                { UnitBlockSection.Models, UnitBlockSection.Ranged, UnitBlockSection.Melee, UnitBlockSection.Keywords };

        if (normalized.Phase is GamePhase.Shooting or GamePhase.Fight)
            return new HashSet<UnitBlockSection>
                { UnitBlockSection.Models, UnitBlockSection.Ranged, UnitBlockSection.Melee };

        return new HashSet<UnitBlockSection> { UnitBlockSection.Models };
    }

    // The data-section token each section renders as in _UnitBlock.cshtml and live-play.js.
    internal static string SectionName(UnitBlockSection section) => section switch
    {
        UnitBlockSection.Models => "models",
        UnitBlockSection.Abilities => "abilities",
        UnitBlockSection.Ranged => "ranged",
        UnitBlockSection.Melee => "melee",
        UnitBlockSection.Keywords => "keywords",
        _ => throw new ArgumentOutOfRangeException(nameof(section))
    };

    // Factored out of OnGet() so its sort/aggregate/build-view-model pipeline is testable directly
    // against a hand-built ArmyRoster, without needing a real HttpContext.Session. Threads each
    // sorted unit alongside its own aggregate view (rather than discarding the unit once the view
    // is built) so BuildUnitBlock can read HalfStrengthResolution/IsBattleShocked off it.
    internal static List<UnitBlockViewModel> BuildUnitBlocks(ArmyRoster roster,
        AbilityClassificationCatalogue classifications) =>
        SortRoster(roster.Units, classifications)
            .Select(unit => BuildUnitBlock(AttachedUnitAggregator.Build(unit, classifications), unit, classifications))
            .ToList();

    // Builds the header's own view model directly from the roster's army-level metadata plus the
    // two new roster-wide aggregations (Army rules, Detachments) - a small, self-contained pipeline
    // distinct from BuildUnitBlocks' own per-unit one; a new, separate step from
    // AttachedUnitAggregator's existing per-unit dedup, not a generalization of it.
    internal static ArmyHeaderViewModel BuildArmyHeader(ArmyRoster roster) =>
        new(
            Name: roster.Name,
            Faction: roster.Faction,
            BattleSize: roster.BattleSize,
            PointsSpent: roster.PointsSpent,
            PointsLimit: roster.PointsLimit,
            ForceDisposition: roster.ForceDisposition,
            ArmyRules: BuildArmyRules(roster),
            Detachments: roster.Detachments);

    // Every distinctly-named ArmyRule-origin ability present on ANY unit in the roster, deduped by
    // Name - computed independently of casualty/RemainingCount state (walks every component's own
    // Datasheet.Abilities directly, not through AttachedUnitAggregator's present-only view): an
    // ArmyRule ability is a fact about the army's chapter identity, not about which models are
    // currently alive, so - unlike the existing per-unit box, which disappears once its
    // contributing component is fully dead - this header entry never disappears over the course of
    // a game.
    internal static IReadOnlyList<Ability> BuildArmyRules(ArmyRoster roster) =>
        roster.Units
            .SelectMany(unit => unit.Components)
            .SelectMany(component => component.Datasheet.Abilities)
            .Where(ability => ability.Origin == AbilityOrigin.ArmyRule)
            .GroupBy(ability => ability.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToList();

    // Sorts the raw roster using the same criteria OnGet() has always applied to the built views
    // (IsAttachedUnit, initial total model count, Name) - factored out so a casualty-adjusted
    // rebuild (RebuildRoster) assigns each unit the same UnitIndex a pristine GET would, without
    // duplicating the sort key logic. Safe to sort by a pristine build's keys even when adjustments
    // are pending: none of the three keys depend on RemainingCount.
    internal static List<ICombatUnit>
        SortRoster(IEnumerable<ICombatUnit> roster, AbilityClassificationCatalogue classifications) =>
        roster
            .Select(unit => (Unit: unit, View: AttachedUnitAggregator.Build(unit, classifications)))
            .OrderByDescending(x => x.View.IsAttachedUnit)
            .ThenByDescending(x => x.View.Statlines.Sum(s => s.InitialCount))
            .ThenBy(x => x.View.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Unit)
            .ToList();

    // Reuses SelectKey's (ComponentName, StatlineName, LoadoutIndex) convention, extended with a
    // UnitIndex qualifier - SelectKey alone is ambiguous across the whole page (it's scoped to one
    // unit block's own client-side selection Set), but a casualty coordinate is page-wide. Used both
    // as the data-* attribute value the casualty controls carry and as the localStorage map's key.
    internal static string CasualtyKey(int unitIndex, string componentName, string statlineName, int loadoutIndex) =>
        $"{unitIndex}::{SelectKey(componentName, statlineName, loadoutIndex)}";

    // No server-side counterpart to parse CasualtyKey back into its parts: the client (live-play.js)
    // POSTs already-structured JSON (a CasualtyAdjustment list), built directly from the same four
    // values it used to construct the key - CasualtyKey exists only for the DOM data-* attribute and
    // the localStorage map's key, both client-side-only concerns.

    // Rebuilds the roster from scratch (a fresh ArmyRoster rebuilt from the session's stored
    // import - the session stores the intermediate, not the graph) and replays
    // every adjustment in the batch onto it before aggregating. The server holds no state between
    // requests, so the caller (the casualty sync endpoint) must always pass the *entire* current
    // adjustment set, not just the newest one. An adjustment
    // whose coordinate doesn't resolve to a real model-line (out-of-range UnitIndex, unknown
    // ComponentName/StatlineName/LoadoutIndex) is silently ignored rather than throwing - defensive
    // against stale localStorage from a roster shape that no longer matches (e.g. after a re-import).
    internal static List<AttachedUnitAggregateView> RebuildRoster(
        IReadOnlyList<ICombatUnit> units, IReadOnlyList<CasualtyAdjustment> adjustments,
        AbilityClassificationCatalogue classifications) =>
        RebuildRosterWithStatus(units, adjustments, [], classifications).Select(x => x.View).ToList();

    // The half-strength/Battle-shocked-toggle counterpart to RebuildRoster - applies both a
    // casualty batch and a unit-status-toggle batch onto a freshly sorted roster before
    // aggregating, and (unlike RebuildRoster) returns each sorted unit alongside its built view so
    // the caller can read HalfStrengthResolution/IsBattleShocked off it via BuildUnitBlock. Kept as
    // a separate method rather than changing RebuildRoster's own signature/return type, since
    // several existing tests exercise RebuildRoster in isolation against casualty-only behavior.
    internal static List<(ICombatUnit Unit, AttachedUnitAggregateView View)> RebuildRosterWithStatus(
        IReadOnlyList<ICombatUnit> units,
        IReadOnlyList<CasualtyAdjustment> casualtyAdjustments,
        IReadOnlyList<UnitStatusAdjustment> statusAdjustments,
        AbilityClassificationCatalogue classifications,
        IReadOnlyList<ActivationAdjustment>? activationAdjustments = null)
    {
        var sortedUnits = SortRoster(units, classifications);

        for (var unitIndex = 0; unitIndex < sortedUnits.Count; unitIndex++)
        {
            var unit = sortedUnits[unitIndex];
            foreach (var adjustment in casualtyAdjustments.Where(a => a.Coordinate.UnitIndex == unitIndex))
                ApplyAdjustment(unit, adjustment.Coordinate, adjustment.RemainingCount);

            var status = statusAdjustments.FirstOrDefault(a => a.UnitIndex == unitIndex);
            if (status is not null)
            {
                unit.IsHalfStrengthOverride = status.IsHalfStrength;
                unit.IsBattleShocked = status.IsBattleShocked;
            }

            var activations = (activationAdjustments ?? []).Where(a => a.UnitIndex == unitIndex).ToList();
            if (activations.Count > 0)
                unit.ConditionActivations = new ConditionActivations(activations
                    .DistinctBy(a => a.AbilityName, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(a => a.AbilityName, a => new AbilityActivation(
                        new HashSet<string>(a.Conditions ?? []),
                        (a.Choices ?? []).ToDictionary(c => c.Key,
                            c => (IReadOnlySet<int>)new HashSet<int>(c.Value)))));
        }

        return sortedUnits.Select(unit => (unit, AttachedUnitAggregator.Build(unit, classifications))).ToList();
    }

    private static void ApplyAdjustment(ICombatUnit unit, CasualtyCoordinate coordinate, int remainingCount)
    {
        var component = unit.Components.FirstOrDefault(c =>
            string.Equals(c.Datasheet.Name, coordinate.ComponentName, StringComparison.OrdinalIgnoreCase));
        if (component is null)
            return;

        var lines = component.ModelLines
            .Where(ml => string.Equals(ml.StatlineName, coordinate.StatlineName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Mirrors AttachedUnitAggregator.LoadoutIndexOf's convention in reverse: -1 addresses a
        // statline with exactly one model-line; a non-negative index addresses that position within
        // the (unfiltered, StatlineName-matched) model-line list.
        var line = coordinate.LoadoutIndex < 0
            ? (lines.Count == 1 ? lines[0] : null)
            : (coordinate.LoadoutIndex >= 0 && coordinate.LoadoutIndex < lines.Count
                ? lines[coordinate.LoadoutIndex]
                : null);

        line?.SetRemainingCount(remainingCount);
    }

    // Computes IsSingleModelUnit/IsAtOrBelowHalfStrength/IsBattleShocked off the live unit (per
    // HalfStrengthResolution and ICombatUnit.IsBattleShocked) before delegating to the view-only
    // overload below - the production path (BuildUnitBlocks, the casualty-sync endpoint) always has
    // the unit on hand.
    internal static UnitBlockViewModel BuildUnitBlock(AttachedUnitAggregateView view, ICombatUnit unit,
        AbilityClassificationCatalogue? classifications = null)
    {
        var isSingleModelUnit = HalfStrengthResolution.StartingStrength(unit) == 1;
        var isAtOrBelowHalfStrength = isSingleModelUnit
            ? unit.IsHalfStrengthOverride
            : HalfStrengthResolution.IsAtOrBelowHalfStrength(unit);
        return BuildUnitBlock(view, isSingleModelUnit, isAtOrBelowHalfStrength, unit.IsBattleShocked, classifications);
    }

    // View-only overload, defaulting the three status fields to false/not-applicable - kept for the
    // several existing rendering-focused tests that construct an AttachedUnitAggregateView fixture
    // directly with no backing ICombatUnit to read status off. classifications only supplies residue
    // notes for value provenance.
    internal static UnitBlockViewModel BuildUnitBlock(
        AttachedUnitAggregateView view,
        bool isSingleModelUnit = false,
        bool isAtOrBelowHalfStrength = false,
        bool isBattleShocked = false,
        AbilityClassificationCatalogue? classifications = null)
    {
        // Loadouts is empty when exactly one ModelLine shares a statline name (the "no redundant
        // breakdown row" rule - see AggregateStatlineEntry), so Max(.,1) recovers the true
        // per-name ModelLine count in that case; summed across every entry, this gives the unit's
        // total ModelLine count even though BuildStatlines has already collapsed same-named lines
        // into one entry each. An AttachedUnit can never total 1 here (Bodyguard + >=1 Attached,
        // each with >=1 ModelLine, is >=2 by construction) - only a single-ModelLine plain Unit
        // (e.g. Impulsor) can.
        var totalModelLines = view.Statlines.Sum(s => Math.Max(s.Loadouts.Count, 1));
        var hasMultipleModelLines = totalModelLines > 1;

        var activated = ActivatedAbilityNames(view.ActivatableConditions);
        var provenance = new ValueProvenanceBuilder(classifications, activated);

        var orderedWeapons = view.Weapons
            .OrderByDescending(w => w.TotalAttacks.ExpectedValue())
            .Select(w => new WeaponRowViewModel(w, BuildContributionBreakdown(w), hasMultipleModelLines,
                Provenance: provenance.ForWeapon(w),
                GroupWideAttacksLines: BuildGroupWideAttacksLines(w),
                Chips: BuildKeywordChips(w, activated)))
            .ToList();
        var rangedWeaponRows = orderedWeapons.Where(w => w.Entry.Profile.Type == WeaponType.Ranged).ToList();
        var meleeWeaponRows = orderedWeapons.Where(w => w.Entry.Profile.Type == WeaponType.Melee).ToList();

        var abilities = WithoutValuelessFeelNoPain(view.Abilities, view.Statlines);
        var statlineBlocks = GroupStatlines(view.Statlines, isBattleShocked, provenance);

        return new(
            Name: view.Name,
            Statlines: statlineBlocks,
            RangedWeapons: rangedWeaponRows,
            MeleeWeapons: meleeWeaponRows,
            Abilities: BuildAbilityRows(statlineBlocks, abilities),
            FeelNoPainCallouts: BuildFeelNoPainCallouts(statlineBlocks),
            Keywords: view.Keywords.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList(),
            IsSingleModelUnit: isSingleModelUnit,
            IsAtOrBelowHalfStrength: isAtOrBelowHalfStrength,
            IsBattleShocked: isBattleShocked,
            ActivatableConditions: view.ActivatableConditions);
    }

    // Component-less abilities first, tagged "All"; then each component's in Models order, Model-
    // scoped before Unit-scoped, tagged with the component, or the entry for a row-bound one. A row
    // is dead once every model-line it belongs to has none left.
    internal static IReadOnlyList<AbilityRowViewModel> BuildAbilityRows(
        IReadOnlyList<StatlineBlockViewModel> blocks, IReadOnlyList<AggregateAbilityEntry> abilities)
    {
        var entries = blocks.SelectMany(b => b.Entries).ToList();

        bool AllDead(IEnumerable<AggregateStatlineEntry> source)
        {
            var list = source.ToList();
            return list.Count > 0 && list.All(e => e.RemainingCount == 0);
        }

        bool ComponentDead(string component) => AllDead(entries.Where(e => e.ComponentName == component));

        static int ScopeOrder(AggregateAbilityEntry a) => a.Ability.Scope == AbilityScope.Model ? 0 : 1;

        var rows = abilities
            .Where(a => a.ComponentName == null)
            .GroupBy(a => a.Ability.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(ScopeOrder)
            .Select(a => new AbilityRowViewModel("All", a.Ability,
                a.ContributingComponentNames.Count > 0 && a.ContributingComponentNames.All(ComponentDead)))
            .ToList();

        var componentOrder = entries.Select(e => e.ComponentName)
            .Concat(abilities.Select(a => a.ComponentName).OfType<string>())
            .Distinct()
            .ToList();
        foreach (var component in componentOrder)
        {
            rows.AddRange(abilities
                .Where(a => a.ComponentName == component)
                .OrderBy(ScopeOrder)
                .Select(a => new AbilityRowViewModel(a.StatlineName ?? component, a.Ability,
                    a.StatlineName is { } statline
                        ? AllDead(entries.Where(e => e.ComponentName == component && e.StatlineName == statline))
                        : ComponentDead(component))));
        }

        return rows;
    }

    // Runs sharing a Feel No Pain value and provenance share one callout, prefixed with the
    // components it reaches whole, or the entries it reaches within a component, unless it reaches
    // every run.
    internal static IReadOnlyList<FeelNoPainCalloutViewModel> BuildFeelNoPainCallouts(
        IReadOnlyList<StatlineBlockViewModel> blocks)
    {
        var reached = blocks
            .Where(b => b.ProvenanceFor("FNP") is not null || FeelNoPainEffectResolver.Threshold(b.Statline.Fnp) is not null)
            .ToList();

        return reached
            .GroupBy(b => (FeelNoPainText(b), ProvenanceKey(b.ProvenanceFor("FNP"))))
            .Select(group =>
            {
                var groupBlocks = group.ToList();
                var provenance = groupBlocks[0].ProvenanceFor("FNP");
                var subjects = string.Join(", ", groupBlocks.SelectMany(b => b.Entries).Select(e => e.StatlineName).Distinct());
                return new FeelNoPainCalloutViewModel(
                    Prefix: groupBlocks.Count == blocks.Count ? null : CalloutPrefix(blocks, groupBlocks),
                    ValueText: group.Key.Item1,
                    Provenance: provenance is null ? null : provenance with { Title = $"FNP · {subjects}" },
                    IsDead: groupBlocks.All(b => b.IsFullyDead));
            })
            .ToList();
    }

    private static string FeelNoPainText(StatlineBlockViewModel block) =>
        block.Statline.Fnp.Value is NumericCharacteristicValue ? $"{block.Statline.Fnp.Value}+" : "–";

    private static string ProvenanceKey(ValueProvenance? provenance) =>
        provenance is null
            ? ""
            : string.Join("|", provenance.Lines.Select(l => $"{l.Label}~{l.ChangeText}~{l.Kind}~{string.Join(",", l.Notes)}"))
              + $"|{provenance.OriginalText}|{provenance.ResultLabel}|{provenance.ResultText}";

    private static string CalloutPrefix(IReadOnlyList<StatlineBlockViewModel> blocks,
        IReadOnlyList<StatlineBlockViewModel> reached)
    {
        var parts = new List<string>();
        foreach (var component in blocks.Select(b => b.Entries[0].ComponentName).Distinct())
        {
            var componentBlocks = blocks.Where(b => b.Entries[0].ComponentName == component).ToList();
            var reachedBlocks = componentBlocks.Where(reached.Contains).ToList();
            if (reachedBlocks.Count == 0)
                continue;
            if (reachedBlocks.Count == componentBlocks.Count)
                parts.Add(component);
            else
                parts.AddRange(reachedBlocks.SelectMany(b => b.Entries).Select(e => e.StatlineName).Distinct());
        }

        return string.Join(", ", parts);
    }

    // A bare "Feel No Pain" entry only points at the abilities that give the value, which the FNP tile
    // already shows, so it is dropped from a component with an FNP tile.
    private static IReadOnlyList<AggregateAbilityEntry> WithoutValuelessFeelNoPain(
        IReadOnlyList<AggregateAbilityEntry> abilities, IReadOnlyList<AggregateStatlineEntry> statlines)
    {
        var withTile = statlines
            .Where(s => s.Statline.Fnp.ContributingAbilities.Count > 0 ||
                        s.NotAppliedEffects.Any(n => n.Effect is FeelNoPainEffect))
            .Select(s => s.ComponentName)
            .ToHashSet();

        return abilities
            .Where(a => a.ComponentName is null || !withTile.Contains(a.ComponentName) ||
                        !string.Equals(a.Ability.Name.Trim(), "Feel No Pain", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    // Selection-key convention shared between the Statline section's toggle targets and weapon
    // contribution rows' filtering data, so both sides address the exact same loadout unambiguously.
    // A LoadoutIndex of -1 means "the whole statline" (single-ModelLine statlines have no
    // independently-addressable loadouts - see WeaponContribution.LoadoutIndex).
    internal static string SelectKey(string componentName, string statlineName, int loadoutIndex) =>
        loadoutIndex < 0 ? $"{componentName}::{statlineName}" : $"{componentName}::{statlineName}::{loadoutIndex}";

    // Groups contributions by (ComponentName, StatlineName), and by weapon name too when the entry
    // merges several weapons. Every contribution gets a raw line for selection filtering; a group of
    // several that agree on Attacks also gets a merged line, which the page shows instead, its count
    // following the selection. Lines are labelled with the Models line name, plus the weapon name
    // when the entry merges several.
    internal static IReadOnlyList<WeaponContributionRow> BuildContributionBreakdown(
        AggregateWeaponEntry entry)
    {
        var groupWidePairs = ResolveGroupWideAttacksPairs(entry.Contributions);

        var byWeapon = entry.Contributions.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1;
        string LabelOf(WeaponContribution c) => byWeapon ? $"{c.StatlineName}, {c.Name}" : c.StatlineName;

        var groups = new List<List<WeaponContribution>>();
        var groupIndex = new Dictionary<(string ComponentName, string StatlineName, string? Weapon), List<WeaponContribution>>();
        foreach (var contribution in entry.Contributions)
        {
            var key = (contribution.ComponentName, contribution.StatlineName, byWeapon ? contribution.Name.ToUpperInvariant() : null);
            if (!groupIndex.TryGetValue(key, out var group))
            {
                group = [];
                groupIndex[key] = group;
                groups.Add(group);
            }

            group.Add(contribution);
        }

        var rows = new List<WeaponContributionRow>();
        foreach (var group in groups)
        {
            var groupKey = $"{group[0].ComponentName}::{group[0].StatlineName}" + (byWeapon ? $"::{group[0].Name}" : "");
            var uniform = group.All(c => c.PerModelAttacks == group[0].PerModelAttacks &&
                                         AttacksContributionsMatch(c.AttacksContributions,
                                             group[0].AttacksContributions));

            if (uniform && group.Count > 1)
            {
                var count = group.Sum(c => c.Count);
                rows.Add(new WeaponContributionRow(
                    Label: LabelOf(group[0]),
                    Count: count,
                    PerModelAttacks: group[0].PerModelAttacks,
                    Subtotal: group[0].PerModelAttacks.Scale(count),
                    GroupKey: groupKey,
                    SelectKey: null,
                    AttacksLines: RowAttacksLines(group[0].AttacksContributions, count, groupWidePairs)));
            }

            foreach (var c in group)
            {
                rows.Add(new WeaponContributionRow(
                    Label: LabelOf(c),
                    Count: c.Count,
                    PerModelAttacks: c.PerModelAttacks,
                    Subtotal: c.PerModelAttacks.Scale(c.Count),
                    GroupKey: groupKey,
                    SelectKey: SelectKey(c.ComponentName, c.StatlineName, c.LoadoutIndex),
                    AttacksLines: RowAttacksLines(c.AttacksContributions, c.Count, groupWidePairs)));
            }
        }

        return rows;
    }

    // One chip per keyword token (Granted when an applied grant produced it, Native otherwise), then
    // one per distinct not-added grant keyword.
    private static IReadOnlySet<string> ActivatedAbilityNames(IReadOnlyList<ActivatableCondition> conditions) =>
        conditions
            .Where(c => c is ConditionToggle { IsActive: true } or ChoiceToggle { Selected.Count: > 0 })
            .Select(c => c.Ability.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    internal static IReadOnlyList<KeywordChip> BuildKeywordChips(AggregateWeaponEntry entry,
        IReadOnlySet<string>? activatedAbilityNames = null)
    {
        var chips = entry.Profile.KeywordsText.Select(token =>
        {
            var sources = entry.KeywordGrants
                .Where(g => g.Keyword == token)
                .Select(g => new ChipSource(g.SourceAbility, string.Join("; ", new[]
                {
                    activatedAbilityNames?.Contains(g.SourceAbility.Name) == true
                        ? ValueProvenanceBuilder.ActivatedNote
                        : null,
                    g.ReplacedKeyword is { } replaced ? $"replaces {WeaponKeyword.Parse(replaced).Display}" : null
                }.OfType<string>())))
                .ToList();
            return new KeywordChip(token, sources.Count > 0 ? ChipKind.Granted : ChipKind.Native, sources);
        }).ToList();

        chips.AddRange(entry.NotAppliedKeywordGrants
            .GroupBy(g => g.Keyword)
            .Select(g => new KeywordChip(g.Key, ChipKind.NotAdded,
                g.Select(n => new ChipSource(n.SourceAbility, ValueProvenanceBuilder.ConditionSummary(n.Condition)))
                    .ToList())));
        return chips;
    }

    // The entry-level counterpart to BuildContributionBreakdown's own per-row AttacksLines (design.md
    // D3): an ability-Amount pair that reaches every one of the entry's current Contributions renders
    // once, after the breakdown, rather than repeated under each contributor row it also reaches.
    internal static IReadOnlyList<AttacksContributionLine> BuildGroupWideAttacksLines(AggregateWeaponEntry entry)
    {
        var groupWidePairs = ResolveGroupWideAttacksPairs(entry.Contributions);
        var totalCount = entry.Contributions.Sum(c => c.Count);
        return groupWidePairs
            .Select(p => new AttacksContributionLine(p.SourceAbility, p.Amount, totalCount))
            .ToList();
    }

    // A distinct (source ability, amount) pair is group-wide when it reaches every one of the
    // entry's current Contributions - reused by both BuildContributionBreakdown (to exclude a
    // group-wide pair from a row's own nested AttacksLines) and BuildGroupWideAttacksLines (to
    // render it once, after the breakdown). Ability identity is (Name, Text).
    private static IReadOnlyList<(Ability SourceAbility, int Amount)> ResolveGroupWideAttacksPairs(
        IReadOnlyList<WeaponContribution> contributions)
    {
        if (contributions.Count == 0)
            return [];

        var candidates = contributions
            .SelectMany(c => c.AttacksContributions)
            .DistinctBy(a => (a.SourceAbility.Name, a.SourceAbility.Text, a.Amount))
            .ToList();

        return candidates
            .Where(candidate => contributions.All(c => c.AttacksContributions.Any(a =>
                a.SourceAbility.Name == candidate.SourceAbility.Name &&
                a.SourceAbility.Text == candidate.SourceAbility.Text &&
                a.Amount == candidate.Amount)))
            .Select(candidate => (candidate.SourceAbility, candidate.Amount))
            .ToList();
    }

    // A row's own nested ability-contribution lines: every AttacksContribution it carries, minus
    // whichever pairs are promoted to a single group-wide line instead (design.md D3) - Count is the
    // row's own Count (the number of models this specific row's value already scales), never the
    // group-wide total.
    private static IReadOnlyList<AttacksContributionLine> RowAttacksLines(
        IReadOnlyList<AttacksContribution> contributions, int count,
        IReadOnlyList<(Ability SourceAbility, int Amount)> groupWidePairs) =>
        contributions
            .Where(c => !groupWidePairs.Any(p =>
                p.SourceAbility.Name == c.SourceAbility.Name &&
                p.SourceAbility.Text == c.SourceAbility.Text &&
                p.Amount == c.Amount))
            .Select(c => new AttacksContributionLine(c.SourceAbility, c.Amount, count))
            .ToList();

    // Order-independent equality by source-ability identity + amount (design.md D3's widened
    // uniformity check) - two contributions can list their own matched Attacks effects in different
    // orders (ability iteration order is not a meaningful signal) and still agree.
    private static bool AttacksContributionsMatch(
        IReadOnlyList<AttacksContribution> a, IReadOnlyList<AttacksContribution> b)
    {
        static IEnumerable<(string Name, string Text, int Amount)> Key(IReadOnlyList<AttacksContribution> list) =>
            list.Select(x => (x.SourceAbility.Name, x.SourceAbility.Text, x.Amount)).OrderBy(t => t);

        return Key(a).SequenceEqual(Key(b));
    }

    // Single forward scan: a new run starts whenever ComponentName or Statline differs from the
    // preceding entry - never a global by-value regroup.
    private static IReadOnlyList<StatlineBlockViewModel> GroupStatlines(
        IReadOnlyList<AggregateStatlineEntry> statlines, bool isBattleShocked, ValueProvenanceBuilder provenance)
    {
        var groups = new List<List<AggregateStatlineEntry>>();

        foreach (var entry in statlines)
        {
            var currentGroup = groups.Count > 0 ? groups[^1] : null;
            if (currentGroup != null
                && currentGroup[0].ComponentName == entry.ComponentName
                && currentGroup[0].Statline == entry.Statline)
            {
                currentGroup.Add(entry);
            }
            else
            {
                groups.Add([entry]);
            }
        }

        return groups.Select(g => new StatlineBlockViewModel(
                Entries: g,
                LoadoutLabels: g.Select(entry => CompressLoadoutLabels(entry.Loadouts)).ToList(),
                Provenance: provenance.ForStatlineRun(g, isBattleShocked)))
            .ToList();
    }

    // The six ScalarCharacteristicView-backed Statline tiles, in their own left-to-right visual
    // order. "LD"/"OC" match GetScalarField's own expected field-name strings exactly.
    internal static readonly string[] ScalarStatlineFieldOrder = ["M", "T", "Sv", "W", "LD", "OC"];

    // Field-name -> ScalarCharacteristicView lookup shared by GroupStatlines and
    // _UnitBlock.cshtml's RenderScalarTile; no write side is needed since nothing mutates a
    // Statline's fields today.
    internal static ScalarCharacteristicView GetScalarField(Statline statline, string field) => field switch
    {
        "M" => statline.M,
        "T" => statline.T,
        "Sv" => statline.Sv,
        "W" => statline.W,
        "LD" => statline.Ld,
        "OC" => statline.Oc,
        _ => throw new ArgumentException($"Unknown statline field '{field}'", nameof(field))
    };

    // The ScalarCharacteristicView-backed weapon value columns, in their own left-to-right visual
    // order - the weapon-table counterpart to ScalarStatlineFieldOrder. "Skill" is the BS or WS column.
    internal static readonly string[] WeaponScalarFieldOrder = ["Skill", "S", "AP", "D"];

    // Field-name -> ScalarCharacteristicView lookup for a WeaponProfile, mirroring GetScalarField's
    // own convention above.
    internal static ScalarCharacteristicView GetWeaponScalarField(WeaponProfile profile, string field) => field switch
    {
        "Skill" => profile.Skill,
        "S" => profile.S,
        "AP" => profile.Ap,
        "D" => profile.D,
        _ => throw new ArgumentException($"Unknown weapon field '{field}'", nameof(field))
    };

    // Multiset (bag) intersection across every loadout under one statline entry, then per-loadout
    // multiset subtraction - a loadout's distinguishing label is only the weapons and ability names
    // that distinguish it from its siblings, empty when nothing in either pool does. Must be a true
    // multiset operation, not a common-prefix strip: shared weapons/abilities need not appear at the
    // same list position in each loadout, and a loadout carrying an extra copy of an otherwise-shared
    // weapon must keep that one extra copy visible. Weapons and ability names are reduced as two
    // independent multisets (never merged into one pool - a weapon and an ability could
    // coincidentally share a name) and their distinguishing results joined into one label, weapons
    // first. CompressLoadoutLabels applies the DisplayName fallback on top.
    private static IReadOnlyList<string> DistinguishingLabels(IReadOnlyList<ModelLineLoadout> loadouts)
    {
        var sharedWeapons = SharedCounts(loadouts.Select(l => l.Weapons));
        var sharedAbilities = SharedCounts(loadouts.Select(l => l.Abilities));

        return loadouts.Select(loadout => string.Join(", ",
                DistinguishingItems(loadout.Weapons, sharedWeapons)
                    .Concat(DistinguishingItems(loadout.Abilities, sharedAbilities))))
            .ToList();
    }

    // A loadout left with nothing distinguishing it in weapons/abilities (per DistinguishingLabels)
    // renders its own DisplayName instead of an empty label, so a loadout line never looks like a
    // rendering gap - DisplayName already carries the import's own per-loadout name when the source
    // pipeline offers one distinct from the bare StatlineName (e.g. "Plague Champion", "Custodian
    // Warden w/ Vexilla" - see ModelLine.DisplayName's own doc comment), and falls back to the bare
    // StatlineName itself otherwise, so no separate statlineName parameter is needed here. A
    // statline with exactly one loadout has nothing to compress against, so its full WeaponsLabel
    // passes through unchanged (matches the existing Loadouts.Count > 1 render guard in
    // LivePlay.cshtml - this function's result is only ever read when there's more than one loadout
    // to distinguish).
    internal static IReadOnlyList<string> CompressLoadoutLabels(IReadOnlyList<ModelLineLoadout> loadouts)
    {
        if (loadouts.Count <= 1)
            return loadouts.Select(l => l.WeaponsLabel).ToList();

        var distinguishing = DistinguishingLabels(loadouts);
        return loadouts.Zip(distinguishing, (loadout, label) => label.Length > 0 ? label : loadout.DisplayName)
            .ToList();
    }

    private static Dictionary<string, int> SharedCounts(IEnumerable<IReadOnlyList<string>> perLoadoutItems)
    {
        Dictionary<string, int>? shared = null;
        foreach (var items in perLoadoutItems)
        {
            var counts = CountItems(items);
            if (shared is null)
            {
                shared = counts;
                continue;
            }

            foreach (var item in shared.Keys.ToList())
                shared[item] = Math.Min(shared[item], counts.GetValueOrDefault(item));
        }

        return shared ?? [];
    }

    private static Dictionary<string, int> CountItems(IReadOnlyList<string> items)
    {
        var counts = new Dictionary<string, int>();
        foreach (var item in items)
            counts[item] = counts.GetValueOrDefault(item) + 1;
        return counts;
    }

    // Walks a loadout's own item list (weapons or ability names) in order, consuming one
    // shared-multiset copy per matching item before falling back to yielding it as distinguishing -
    // so only items beyond what's actually shared across every sibling loadout are kept.
    private static IEnumerable<string> DistinguishingItems(IReadOnlyList<string> items,
        Dictionary<string, int> shared)
    {
        var remaining = new Dictionary<string, int>(shared);
        foreach (var item in items)
        {
            if (remaining.TryGetValue(item, out var count) && count > 0)
                remaining[item] = count - 1;
            else
                yield return item;
        }
    }
}

/// <summary>Identifies one model-line - or one specific loadout within a multi-loadout statline
/// entry - across separate requests. <see cref="UnitIndex"/> is the unit's position in the sorted
/// roster (see <see cref="LivePlayModel.SortRoster"/>); <see cref="ComponentName"/>/
/// <see cref="StatlineName"/>/<see cref="LoadoutIndex"/> reuse <see cref="LivePlayModel.SelectKey"/>'s
/// convention unchanged (<c>-1</c> = the whole statline entry, valid only when it has exactly one
/// model-line).</summary>
public sealed record CasualtyCoordinate(int UnitIndex, string ComponentName, string StatlineName, int LoadoutIndex);

/// <summary>One entry in a casualty sync request: the absolute (not delta) remaining count a
/// specific model-line/loadout should be set to. The server always applies every adjustment in the
/// request's full batch onto a freshly-rebuilt pristine roster - see
/// <see cref="LivePlayModel.RebuildRoster"/>.</summary>
public sealed record CasualtyAdjustment(CasualtyCoordinate Coordinate, int RemainingCount);

/// <summary>One entry in a status-sync request: the absolute (not delta) half-strength-override
/// and Battle-shocked values a specific unit's <see cref="ICombatUnit"/> should be set to. Unlike
/// <see cref="CasualtyAdjustment"/>, addressed by <see cref="UnitIndex"/> alone - both statuses are
/// unit-level (see <see cref="HalfStrengthResolution"/>'s "combined across every component"
/// determination and <see cref="ICombatUnit.IsBattleShocked"/>), never per-component/statline/
/// loadout.</summary>
public sealed record UnitStatusAdjustment(int UnitIndex, bool IsHalfStrength, bool IsBattleShocked);

/// <summary>One entry in a phase/turn-sync request: the new current selection. A null
/// <see cref="Phase"/> is read as Command (see <see cref="LivePlayModel.Normalize"/>).</summary>
public sealed record PhaseTurnAdjustment(GameTurn Turn, GamePhase? Phase);

/// <summary>One unit's player-set activation of one ability's conditions: the activated condition texts
/// (empty string for a condition with no text) and, per choice group index, the selected option
/// indexes. Addressed like <see cref="UnitStatusAdjustment"/>; an unknown index or ability is
/// ignored.</summary>
public sealed record ActivationAdjustment(
    int UnitIndex,
    string AbilityName,
    List<string>? Conditions,
    Dictionary<int, List<int>>? Choices);

/// <summary>The casualty-sync endpoint's full request body - bundles a casualty batch, a
/// unit-status-toggle batch, and an optional phase/turn adjustment into
/// one POST/one roster rebuild/one set of re-rendered fragments, rather than independent requests
/// that could race each other's fragment swap. The two lists may be empty;
/// <see cref="PhaseTurnAdjustment"/> is null when this sync carries no phase/turn change.</summary>
public sealed record LivePlaySyncRequest(
    List<CasualtyAdjustment> CasualtyAdjustments,
    List<UnitStatusAdjustment> StatusAdjustments,
    PhaseTurnAdjustment? PhaseTurnAdjustment = null,
    List<ActivationAdjustment>? ActivationAdjustments = null);

/// <summary>A unit block's independently collapsible sections (<c>data-section</c> values, see
/// <see cref="LivePlayModel.SectionName"/>).</summary>
public enum UnitBlockSection
{
    Models,
    Abilities,
    Ranged,
    Melee,
    Keywords
}

/// <summary>The casualty-sync endpoint's full JSON response: the existing per-unit-index fragment
/// map, plus the current selection's own Forced-section set, once, page-
/// wide - <see cref="LivePlayModel.SectionName"/>-encoded strings so live-play.js can match them
/// directly against a <c>data-section</c> attribute with no further decoding. Empty whenever the
/// request carried no <see cref="PhaseTurnAdjustment"/>, so a casualty/status-only sync's client
/// behavior (full carry-forward) is unchanged.</summary>
public sealed record LivePlaySyncResponse(Dictionary<int, string> Fragments, List<string> ForcedSections);

/// <summary>A contiguous, same-component, value-identical run of statline entries sharing one
/// rendered stat-tile. <see cref="Entries"/> is never empty - every group is seeded with at least
/// one entry at creation. <see cref="LoadoutLabels"/> is parallel to <see cref="Entries"/> - each
/// element is that entry's own <c>Loadouts</c> compressed to their distinguishing weapons via
/// <see cref="LivePlayModel.CompressLoadoutLabels"/>, in the same order. <see cref="Provenance"/> holds each highlighted tile's popover content, keyed by
/// <see cref="LivePlayModel.ScalarStatlineFieldOrder"/>'s field names plus "InSv" and "FNP".</summary>
public sealed record StatlineBlockViewModel(
    IReadOnlyList<AggregateStatlineEntry> Entries,
    IReadOnlyList<IReadOnlyList<string>> LoadoutLabels,
    IReadOnlyDictionary<string, ValueProvenance>? Provenance = null)
{
    public Statline Statline => Entries[0].Statline;

    /// <summary>True once every entry in this run has a remaining count of 0 - the server-computed
    /// collapse trigger alongside the existing client-only fully-deselected one. Computed from
    /// <see cref="Entries"/>' own summed <c>RemainingCount</c>, never stored independently.</summary>
    public bool IsFullyDead => Entries.All(e => e.RemainingCount == 0);

    /// <summary>The popover content for one highlighted tile, or null when nothing touches it.</summary>
    public ValueProvenance? ProvenanceFor(string field) => Provenance?.GetValueOrDefault(field);
}

/// <summary>One Abilities section row: its source tag ("All", a component or an entry), the ability,
/// and whether every model-line it belongs to is gone.</summary>
public sealed record AbilityRowViewModel(string Tag, Ability Ability, bool IsDead);

/// <summary>One Feel No Pain callout in the Models section. <see cref="Prefix"/> names the part of the
/// unit it reaches, null when it reaches every run; <see cref="Provenance"/> is null when no ability
/// has anything to say about it.</summary>
public sealed record FeelNoPainCalloutViewModel(
    string? Prefix,
    string ValueText,
    ValueProvenance? Provenance,
    bool IsDead);

/// <summary>One rendered Attacks ability-contribution line (resolve-weapon-attacks-effects) -
/// either nested under a specific <see cref="WeaponContributionRow"/> (row-bound/partial reach,
/// <see cref="Count"/> is that row's own Count) or rendered once above a weapon entry's whole
/// breakdown (group-wide reach, <see cref="Count"/> is the entry's total reach - see
/// <see cref="LivePlayModel.BuildGroupWideAttacksLines"/>). <see cref="Amount"/> is the source
/// ability's own resolved signed per-model delta - never folded into any contributor row's own
/// value, so the entry's total is always the literal sum of every rendered number.</summary>
public sealed record AttacksContributionLine(Ability SourceAbility, int Amount, int Count);

/// <summary>One row of a weapon entry's contribution breakdown - either a merged display row
/// (<see cref="SelectKey"/> null, spans every raw contribution in <see cref="GroupKey"/>) or a raw
/// per-contribution row (<see cref="SelectKey"/> set - see <see cref="LivePlayModel.SelectKey"/>).
/// See <see cref="LivePlayModel.BuildContributionBreakdown"/> for the grouping rule. Subtotal is
/// always <c>PerModelAttacks.Scale(Count)</c> - safe to render standalone since every row's own
/// Count/PerModelAttacks are shown right beside it. Raw rows always exist (used by live-play.js for
/// selection-driven filtering/recompute regardless of whether a visible expand trigger exists for
/// this weapon - see <see cref="WeaponRowViewModel.ShowsContributionLines"/>). <see cref="AttacksLines"/>
/// lists every Attacks ability-contribution line nested under this specific row (excluding any
/// promoted to a group-wide line instead - <see cref="LivePlayModel.BuildContributionBreakdown"/>),
/// empty when none reach it.</summary>
public sealed record WeaponContributionRow(
    string Label,
    int Count,
    DiceExpression PerModelAttacks,
    DiceExpression Subtotal,
    string GroupKey,
    string? SelectKey,
    IReadOnlyList<AttacksContributionLine>? AttacksLines = null)
{
    /// <summary>The plain integer value of <see cref="Subtotal"/> when it's a fixed (non-dice)
    /// expression, for live-play.js to sum without needing any <see cref="DiceExpression"/>
    /// semantics client-side; null when Subtotal is dice-based (e.g. a lone D6 contribution) - an
    /// accepted scope limit for client-side recompute of a dice-valued contribution sharing a
    /// weapon with others.</summary>
    public int? SubtotalValue => Subtotal.Count == 0 ? Subtotal.Modifier : null;

    public IReadOnlyList<AttacksContributionLine> AttacksLines { get; init; } = AttacksLines ?? [];
}

/// <summary>A weapon entry plus its contribution breakdown (always at least one row - see
/// <see cref="LivePlayModel.BuildContributionBreakdown"/>). <see cref="Breakdown"/> is always
/// populated regardless of <see cref="ShowsContributionLines"/>, since live-play.js needs its rows'
/// selection keys to filter/recompute this entry even when no user-facing trigger exists for it.
/// <see cref="Provenance"/> holds each highlighted value's popover content, keyed "A", "Skill", "S", "AP", "D".
/// <see cref="GroupWideAttacksLines"/>
/// lists every Attacks ability-contribution line that reaches every current contributor of this
/// entry identically (resolve-weapon-attacks-effects design.md D3) - rendered once, above the
/// breakdown, rather than repeated under each row (see <see cref="WeaponContributionRow.AttacksLines"/>
/// for the row-bound/partial counterpart).</summary>
public sealed record WeaponRowViewModel(
    AggregateWeaponEntry Entry,
    IReadOnlyList<WeaponContributionRow> Breakdown,
    bool HasMultipleModelLines,
    IReadOnlyDictionary<string, ValueProvenance>? Provenance = null,
    IReadOnlyList<AttacksContributionLine>? GroupWideAttacksLines = null,
    IReadOnlyList<KeywordChip>? Chips = null)
{
    /// <summary>The weapon's keyword chips in render order; see
    /// <see cref="LivePlayModel.BuildKeywordChips"/>.</summary>
    public IReadOnlyList<KeywordChip> Chips { get; init; } =
        Chips ?? [.. Entry.Profile.KeywordsText.Select(t => new KeywordChip(t, ChipKind.Native, []))];

    /// <summary>True when the unit has more than one ModelLine in total, or this entry carries a
    /// recorded Attacks Effect amount, whose ability lines only the contribution lines list.</summary>
    public bool ShowsContributionLines =>
        HasMultipleModelLines || Entry.Contributions.Any(c => c.AttacksContributions.Count > 0);

    public IReadOnlyList<AttacksContributionLine> GroupWideAttacksLines { get; init; } = GroupWideAttacksLines ?? [];

    /// <summary>The popover content for one highlighted value, or null when nothing touches it.</summary>
    public ValueProvenance? ProvenanceFor(string field) => Provenance?.GetValueOrDefault(field);
}

public enum ChipKind
{
    Native,
    Granted,
    NotAdded
}

/// <summary>A granting ability and what to say about it: what it replaces, or its condition.</summary>
public sealed record ChipSource(Ability Source, string Note);

/// <summary>One weapon keyword chip; <see cref="Sources"/> is empty for a <see cref="ChipKind.Native"/>
/// chip.</summary>
public sealed record KeywordChip(string Text, ChipKind Kind, IReadOnlyList<ChipSource> Sources);

public sealed record UnitBlockViewModel(
    string Name,
    IReadOnlyList<StatlineBlockViewModel> Statlines,
    IReadOnlyList<WeaponRowViewModel> RangedWeapons,
    IReadOnlyList<WeaponRowViewModel> MeleeWeapons,
    IReadOnlyList<AbilityRowViewModel> Abilities,
    IReadOnlyList<FeelNoPainCalloutViewModel> FeelNoPainCallouts,
    IReadOnlyList<string> Keywords,
    bool IsSingleModelUnit,
    bool IsAtOrBelowHalfStrength,
    bool IsBattleShocked,
    IReadOnlyList<ActivatableCondition>? ActivatableConditions = null)
{
    public IReadOnlyList<ActivatableCondition> ActivatableConditions { get; init; } = ActivatableConditions ?? [];

    /// <summary>True once at least one statline entry in this unit has taken a casualty
    /// (RemainingCount != InitialCount somewhere) - gates the "reset casualties" control's
    /// visibility, mirroring the Clear-filter button's own "only shown while active" precedent.
    /// A entry's RemainingCount is already summed across its own loadouts, so checking entries
    /// alone is sufficient - no need to drill into individual Loadouts.</summary>
    public bool HasCasualties => Statlines.Any(block => block.Entries.Any(e => e.RemainingCount != e.InitialCount));

    public int AliveCount => Statlines.Sum(block => block.Entries.Sum(e => e.RemainingCount));

    public int InitialCount => Statlines.Sum(block => block.Entries.Sum(e => e.InitialCount));
}

/// <summary>Wraps a <see cref="UnitBlockViewModel"/> with its position in
/// <see cref="LivePlayModel.Units"/> for the <c>_UnitBlock</c> partial - needed for the weapon-row
/// <c>data-weapon-id</c> derivation (<c>"w-{UnitIndex}-r-{w}"</c>/<c>"w-{UnitIndex}-m-{w}"</c>) and
/// the casualty coordinate's unit-level qualifier.
/// <see cref="Glossary"/> travels alongside the view model (rather than being read off
/// <see cref="LivePlayModel"/> directly) so the casualty-sync endpoint's own fragment re-render
/// (<see cref="ProbHammer.Web.Services.LivePlayCasualtyService"/>, which renders
/// <c>_UnitBlock.cshtml</c> directly rather than through a full page request) can supply it too.
/// <see cref="ExpandedSections"/> is the current phase/turn selection's Expanded set
/// (<see cref="LivePlayModel.ExpandedSections"/>), baked into each phase-governed section's initial
/// <c>open</c> state; null expands none of them. Abilities always renders open.
/// </summary>
public sealed record UnitBlockRenderModel(
    int UnitIndex,
    UnitBlockViewModel Unit,
    RuleGlossary Glossary,
    IReadOnlySet<UnitBlockSection>? ExpandedSections = null);

/// <summary>The `/LivePlay` header's own view model - the roster's army-level metadata plus the two
/// roster-wide aggregations <see cref="LivePlayModel.BuildArmyHeader"/> computes: every
/// distinctly-named ArmyRule-origin ability present anywhere in the roster (<see cref="ArmyRules"/>,
/// deduplicated army-wide - distinct from <see cref="AttachedUnitAggregator"/>'s existing per-unit
/// dedup), and the roster's own resolved <see cref="Detachments"/>. Deliberately
/// carries no DP cost and no unit points cost.</summary>
public sealed record ArmyHeaderViewModel(
    string Name,
    IReadOnlyList<string> Faction,
    string BattleSize,
    int PointsSpent,
    int PointsLimit,
    string ForceDisposition,
    IReadOnlyList<Ability> ArmyRules,
    IReadOnlyList<ResolvedDetachment> Detachments);

/// <summary>Wraps <see cref="ArmyHeaderViewModel"/> with the <see cref="RuleGlossary"/> the
/// <c>_ArmyHeader</c> partial needs to build its own rule sheet triggers.</summary>
public sealed record ArmyHeaderRenderModel(
    ArmyHeaderViewModel Header,
    RuleGlossary Glossary);

/// <summary>The Army Sheet's model: the header and one row per unit, in paging order.</summary>
public sealed record ArmySheetRenderModel(
    ArmyHeaderViewModel Header,
    RuleGlossary Glossary,
    IReadOnlyList<UnitBlockViewModel> Units);
