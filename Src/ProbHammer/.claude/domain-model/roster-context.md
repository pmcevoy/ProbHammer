# Roster Context

```
ModelLine(StatlineName, Weapons: IReadOnlyList<string>, Count, Abilities: IReadOnlyList<Ability>,
          Keywords: IReadOnlySet<string> = [])
                     // see Keywords property's own doc comment
  RemainingCount   // live, adjustable in both directions; alive/dead granularity only, clamped
                   // to [0, Count]
  SetRemainingCount(value)   // see method's own doc comment
  RemoveCasualties(n)         // thin wrapper: SetRemainingCount(RemainingCount - n)

Unit : ICombatUnit
  Datasheet, Enhancements: IReadOnlyList<Ability>, ModelLines
                     // Enhancements holds resolved Ability objects (via ArmyRosterEnricher's
                     // Enhancement resolution in army-list-import-pipeline.md), not raw name strings - was
                     // IReadOnlyList<string>, populated straight from the parsed export with no
                     // cross-reference against the catalogue at all, confirmed unused elsewhere
                     // at the time.
  IsPresent   // any model-line with RemainingCount > 0
  Components -> [this]

AttachedUnit : ICombatUnit
  Bodyguard: Unit, Attached: IReadOnlyList<Unit>   // open collection, not fixed Leader/Support slots
  Components -> [Bodyguard, ..Attached]

ICombatUnit
  Components: IReadOnlyList<Unit>   // see interface's own doc comment
  Name: string                      // computed, not stored - see Pure functions below
  IsHalfStrengthOverride: bool      // see property's own doc comment. One flag per ICombatUnit -
                                     // an AttachedUnit's own flag is unrelated to its Bodyguard's/
                                     // each Attached Unit's own flag.
  IsBattleShocked: bool             // see property's own doc comment; 11e only clears Battle-shock
                                     // on a *passed* subsequent test, so this is a plain persistent
                                     // latch the player clears themselves (the app has no turn-
                                     // tracking concept to auto-reset it against anyway).
  InboundAbilities: IReadOnlyList<Ability>   // apply-detachment-rule-keyword-targets - mutable,
                                     // defaults to empty, set once during roster enrichment by
                                     // DetachmentRuleInboundAbilityResolver.Apply (called from
                                     // ArmyRosterProvider.Build, see army-list-import-pipeline.md)
                                     // and never recomputed at render time - same "settable
                                     // post-construction, read everywhere" shape as
                                     // IsHalfStrengthOverride/IsBattleShocked. Every entry carries
                                     // Origin DetachmentRule, Scope Unit.
  ConditionActivations               // condition-toggles - player-set, defaults to Empty, replayed
                                     // per request like IsBattleShocked. Ability name (case-
                                     // insensitive) -> AbilityActivation(Conditions: set of
                                     // condition texts, "" for a usage-limit/turn-only condition;
                                     // Choices: group index -> selected option indexes). Never
                                     // changed by the system; unknown names/conditions are ignored.
```

**Pure functions (not stored state):**
- `KeywordResolution.EffectiveKeywords(ICombatUnit)` — see class's and method's own doc comments.
  Model-level keyword checks must read a specific `Unit.Datasheet.Keywords` together with that
  specific model's own `ModelLine.Keywords` directly, never a sibling `ModelLine`'s and never this
  union.
- `ToughnessResolution.ResolveDefendingToughness(AttachedUnit)` — see class's and method's own doc
  comments.
- `ICombatUnit.Name` — see `ICombatUnit.Name`'s own doc comment (computed on read, not stored) and
  `AttachedUnit.Name`'s own doc comment for the humanized-join shape. Duplicate attached-leader
  names are not deduplicated (two Marshals render as `"...with Marshal and Marshal"`) — a known,
  accepted limitation.
- `HalfStrengthResolution` — see each method's own doc comment (`StartingStrength`/
  `CurrentStrength`/`IsAtOrBelowHalfStrength`/`IsAtOrBelowHalfStrengthStatus`). Rounds down (a real
  bug once used `ceil`, one casualty too eager).

**Aggregate view** (`AttachedUnitAggregator.Build(ICombatUnit) -> AttachedUnitAggregateView`):

