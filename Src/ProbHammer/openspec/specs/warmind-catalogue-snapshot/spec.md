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
by its minified variable name, its position, or which of the bundle's chunks holds it, and SHALL
read the tables without executing any of the bundle's code.

#### Scenario: A redeploy renames the minified variables
- **WHEN** Warmind redeploys and the catalogue table's variable name changes from one minified name
  to another, with its contents' shape unchanged
- **THEN** the refresh produces the same snapshot as before the rename

#### Scenario: The catalogue and glossary live in different chunks
- **WHEN** the datasheet catalogue is in one chunk and the weapon-keyword glossary in another
- **THEN** the refresh finds both and produces the same snapshot as from a single chunk holding both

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
faction. It SHALL also report each named raw table it could not find, and each table keyed by 11e
faction ids that no named raw table claims and that is not on the ignore list.

#### Scenario: A codex update touches one faction family
- **WHEN** a refresh picks up a bundle where only the Space Marine family's catalogue dates changed
- **THEN** the report lists those factions as changed, lists their added and removed datasheets, and
  lists no other faction

#### Scenario: A new faction-keyed table appears
- **WHEN** a bundle contains a table keyed by 11e faction ids that matches no named raw table and is
  not ignored
- **THEN** the report lists it with a sample of its shape

#### Scenario: The ignored custom-character table is not reported
- **WHEN** a bundle contains the Crucible of Champions custom-character table
- **THEN** the report does not list it and the raw capture does not include it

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

### Requirement: Every Chunk The Builder Page References Is Read
Without a local bundle, the refresh tool SHALL download every JavaScript asset the builder page
references, as its module script or as a module preload, and search them all for tables. Given
local bundle files instead, it SHALL search every file given.

#### Scenario: The catalogue ships in a preloaded chunk
- **WHEN** the builder page names `index-<hash>.js` as its script and `data-11e-<hash>.js` as a
  module preload
- **THEN** the refresh downloads both and finds the catalogue in the preloaded chunk

#### Scenario: Several local bundle files
- **WHEN** the tool is run with two local bundle files
- **THEN** it searches both, as it would the downloaded chunks

### Requirement: Manifest Records Every Source Chunk
The snapshot manifest SHALL record the name and SHA-256 of every chunk the refresh read. The
refresh time SHALL change only when that set of names and hashes changes.

#### Scenario: Two chunks are recorded
- **WHEN** a refresh reads `index-<hash>.js` and `data-11e-<hash>.js`
- **THEN** the manifest lists both names with their hashes

#### Scenario: A rerun on the same chunks keeps the refresh time
- **WHEN** the refresh runs again on chunks with the same names and hashes
- **THEN** the manifest's refresh time is unchanged

### Requirement: Raw Capture Of The Catalogue
Each refresh SHALL write the bundle's 11e datasheet catalogue table to the raw capture folder
verbatim, with every field Warmind provides and in Warmind's own key and list order, as one indented
JSON file per 11e faction. The application SHALL NOT read the raw capture.

#### Scenario: A field the snapshot drops is kept raw
- **WHEN** a Black Templars ability in the bundle carries structured effect data that the
  normalized snapshot does not keep
- **THEN** the raw Black Templars catalogue file holds that ability with its structured effect data

### Requirement: Raw Capture Of Named Side Tables
Each refresh SHALL locate each named 40K side table by its shape, in any chunk, and write it to the
raw capture folder under that table's name, verbatim, as indented JSON, split into one file per
faction when the table is keyed by faction. The named tables are: rule timing, army-rule effects,
Detachment-rule effects, unit CP gains, Enhancement CP gains, points changes, and the small
faction config maps.

#### Scenario: The rule-timing table is captured per faction
- **WHEN** the bundle holds the per-ability phase and turn table keyed by faction
- **THEN** the raw capture has one rule-timing file per faction, each with that faction's entries
  verbatim

#### Scenario: A table moves to another chunk
- **WHEN** a redeploy moves a named side table from one chunk to another with its shape unchanged
- **THEN** the raw capture writes it to the same file as before

### Requirement: Raw Capture Mirrors The Current Bundle
Each successful refresh SHALL clear the raw capture folder and rewrite it, so it holds only what
the current bundle provides. Refreshing twice from the same chunks SHALL produce byte-identical raw
files. A failed refresh SHALL leave the raw capture unchanged.

#### Scenario: A table that is gone disappears
- **WHEN** a refresh no longer finds a named side table that the previous refresh captured
- **THEN** that table's raw files are absent after the refresh

#### Scenario: A failed refresh leaves the raw capture alone
- **WHEN** a refresh fails because the datasheet catalogue cannot be found
- **THEN** the raw capture folder is unchanged

### Requirement: A Missing Named Side Table Does Not Fail The Refresh
When a named side table cannot be found, the refresh SHALL still write the normalized snapshot and
every other raw table, and SHALL name the missing table in its report.

#### Scenario: The rule-timing table is missing
- **WHEN** a bundle has the datasheet catalogue and glossary but no rule-timing table
- **THEN** the refresh succeeds, writes the snapshot and the other raw tables, and reports the
  rule-timing table as not found
