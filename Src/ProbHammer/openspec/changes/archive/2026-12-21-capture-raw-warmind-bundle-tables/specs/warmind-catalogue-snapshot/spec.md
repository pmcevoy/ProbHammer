# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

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