```
AttachedUnitAggregateView(Name: string, IsAttachedUnit: bool, Statlines, Weapons,
                           Abilities, Keywords)
  // Name is the source combatUnit.Name, copied through unchanged. IsAttachedUnit is
  // `combatUnit is AttachedUnit` - lets a page-layer consumer distinguish source type without
  // re-deriving it from Statlines/Weapons shape; true even with zero Attached units.

ModelLineLoadout(WeaponsLabel, Weapons: IReadOnlyList<string>, RemainingCount, InitialCount)
  // WeaponsLabel is Weapons (== that ModelLine.Weapons) comma-joined, e.g. "Bolt pistol, Heavy Bolt
  // pistol, Power fist" - Weapons itself is carried alongside for a consumer that needs the raw list.

AggregateStatlineEntry(ComponentName, StatlineName, Statline, RemainingCount, InitialCount,
                        Loadouts: IReadOnlyList<ModelLineLoadout>,
                        NotAppliedEffects: IReadOnlyList<NotAppliedStatlineEffect> = [])
  // NotAppliedEffects (value-provenance-popovers): every conditional Scalar/InvulnerableSave effect
  // reaching this entry, recorded unapplied - see statline-flag-rules.md.
  // ComponentName is the owning component's Datasheet.Name - lets a downstream consumer detect
  // component boundaries without re-deriving them from Statlines' declared order.
  // RemainingCount/InitialCount are summed across every ModelLine sharing StatlineName, including
  // fully-removed casualties. Loadouts has one entry per contributing ModelLine (not collapsed by
  // weapon list) so a fully-wiped loadout-variant still shows 0/InitialCount instead of
  // disappearing.

WeaponContribution(ComponentName, StatlineName, Count, PerModelAttacks, Name: string, LoadoutIndex = -1,
                    NotAppliedEffects: IReadOnlyList<NotAppliedWeaponEffect> = [],
                    AttacksContributions: IReadOnlyList<AttacksContribution> = [],
                    KeywordGrants: IReadOnlyList<KeywordGrant> = [],
                    NotAppliedKeywordGrants: IReadOnlyList<NotAppliedKeywordGrant> = [])
  // ComponentName is the owning Unit.Datasheet.Name; Count is that ModelLine's RemainingCount.
  // Name is the contributing WeaponProfile's own Name, resolved at the same point PerModelAttacks
  // is (name-weapon-group-contributions) - feeds AggregateWeaponEntry.Name's composite computation
  // below.
  // LoadoutIndex is the contributing ModelLine's position within its statline's own Loadouts list
  // (-1 when the statline has only one ModelLine, so no Loadouts breakdown renders at all) - see
  // the record's own doc comment for why it's needed (two sibling loadouts under the same statline
  // name are otherwise indistinguishable by ComponentName/StatlineName alone, and Count isn't
  // reliable either, since two loadouts can coincidentally share a model count).
  // NotAppliedEffects (value-provenance-popovers) records every present, bearer-scoped,
  // selector-matched conditional WeaponCharacteristicEffect - matched the same way an applied one
  // would be, but left unapplied - as NotAppliedWeaponEffect(SourceAbility, Characteristic, Verb,
  // Amount, Condition): Amount is the signed per-model change (the assigned value for Set), and
  // EffectCondition carries the usage limit, turn ownership, condition text and choice-branch flag.
  // AttacksContributions (resolve-weapon-attacks-effects) - see AttacksContribution below and
  // "Weapon-characteristic effect resolution" further down.
  // KeywordGrants / NotAppliedKeywordGrants (granted-weapon-keyword-chips) - see "Weapon keyword
  // grants" further down.

KeywordGrant(SourceAbility: Ability, Keyword: string, ReplacedKeyword: string?)
NotAppliedKeywordGrant(SourceAbility: Ability, Keyword: string, Condition: EffectCondition)
  // An applied grant that changed the contribution's keywords (ReplacedKeyword set when it was a
  // better value of a native keyword), and a conditional grant that would change them.

AttacksContribution(SourceAbility: Ability, Amount: int)
  // resolve-weapon-attacks-effects: one matched, non-caveated Attacks-characteristic effect
  // reaching a WeaponContribution - the source ability plus its own resolved signed per-model
  // amount (CharacteristicModificationResolver.ResolveAttacksAmount). Never folded into
  // PerModelAttacks - see "Weapon-characteristic effect resolution" below for why.

AggregateWeaponEntry(Profile: WeaponProfile, TotalAttacks: DiceExpression, Name: string,
                      Contributions: IReadOnlyList<WeaponContribution>,
                      NotAppliedEffects: IReadOnlyList<NotAppliedWeaponEffect> = [],
                      KeywordGrants: IReadOnlyList<KeywordGrant> = [],
                      NotAppliedKeywordGrants: IReadOnlyList<NotAppliedKeywordGrant> = [])
  // see record's own doc comment. Name is the group's own composite display name (below) - not
  // Profile.Name, which stays an arbitrary, non-authoritative first-inserted value.
  // NotAppliedEffects is every contribution's own NotAppliedEffects, distinct by source ability and
  // characteristic, in first-encountered order; KeywordGrants/NotAppliedKeywordGrants likewise,
  // distinct by source ability and keyword.

AggregateAbilityEntry(ComponentName: string?, StatlineName: string?, Ability: Ability,
                       ContributingComponentNames: IReadOnlyList<string> = [])
  // see the record's own doc comment for the full rationale and collapse rule (StatlineName null
  // vs. set; the gate-and-dedupe-core-rule-abilities cross-component collapse). Also has a 3-arg
  // convenience ctor (ComponentName: string, StatlineName, Ability) forwarding to the 4-arg form
  // with ContributingComponentNames: [] - the ordinary single-component-source case.
```

