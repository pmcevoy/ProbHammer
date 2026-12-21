# Warmind Catalogue Snapshot

Full requirements: `openspec/specs/warmind-catalogue-snapshot/` (added by
`replace-bsdata-with-warmind-import`). Warmind's bundle and share format are described in
`.claude/warmind-catalogue-schema.md`; this file covers what ProbHammer keeps and how to refresh it.

The snapshot is the app's only source of datasheets, rules and the weapon-keyword glossary. The app
never contacts Warmind for catalogue data; only a share link's resolution goes over the network.

## Layout

`src/ProbHammer.Web/Warmind/`:

- `factions/<faction-id>.json`: one 11e faction each (28 today). Fields kept, in this order:
  - faction: `id, name, version, generatedAt, armyRules[], detachments[], units[]`;
  - Detachment: `name, rules[], stratagems[], enhancements[], upgrades[]`. Stratagems keep `name,
    cost, turn, when, effect` plus optional `target, category`; Enhancements and upgrades keep
    `name, points, text, restrictedTo` plus optional `grants[]`, `grantsWeapon[]`;
  - datasheet: `id, name, role, keywords, factionKeywords, statlines[], weapons[], abilities[],
    composition, pricing[], attachTo`. `factionKeywords` is Warmind's `cardFactionKeywords`
    ("Adeptus Astartes", "Black Templars"), kept apart from `keywords` in the bundle; empty on
    the four Chaos Knights Titans, where Warmind has none;
  - `composition.models[]`: `name, statline, min?, max?, fixedWeapons[], weaponGroups[]`, where
    `statline` is the resolved statline label (see below). Each option keeps `name, count?,
    weapons[]` plus optional `text` and `grantsAbility[]`, which carry wargear rules such as a
    storm shield's;
  - `composition.optionMigrations[]`: `from, to`, optional `model`, `fromModel`.
