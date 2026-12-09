# Spec Delta

## ADDED Requirements

### Requirement: Extraction From The Warmind Snapshot
The extraction tool SHALL read its corpus from the checked-in Warmind catalogue snapshot, covering
every datasheet ability, army rule, Detachment rule, Enhancement and upgrade text, and every text an
Enhancement or upgrade grants, and SHALL NOT read any other catalogue source.

#### Scenario: An upgrade's text is extracted
- **WHEN** the snapshot's Assault Brethren Detachment has the upgrade "Furious Assault"
- **THEN** the extraction output has a record for its text, tagged as an Enhancement

#### Scenario: A granted ability's text is extracted
- **WHEN** the snapshot's Marshal's Household upgrade "Inheritors of Sigismund" grants "Fights First"
  with its own text
- **THEN** the extraction output has a record for that granted text

## MODIFIED Requirements

### Requirement: Content-hash keying
Each extraction record SHALL be keyed by a stable hash computed over the normalized text alone, not
over the text's associated name(s).

#### Scenario: Re-running extraction against unchanged BSData
- **WHEN** the extraction tool is run twice against an unchanged catalogue snapshot
- **THEN** every record's hash key is identical across both runs

### Requirement: Presence tracking across runs
Each extraction record SHALL track when it was first observed and when it was most recently observed,
so content that disappears from a later corpus version is detectable rather than silently dropped.

#### Scenario: An ability is removed in a later BSData update
- **WHEN** an ability present in one extraction run is absent from a subsequent run against a
  refreshed catalogue snapshot
- **THEN** that ability's record is not deleted, and its last-observed timestamp does not advance on
  the later run, making the removal visible

## REMOVED Requirements

### Requirement: Reuse of existing corpus-resolution logic
**Reason**: The BSData closure-resolution and rule-walking logic is removed; the Warmind snapshot is
already flat, normalized data with no links to resolve.
**Migration**: Replaced by "Extraction From The Warmind Snapshot".