- `Statlines` — built by walking components in display order (an `AttachedUnit`'s `Attached` list
  then its `Bodyguard`; a plain `Unit` is just itself), and within each component, its
  `Datasheet.Statlines` in declared order. For each declared name, only that component's own
  `ModelLine`s are matched (case-insensitive) — per-name grouping is scoped to a single component,
  so two components can never merge into one entry even sharing a statline name (real 40k
  attachment rules attach by Leader/Support ability, not by name, and don't allow two identically-
  named Leader/Support units on one Bodyguard). An entry is built from every model-line sharing the
  name regardless of `RemainingCount` (unlike `Weapons` below), and — since `casualty-tracking` —
  is included whenever the component has *any* model-line referencing that name at all, even once
  every one reaches `RemainingCount == 0` (reports `RemainingCount: 0` against the unchanged
  `InitialCount` rather than disappearing). Omitted only when the name was never referenced to
  begin with. This "persist at zero" behavior exists so `/LivePlay`'s casualty control always has a
  row to revert from — see `live-play-view`'s "Stats Hide For Deselected Or Dead Runs" for the
  paired UI behavior. A squad leader resolved at Warmind import has its own statline name (see
  warmind-roster-import.md), so it gets its own entry here.
- `Weapons` — grouped by `WeaponProfile.EqualityKey()` (excludes Name/Range/Attacks; keywords
  compare by `WeaponKeyword` identity plus value, so Sustained Hits 1 and 2, or Anti-Infantry and
  Anti-Vehicle, never merge) across only
  `RemainingCount > 0` model-lines. `TotalAttacks` is computed per contribution as
  `(profile.A + attacksContributions.Sum(c => c.Amount)).Scale(modelLine.RemainingCount)`,
  `Add`-reduced across every contributor sharing the `EqualityKey` — **not** a representative
  contributor's raw `A` with only the model count summed (the bug this shape fixes: 4 models × A3
  and 1 model × A7 sharing an `EqualityKey` must total 19, not silently report one contributor's A
  with Count=5). `Name` (`name-weapon-group-contributions`) is likewise computed from every
  contribution, not a representative contributor's own `Profile.Name`: order-preserving `Distinct()`
  over `Contributions.Select(c => c.Name)`, then joined 1 → itself, 2 → `"X and Y"`, 3+ →
  `"X, Y, and Z"` (trailing Oxford comma) — the same join convention `AttachedUnit.Name` already uses
  for its own Bodyguard-plus-Attached composite name. Since Name plays no role in `EqualityKey`, a
  group merging two differently-named weapons sharing an identical structural profile (e.g. a Bolt
  rifle and a Combat rifle) is expected and unchanged by this — only what that group displays as its
  name changed, from an arbitrary single contributor's Name to this composite.
