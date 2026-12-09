# Spec Delta

## ADDED Requirements

### Requirement: Detachment Rule Keyword Target Resolution
Once a roster's units and selected Detachments' rules are resolved, each Detachment rule whose text
has an ability-classification record with a keyword target SHALL attach a synthesized Ability (the
rule's Name and Text, Scope Unit, Origin Detachment Rule) to the `InboundAbilities` of every
`ICombatUnit` whose effective keyword set contains every target keyword, ignoring case. A rule with
no record, or a non-keyword target, attaches nothing.

#### Scenario: A keyword-matched Detachment rule attaches to every unit carrying that keyword
- **WHEN** a selected Detachment's own rule text has a catalogue record whose target is the keyword
  set {SWORD BRETHREN SQUAD}, and the roster contains a Sword Brethren Squad unit
- **THEN** that unit's `InboundAbilities` gains one `Ability` with that rule's own Name and Text,
  Origin Detachment Rule, Scope Unit

#### Scenario: A multi-keyword target requires every keyword
- **WHEN** a selected Detachment's own rule text has a catalogue record whose target is the keyword
  set {ADEPTUS ASTARTES, INFANTRY}, and the roster contains one unit carrying both keywords and
  another carrying only ADEPTUS ASTARTES
- **THEN** only the unit carrying both keywords gains the `Ability`

#### Scenario: A non-matching unit is unaffected
- **WHEN** a selected Detachment's own rule text is keyword-matched as above, and the roster also
  contains a unit whose effective keyword set does not include that keyword
- **THEN** that unit's `InboundAbilities` gains no `Ability` from this rule

#### Scenario: An attached unit gains a keyword-matched rule via any present component
- **WHEN** an `AttachedUnit`'s own effective keyword set (the union across its present components)
  includes the matched keyword because one attached component carries it, even though the Bodyguard
  does not
- **THEN** the whole `AttachedUnit`'s `InboundAbilities` gains the matched `Ability`, not just the
  contributing component's

#### Scenario: A Detachment rule with no baseline entry attaches nothing
- **WHEN** a selected Detachment's own rule text has no record in the ability-classification
  catalogue
- **THEN** no unit's `InboundAbilities` gains an `Ability` from that rule

#### Scenario: A Detachment rule classified with a non-keyword target attaches nothing
- **WHEN** a selected Detachment's own rule text has a catalogue record whose classified target is
  the bearer, the bearer's unit, or unconditional
- **THEN** no unit's `InboundAbilities` gains an `Ability` from that rule — it remains reference-only
  in the Army Header

## MODIFIED Requirements

### Requirement: Inbound Detachment-Rule Abilities
Every `ICombatUnit` SHALL expose a mutable `InboundAbilities` list of `Ability`, defaulting to
empty, set once while the roster is built (per Detachment Rule Keyword Target Resolution) and never
recomputed at render time — the same "settable post-construction, read everywhere" shape already
used by `IsHalfStrengthOverride`/`IsBattleShocked`. An `Ability` placed in `InboundAbilities` SHALL
carry an Origin of Detachment Rule, a Scope of Unit, and a Name/Text matching its source
`DetachmentRule` verbatim. Detachment Rule is an `AbilityOrigin` value never produced by Datasheet
resolution (`datasheet-catalogue`'s own Ability Shape requirement describes only the Origins a
Datasheet itself can resolve) — it exists only as the result of the matching step this requirement
describes.

#### Scenario: Default is empty
- **WHEN** an `ICombatUnit` is constructed
- **THEN** its `InboundAbilities` is empty until the Detachment-rule matching step runs

#### Scenario: A matched ability carries the source Detachment rule's own text verbatim
- **WHEN** a Detachment rule is matched to an `ICombatUnit`
- **THEN** the resulting `Ability` in that unit's `InboundAbilities` has the exact Name and Text of
  the source `DetachmentRule`, with Origin Detachment Rule and Scope Unit

#### Scenario: InboundAbilities is not recomputed per render
- **WHEN** an `ICombatUnit`'s `InboundAbilities` is read more than once across different requests
  (e.g. after a casualty adjustment)
- **THEN** it returns the same set every time — it is set once while the roster is built, never
  re-derived from live game state

### Requirement: Army Roster Container
An ArmyRoster SHALL wrap an army list's per-unit roster together with army-level metadata that no
individual Unit or AttachedUnit carries: the list's Name, PointsSpent, Faction (one or more ordered
names), Detachments (one or more, each carrying its own name together with the rule(s) resolved
for it — see `warmind-roster-import`'s Detachments And Army Rules — zero or more `(Name, Text)`
pairs, since not every Detachment declares a rule of its own), ForceDisposition, BattleSize, and
PointsLimit.

#### Scenario: Units collection is unchanged from the existing roster
- **WHEN** an ArmyRoster is built from an existing per-unit roster
- **THEN** its Units collection contains exactly those ICombatUnit instances, unmodified

#### Scenario: Single-faction army
- **WHEN** an ArmyRoster is built for an army with no sub-faction (e.g. a Chaos Space Marines list)
- **THEN** its Faction contains exactly one name

#### Scenario: Sub-faction army
- **WHEN** an ArmyRoster is built for a Black Templars list, which the catalogue snapshot holds as a
  faction of its own
- **THEN** its Faction contains exactly the name the snapshot gives that faction, "Black Templars"

#### Scenario: Multiple detachments
- **WHEN** an ArmyRoster is built for an army that selected more than one detachment
- **THEN** its Detachments contains one entry per selected detachment, in selection order, each
  carrying that Detachment's own resolved rule text

#### Scenario: A Detachment with no rule of its own carries an empty rule list
- **WHEN** an ArmyRoster is built for a Detachment that declares no rule of its own in the catalogue
  snapshot
- **THEN** that Detachment's entry carries an empty rule list rather than failing resolution

#### Scenario: Points spent is independent of the unit roster
- **WHEN** an ArmyRoster's Units collection is read
- **THEN** PointsSpent is not derived from or validated against the points of any Unit or AttachedUnit in Units, since no points value is tracked anywhere below ArmyRoster
