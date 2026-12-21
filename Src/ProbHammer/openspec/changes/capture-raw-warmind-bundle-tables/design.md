# Design

## Context

`tools/WarmindSnapshot` reads `/builder/index.html`, takes the first `assets/index-*.js`, converts
every static literal initializer to JSON (`StaticLiteralWalker`), and picks the catalogue and the
weapon-keyword glossary by shape (`BundleTables`). `SnapshotNormalizer` projects them onto the
snapshot layout; `SnapshotStore` writes it with a manifest holding one `bundle` and `bundleSha256`.
The app reads only `manifest.factions` and the faction files.

Findings from the 2026-12-21 spike against `index-CXqzowQm.js` and `data-11e-GgHaKPoy.js`:

- `data-11e` holds exactly one static table, the multi-edition catalogue. `index` holds 1,840,
  mostly other game systems, including the weapon-keyword glossary.
- Running the unchanged tool on the two files concatenated succeeds with no shape or statline
  errors, so only the download is broken.
- 20 `index` tables are keyed by 11e faction ids, two of them under an `"11e"` key. One is the 10e
  Crucible of Champions custom-character data (labelled `BSData wh40k-10e · Crucible of Champions`
  in the bundle), 76 invented characters in a BattleScribe-style shape.
- `/builder/` is not a redirect. An inline script sends phone-sized touch clients to `/app/`; an
  `HttpClient` never runs it.

## Goals / Non-Goals

**Goals:**
- A live refresh works again and survives further chunk splits.
- A raw, diffable capture of the 11e catalogue and the 40K side tables, kept alongside the
  normalized snapshot.

**Non-Goals:**
- Adding any raw field to the normalized snapshot or the domain model. Reclassification decides
  what to consume, later.
- Capturing other game systems, the 10e Crucible table, or app code tables.
- Reading `/app/`.

## Decisions

### Chunk discovery: every referenced JS asset

The downloader collects the `src` of each `<script type="module">` and the `href` of each
`<link rel="modulepreload">` under `/builder/assets/`, downloads each, and passes all sources on.
Shape location already ignores names and positions, so which chunk holds a table stops mattering.
Alternative, the explicit `index-*` and `data-11e-*` pair: rejected, it breaks on the next split.

### Parse each chunk separately, search the union

`StaticLiteralWalker` runs per chunk and the table lists are concatenated before `BundleTables`
looks for its shapes. Concatenating source text worked in the spike but mixes two modules' minified
names and imports. The "exactly one match" rule now applies across all chunks.

### Manifest: a `chunks` list

`bundle`/`bundleSha256` become `chunks: [{ name, sha256 }]`, sorted by name. `refreshedAt` keeps
its rule: unchanged when the list is identical. `--bundle` may repeat; local file names stand in
for chunk names.

### Raw capture layout

```
tools/WarmindSnapshot/raw/
  catalogue/<faction>.json               11e entries of the data-11e table, verbatim
  rule-timing/<faction>.json             phase/turn per rule: faction -> armyRules, detachments,
                                         units, enhancements
  army-rule-effects.json                 structured army-rule effects
  detachment-rule-effects/<faction>.json structured Detachment-rule effects
  cp-gains/units.json                    under "11e"; entries with a unitId
  cp-gains/enhancements.json             under "11e"; Enhancement entries (en_ rule ids)
  points-changes.json                    was/now points, new and gone units and Detachments
  config/<name>.json                     the small faction-keyed maps
```

The two CP-gain tables are separate tables in the bundle, so each has its own predicate; nothing
splits one table.

Final config names (apply, 2026-12-21, against `index-CXqzowQm.js`), each from what the bundle
does with the table:

| File | Content |
|---|---|
| `faction-keywords` | every faction's faction keywords ("Adeptus Astartes", "Black Templars") |
| `parent-faction-keywords` | the parent keyword some factions' units also carry (Adeptus Astartes, Heretic Astartes, Legiones Daemonica) |
| `faction-aliases` | lower-case alternative names ("sisters of battle") |
| `faction-codes` | short codes ("BT") |
| `parent-faction` | a chapter's parent faction id (black-templars -> space-marines) |
| `grand-alliance` | imperium / chaos / aeldari |
| `detachment-army-keywords` | a Detachment that recruits by keyword and requires named units (Ynnari) |
| `detachment-allies` | a Detachment that unlocks a daemon legion, with points caps |
| `allied-units` | named allied units with points caps (Cult of the Dark Gods) |
| `allied-factions` | an allied faction with caps and rules (Corsairs and Travelling Players; the duplicate copy collapses) |
| `detachment-unit-copy-limits` | per-Detachment raised copy limits (Harlequin characters) |
| `unit-name-groups` | a word in restriction text expanded to unit names ("raiders") |

`faction-keywords` and `parent-faction-keywords` share a shape (faction -> keyword list) and
differ only in coverage: the first keys every catalogue faction, the second some. The 10e Crucible
table is matched by its per-faction `archetypes` list.

A table is split per faction when it is keyed by faction and large; small tables stay one file.
Each file is the table's (or faction slice's) JSON as found, indented, LF endings, a trailing
newline, source key order kept. `catalogue/` keeps only `edition == "11e"` entries, matching the
scope; each file is the faction object whole.

Config maps get a name from what their content is, decided per table during apply (for example
`parent-faction`, `faction-aliases`, `faction-codes`, `grand-alliance`, `allied-units`). Every
named table, config maps included, has its own predicate in one place, next to the ignore
predicate for the Crucible table.

### Identical duplicate tables

The bundle has at least one pair of faction-keyed tables with identical content (the drukhari
Corsairs and Travelling Players map). A named predicate matching several tables whose JSON is
identical takes one; matches that differ fail that raw table with an ambiguity line in the report
(it does not fail the refresh). The same dedupe applies before listing unclaimed tables.

### Unclaimed-table detection

A table counts as faction-keyed when it is an object whose keys are all 11e faction ids from the
located catalogue, or an object with an `"11e"` key whose value is. Every faction-keyed table not
claimed by a named predicate or the ignore predicate is reported with its top-level keys and the
field names of its first entry.

### Write order and failure

Everything is computed in memory first. Only after the catalogue, glossary and statline
resolution succeed are the snapshot and the raw folder written: the raw folder is deleted and
recreated, then filled. A required-table failure writes nothing, so `raw/` is untouched. A missing
named side table is only a report line.

### Raw folder lives with the tool

`tools/WarmindSnapshot/raw/` is outside `src/`, so it can't enter the Docker image or be mistaken
for app input. `data/` is reserved for real army lists.

## Risks / Trade-offs

- [~33 MB of JSON in git, plus a delta per refresh] → text compresses well, and refreshes are
  deliberate and infrequent. Revisit if history size becomes a problem.
- [A Warmind redeploy rewrites many lines, for example every `generatedAt`] → that's the honest diff;
  the refresh report summarises it.
- [Named predicates drift as Warmind evolves] → a predicate that stops matching is a report line,
  not a failure, and its files disappear from the diff.
- [Downloading every referenced chunk could pull in a large unrelated one] → costs time only; the
  shape search ignores tables it doesn't recognise.

## Migration Plan

The final task runs a live refresh, reviews the report, runs the full test suite and commits the
updated snapshot and the first raw capture on their own, after the tool change. Rollback is a git
revert of either commit.