- **Weapon-characteristic effect resolution** (`resolve-weapon-characteristic-effects`,
  `resolve-weapon-attacks-effects`) — before `EqualityKey` grouping runs, `BuildWeapons` resolves
  each contribution's own base `WeaponProfile` against every present, unconditional, bearer-scoped,
  selector-matched `WeaponCharacteristicEffect` from the ability-classification catalogue,
  via two genuinely different mechanisms depending on the named characteristic:
  - **S/AP/D and BS/WS** (`ResolveContributionProfile`) — mutates the matched field in place via
    `WeaponCharacteristicEffectResolver.Resolve`, the same "mutate a `ScalarCharacteristicView`
    field" convention `ApplyStatlineFlagRules` already uses for `Statline`. A mutation reaching
    every current contributor of what would otherwise be one `EqualityKey` group leaves it merged
    (reporting the mutated value); a mutation reaching only some of them splits the group.
    `"BS"` and `"WS"` both name the weapon's one `Skill`: `WeaponEffectMatches` adds
    `WeaponCharacteristicEffectResolver.SkillEffectApplies` to the selector match, so a `"BS"`
    effect reaches only ranged weapons and a `"WS"` effect only melee ones, applied or not. A Skill of
    0 ("N/A", e.g. a Torrent weapon) is never reached.
  - **Attacks ("A")** (`ResolveAttacksContributions`) — never mutates `WeaponProfile.A` (a bare
    `DiceExpression`, excluded from `EqualityKey` since it's the summed quantity, not part of the
    weapon's identity — `WeaponCharacteristicEffectResolver` still throws for it). Instead resolves
    each matched effect into a signed per-model amount
    (`CharacteristicModificationResolver.ResolveAttacksAmount`) and records it as a separate
    `AttacksContribution` on the contribution, leaving `PerModelAttacks` untouched — folding several
    abilities' amounts into one resolved value would discard the per-ability attribution the render
    layer needs (`live-play-view`'s "Weapon Ability-Contribution Row Rendering"). A recorded Attacks
    amount never splits or merges an `EqualityKey` group, unlike S/AP/D.

  Both mechanisms share the same matching machinery (`MatchedWeaponEffects<TEffect>`, using
  `TryGetApplicableClassification`/`IsBearerOf`/`WeaponEffectMatches`) and the same conditional
  counterpart (`FindNotAppliedEffects`, which never mutates the profile or records an Attacks amount —
  it records a `NotAppliedWeaponEffect` per matched conditional S/AP/D/BS/WS/A effect, since a condition
  has no evaluation mechanism in this app). `TryGetApplicableClassification` is shared with the
  Statline path, so a Detachment-rule-origin ability reaches every component's weapons despite its
  keyword-classified target, exactly as it reaches every Statline row.
- **Weapon keyword grants** (`granted-weapon-keyword-chips`) — after S/AP/D, `ResolveContributionProfile`
  resolves each matched unconditional `WeaponKeywordGrantEffect` against the contribution's current
  `KeywordsText` via `WeaponKeywordGrantResolver.Apply` (native wins unless the grant's value is
  strictly better; a better value replaces the native token in place), rewriting `KeywordsText` and
  recording a `KeywordGrant` only when something changed. Since keywords feed `EqualityKey`, a grant
  reaching only some contributors splits the group. `FindNotAppliedKeywordGrants` checks each matched
  conditional grant against the already-resolved keywords and records a `NotAppliedKeywordGrant` only
  when it would change them; it never splits.
- **Effect state and condition activation** (`condition-toggles`) — `MatchAbilities` pairs every
  classified effect of each applicable present ability with `EffectStates.Of(classification, effect,
  activation)`: `Applied` (unconditional, an activated condition text, or a selected choice option),
  `Suppressed` (an unselected option of a group with a selection - dropped everywhere), or
  `NotApplied`. Every path above that says "unconditional" takes `Applied` effects, and every
  not-applied recorder takes `NotApplied` ones, so an activated effect splits rows and follows bearer
  liveness exactly as an unconditional one. `ResolveCaveatedInvulnerableSaves` stays unconditional-
  only. `AttachedUnitAggregateView.ActivatableConditions` reports one `ConditionToggle(Ability,
  ConditionText, UsageLimit?, TurnOwnership?, IsActive)` per distinct non-choice condition text and
  one `ChoiceToggle(Ability, GroupIndex, Group, Selected)` per choice group, deduped by ability name,
  and only when one of that slot's effects reaches a present Statline entry or weapon contribution
  (bearer + selector, before the applied/not-applied split).
- `Abilities` — built by `BuildAbilities`, walking components in `BuildStatlines`'s display order.
  For each component where `IsPresent`: one entry per `Datasheet.Ability` (`StatlineName: null`),
  one entry per resolved `Unit.Enhancements` ability (`StatlineName: null`, reported the same way
  as a Datasheet-sourced ability), then one entry per `Ability` on each present (`RemainingCount >
  0`) `ModelLine` (`StatlineName:` that line's name). No cross-component combination/dedup,
  mirroring `Statlines`' per-component scoping. The explicit `IsPresent` guard covers both
  component-wide sources, since neither has a statline-level gate to fall through the way
  `BuildStatlines` naturally does. A `ModelLine`-sourced entry disappears once that line's
  `RemainingCount` reaches 0. `/LivePlay` renders an Enhancement-classified entry
  (`Ability.Origin == Enhancement`) with a leading `✦ ` wherever an ability name renders (including
  the rule sheet's title bar) — see `_UnitBlock.cshtml`'s `AbilityDisplayName` helper. Renders as a
  row in the Abilities section (`live-play-portrait-redesign`); `Ability.Scope` is always `Unit` for
  every imported ability; a genuine per-Enhancement Model/Unit scope is deferred
  (`.claude/vnext-ideas.md`). Since `apply-detachment-rule-keyword-targets`, `BuildAbilities` also
  appends one entry per `combatUnit.InboundAbilities` (`ComponentName: null, StatlineName: null` —
  the same "belongs to no single component" slot an Army Rule promotion occupies), read directly
  from the `ICombatUnit` rather than derived from any per-component entry, and reported regardless
  of which (if any) present component contributed the keyword that produced the match — but only
  while some component of the combat unit is still present (`combatUnit.Components.Any(c =>
  c.IsPresent)`), since this source has no per-component `IsPresent` gate of its own to fall through
  the way the rest of `BuildAbilities` naturally does. The whole-unit slot is for abilities arriving
  from outside the attached unit (Army and Detachment rules today, keyword grants from other units
  later), never for a Leader's own grants, which stay in the Leader's cell (user decision 2026-10-27).
- `Keywords` — wired directly to `KeywordResolution.EffectiveKeywords`.

`AttachedUnitAggregator.Build` computes one `RemainingCount > 0`-filtered `presentLines` list from
`combatUnit.Components`, feeding only `BuildWeapons` (a fully-dead model-line contributes nothing
to a weapon total). `BuildStatlines` and `BuildAbilities` both take `combatUnit` directly rather
than a pre-flattened line list, sharing a private `ComponentDisplayOrder` helper — both already
need each component's own `Datasheet`, so each walks `component.ModelLines` per component, which
is also what makes per-component merge scoping fall out for free. Unfiltered access to
`ModelLine`s (so fully-dead loadout-variants and correct `InitialCount`s stay visible in
`Statlines`) happens naturally since `BuildStatlines` reads `component.ModelLines` directly rather
than through the `presentLines` filter.

---

**`ArmyRoster`** (`Domain/Roster/ArmyRoster.cs`) wraps the per-unit roster (`Units`, an
`IReadOnlyList<ICombatUnit>`) with army-level metadata — see `Faction`'s and `Detachments`' own
doc comments for their ordering conventions (`ResolvedDetachment(Name, Rules: IReadOnlyList<DetachmentRule>)`,
`DetachmentRule(Name, Text)` — see "Detachment Resolution" in army-list-import-pipeline.md).
Originally added ahead of the (then-unbuilt) GW-app export parser so parsing work had a settled target type;
`import-army-list-for-live-play`'s real `ArmyListParser`/`ArmyRosterEnricher` now populate this
exact shape from a real pasted export unchanged. `PointsSpent` is still plain sample data on the
`Examples/` fixture path — not derived from or reconciled against `Units`, since no points value is
tracked anywhere below `ArmyRoster`; a real import's `PointsSpent` comes from the export text
itself. `Examples/View.MyArmyRoster()` remains a thin projection with no `/LivePlay` call site —
`Examples/` stays in the tree for future exploration, unreferenced by `Web`.
