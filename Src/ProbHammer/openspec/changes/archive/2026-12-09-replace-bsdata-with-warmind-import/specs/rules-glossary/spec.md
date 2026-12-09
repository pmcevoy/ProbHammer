# Spec Delta

## ADDED Requirements

### Requirement: Weapon-Keyword Rule Text From The Snapshot
The system SHALL build a `RuleDefinition` from every entry of the snapshot's weapon-keyword glossary,
with the entry's display title as `Name` (its `{X}`/`{Y}`/`{KW}` placeholders removed), its glossary
key as an `Alias`, and its text carried through verbatim.

#### Scenario: A parameterized keyword resolves from its own references
- **WHEN** the snapshot glossary has the entry "Sustained Hits {X}" with text "On a critical hit, the
  attack scores {X} more hits."
- **THEN** querying the glossary for `"SUSTAINED HITS 1"` returns a `RuleDefinition` with that text

#### Scenario: Anti resolves from its referenced form
- **WHEN** the snapshot glossary has the entry "Anti-{KW} {Y}"
- **THEN** querying the glossary for `"ANTI-VEHICLE 3+"` returns that entry's `RuleDefinition`

### Requirement: Faction Rule Text From The Snapshot
For the list's faction, the system SHALL build a `RuleDefinition` from each army rule, each selected
Detachment's rules, and each distinct ability name carried by any of the faction's datasheets,
taking the first text found for a name. An army or Detachment rule SHALL win over a datasheet
ability of the same name.

#### Scenario: A core ability referenced in brackets resolves
- **WHEN** an ability's text references `[DEEP STRIKE]` and some datasheet of the list's faction
  carries a "Deep Strike" ability
- **THEN** the reference resolves to a `RuleDefinition` with that ability's text

#### Scenario: A Detachment rule resolves by name
- **WHEN** the list selects Marshal's Household
- **THEN** querying the glossary for "Faith-Fuelled Resolve" returns that rule's text

## REMOVED Requirements

### Requirement: Universal Rule Text Extraction
**Reason**: BSData's game-system `sharedRules` no longer exist in the app.
**Migration**: Replaced by "Weapon-Keyword Rule Text From The Snapshot".

### Requirement: Faction and Library Rule Text Extraction
**Reason**: BSData catalogue closures no longer exist in the app.
**Migration**: Replaced by "Faction Rule Text From The Snapshot".