- `weapon-keywords.json`: the glossary, `{key: {title, kind, text}}`.
- `manifest.json`: `chunks[]` (each source chunk's `name` and `sha256`, sorted by name),
  `refreshedAt`, and each faction's `generatedAt`. `refreshedAt` only changes when the chunk list
  does. The app reads only `factions`.

Warmind's field names are kept (`a`, `skill`, `s`, `ap`, `d`), so the snapshot can be checked against
the bundle by eye. Values stay as Warmind's strings (`"-2"`, `"D6+2"`). Files are indented with LF
line endings and keep source order, so a refresh is a readable git diff and rerunning on the same
bundle writes identical bytes.

Legends datasheets carry `"legends": true` (the key is absent otherwise). ProbHammer does not import
them; `WarmindDatasheet.Legends` lets the import reject them by name.

Deliberately left out: rule timing, effect specs, `modelMigrations`, `legacyIds`,
`enhancementMigrations`, and the `multi`/`optional` weapon-group semantics. Add them to `SnapshotNormalizer` if a consumer needs them.
All of them are in the raw capture (below), so a consumer can study them there first.

## Raw capture

`tools/WarmindSnapshot/raw/` holds the bundle's 40K data verbatim, for studying fields the
snapshot drops (an ability's `simFx`, `leaderGrants`, `ownSave`, `useLimits`, `appliesTo`) and for
seeing what changed between downloads in git. The app never reads it, and it is outside `src/`,
so it is not in the Docker image.

```
catalogue/<faction>.json               the catalogue's 11e entries, each faction object whole
rule-timing/<faction>.json             phase/turn per rule: armyRules, detachments, units, enhancements
army-rule-effects.json                 structured army-rule effects
detachment-rule-effects/<faction>.json structured Detachment-rule effects
cp-gains/units.json                    unit CP gains, under "11e"
cp-gains/enhancements.json             Enhancement CP gains (en_ rule ids), under "11e"
points-changes.json                    was/now points, new and gone units and Detachments
config/<name>.json                     small faction-keyed maps: faction-keywords,
                                       parent-faction-keywords, faction-aliases, faction-codes,
                                       parent-faction, grand-alliance, detachment-army-keywords,
                                       detachment-allies, allied-units, allied-factions,
                                       detachment-unit-copy-limits, unit-name-groups
```

Each named table has its own shape predicate in `RawTables.cs`, found in any chunk. Files are the
table (or its faction slice) as found, indented with LF endings and source key order, so a rerun
on the same chunks writes identical bytes. Identical duplicate tables count as one; differing
matches for one predicate write nothing for that table and get a report line. The 10e Crucible of
Champions custom-character table (per-faction `archetypes`) is deliberately ignored.

Every successful refresh deletes the folder and rewrites it, so it mirrors exactly the current
bundle; a table Warmind drops disappears from the diff. A failed refresh writes nothing. A named
table that isn't found is only a report line; the catalogue and glossary stay required.

## Model type → statline

Each model type gets a `statline` at refresh time, so import never guesses. Resolution order:

1. an entry in `tools/WarmindSnapshot/statline-overrides.json`, keyed
   `faction-id/datasheet-id/model type`;
2. Warmind's own `statMatch` hint, when it names one of the datasheet's statlines;
3. a normalized exact match (case, `*`, apostrophe style and a trailing `s` ignored);
4. exactly one name containing the other;
5. the datasheet's only statline.

Anything left fails the refresh, listing each faction / datasheet / model type and the statline
labels available. Most overrides are Sergeant + Squad pairs, where the troopers take the
"... Squad" statline. Odd ones worth knowing: Rein and Raus' first model type is named
"Rein and Raus [Legends]" and maps to "Rein"; Kroot Farstalkers' three model types all map to
"Farstalkers & Kill-broker".

## Refreshing

```bash
dotnet run --project tools/WarmindSnapshot/WarmindSnapshot -- refresh
dotnet run --project tools/WarmindSnapshot/WarmindSnapshot -- refresh --bundle <index-*.js> --bundle <data-11e-*.js>
```

Without `--bundle` the tool reads `https://warmind.online/builder/index.html` and downloads every
`/builder/assets/*.js` the page names as a `<script type="module">` or a
`<link rel="modulepreload">`: today `index-*.js` (the app, and the weapon-keyword glossary) and
`data-11e-*.js` (the catalogue). The page's inline script that sends phone-sized touch clients to
`/app/` never runs in the tool. `--bundle` repeats for an offline run on saved chunks; their file
names stand in for chunk names in the manifest.

Each chunk is parsed on its own with Acornima, only static literal initializers are converted to
JSON (no bundle code runs), and the 11e catalogue and the glossary are picked by shape from all
chunks' tables together, so which chunk holds a table doesn't matter. Each must match exactly once
across all chunks. On any failure (missing table, two candidates, a missing field, an unmatched
model type) nothing is written.

On success it prints a report against the previous manifest: factions whose `generatedAt` changed,
and datasheets, Detachments and Enhancements added or removed per faction. "No changes." means the
bundle's catalogue is unchanged. Raw capture lines follow:

- `raw table not found: <path>`: a named table's predicate matched nothing;
- `raw table <path>: N different tables match its shape; none written`;
- `unclaimed faction-keyed table: keys ...; first entry: ...` (with `(under "11e")` when nested):
  a table keyed by 11e faction ids that no predicate claims and that isn't ignored. Give it a name
  and a predicate in `RawTables.cs`, or add it to the ignore predicate.

`--raw <dir>` writes the raw capture elsewhere (default `tools/WarmindSnapshot/raw`).

After a refresh: add overrides for any unmatched model types and rerun, review the git diff, run
the test suite, then commit `src/ProbHammer.Web/Warmind/`, `tools/WarmindSnapshot/raw/` and the
overrides file together.

## Cadence

Manual only, after a codex or dataslate Warmind has picked up (check the report's changed
factions). Don't refresh before a game day without running the tests: a catalogue change can
rename an option or datasheet that a stored list refers to.
