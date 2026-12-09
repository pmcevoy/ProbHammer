# warmind-catalogue-snapshot Specification

## Purpose
Extracts Warmind's 11th-edition catalogue from its published web bundle into a checked-in,
normalized snapshot that is ProbHammer's sole source of datasheet, rule and glossary data, refreshed
deliberately rather than read live.

## Requirements

### Requirement: Snapshot Content
The refresh tool SHALL write a snapshot holding, for every 11e faction: its datasheets (id, name,
role, keywords, faction keywords, whether it is a Legends unit, statlines including invulnerable save, weapon profiles, abilities with text,
composition model types with fixed weapons and option groups (each option with its weapons, rule
text and granted ability names), Leader attach targets, points
pricing), its army rules, and its Detachments (rules, Stratagems, Enhancements and upgrades with
their text, granted abilities and granted weapons). It SHALL also hold the weapon-keyword glossary.

#### Scenario: A datasheet carries everything a list needs
- **WHEN** the snapshot is refreshed from a bundle containing Black Templars' Crusader Squad
- **THEN** the snapshot's Crusader Squad has its three statlines, every weapon profile, both
  abilities with their text, its faction keywords Adeptus Astartes and Black Templars, and model types Sword Brother, Initiates, Initiate with Special Weapon
  and Neophytes, each with its fixed weapons and option groups

#### Scenario: A Detachment carries its Enhancements and Stratagems
- **WHEN** the snapshot is refreshed from a bundle containing Black Templars' Assault Brethren
  Detachment
- **THEN** the snapshot's Assault Brethren has its rule Assault Mastery, its Stratagems with cost,
  turn, when, target and effect, and its Enhancements with points and text, including Imperium's
  Sword's granted weapon profile

#### Scenario: Other game systems are left out
- **WHEN** the bundle also contains Horus Heresy, Kill Team, Combat Patrol and 10th edition data
- **THEN** none of it appears in the snapshot

### Requirement: Tables Are Located By Shape
The refresh tool SHALL identify each catalogue table in the bundle by the shape of its contents, not
by its minified variable name or its position, and SHALL read the tables without executing any of
the bundle's code.

#### Scenario: A redeploy renames the minified variables
- **WHEN** Warmind redeploys and the catalogue table's variable name changes from one minified name
  to another, with its contents' shape unchanged
- **THEN** the refresh produces the same snapshot as before the rename

### Requirement: Refresh Fails Without Writing On Unrecognized Data
If the refresh tool cannot locate exactly one table of each required shape, or a located table is
missing a field the snapshot needs, it SHALL fail with a message naming what it could not find and
SHALL leave the existing snapshot unchanged.

#### Scenario: The catalogue's shape changes
- **WHEN** a new bundle's datasheets no longer have a `composition` field
- **THEN** the refresh fails naming the missing field, and the checked-in snapshot is unchanged

#### Scenario: Two candidate tables match a shape
- **WHEN** a bundle contains two tables that both match the datasheet catalogue's shape
- **THEN** the refresh fails naming the ambiguity, and the checked-in snapshot is unchanged

### Requirement: Every Model Type Resolves To One Statline
At refresh time, the tool SHALL resolve every datasheet composition model type to exactly one of
that datasheet's statlines and record the result in the snapshot. Matching ignores case, footnote
asterisks, apostrophe style and a plural `s`, then accepts an exact name, then a name containing the
other, then a datasheet's only statline. An override list entry wins over everything, and
Warmind's own `statMatch` hint for the model type, when it names one of the datasheet's statlines,
wins over the matching steps. Each remaining case needs an entry in a maintained override
list, or the refresh fails.

#### Scenario: Singular and plural names match
- **WHEN** Crusader Squad has model type "Initiates" and a statline labelled "Initiate"
- **THEN** "Initiates" resolves to the "Initiate" statline

#### Scenario: A longer model-type name contains the statline name
- **WHEN** Crusader Squad has model type "Initiate with Special Weapon"
- **THEN** it resolves to the "Initiate" statline

#### Scenario: Footnote markers and containment both apply
- **WHEN** Chaplain Grimaldus has model types "Chaplain Grimaldus" and "Cenobyte Servitors*" and
  statlines "Grimaldus" and "Cenobyte Servitor"
- **THEN** they resolve to "Grimaldus" and "Cenobyte Servitor" respectively

#### Scenario: A single statline serves every model type
- **WHEN** Scout Squad has one statline labelled "Scout Squad" and four model types
- **THEN** all four model types resolve to that statline

#### Scenario: An unmatched model type fails the refresh
- **WHEN** a datasheet has two statlines and a model type matching neither, with no override entry
- **THEN** the refresh fails naming the faction, datasheet and model type, and the snapshot is
  unchanged

### Requirement: Retired Option Names Are Kept
The snapshot SHALL keep each datasheet's mapping from retired loadout option names to their current
names, so lists saved before an option was renamed still resolve.

#### Scenario: A renamed option is carried in the snapshot
- **WHEN** the bundle's Crusader Squad maps Initiates' retired option "heavy bolt pistol and Astartes
  chainsword" to "heavy bolt pistol and Initiate chainsword"
- **THEN** the snapshot's Crusader Squad carries that mapping

### Requirement: Refresh Report
After a successful refresh the tool SHALL report, against the snapshot it replaced, the factions
whose catalogue date changed, and the datasheets, Detachments and Enhancements added or removed per
faction.

#### Scenario: A codex update touches one faction family
- **WHEN** a refresh picks up a bundle where only the Space Marine family's catalogue dates changed
- **THEN** the report lists those factions as changed, lists their added and removed datasheets, and
  lists no other faction

### Requirement: Deterministic Snapshot
Refreshing twice from the same bundle SHALL produce byte-identical snapshot files.

#### Scenario: Re-running on an unchanged bundle
- **WHEN** the refresh tool is run twice against the same bundle
- **THEN** the second run leaves the snapshot files byte-identical and reports no changes

### Requirement: The App Never Reads Warmind's Catalogue Live
The running application SHALL read catalogue data only from the checked-in snapshot, and SHALL NOT
contact Warmind for catalogue data. A snapshot refresh is a manual, developer-run step.

#### Scenario: The app runs without network access to Warmind's site
- **WHEN** the application renders `/LivePlay` for a stored list with no network access to
  warmind.online
- **THEN** the page renders fully from the snapshot
