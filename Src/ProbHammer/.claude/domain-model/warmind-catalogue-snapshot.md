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
- `manifest.json`: source bundle name and SHA-256, `refreshedAt`, and each faction's
  `generatedAt`. `refreshedAt` only changes when the bundle hash does.

Warmind's field names are kept (`a`, `skill`, `s`, `ap`, `d`), so the snapshot can be checked against
the bundle by eye. Values stay as Warmind's strings (`"-2"`, `"D6+2"`). Files are indented with LF
line endings and keep source order, so a refresh is a readable git diff and rerunning on the same
bundle writes identical bytes.

Legends datasheets carry `"legends": true` (the key is absent otherwise). ProbHammer does not import
them; `WarmindDatasheet.Legends` lets the import reject them by name.

Deliberately left out: rule timing, effect specs, `modelMigrations`, `legacyIds`,
`enhancementMigrations`, and the `multi`/`optional` weapon-group semantics. Add them to `SnapshotNormalizer` if a consumer needs them.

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
dotnet run --project tools/WarmindSnapshot/WarmindSnapshot -- refresh --bundle <index-*.js>
```

Without `--bundle` the tool reads `https://warmind.online/builder/index.html`, finds the
`assets/index-*.js` name and downloads it. It parses the bundle with Acornima, converts only static
literal initializers to JSON (no bundle code runs), and picks the 11e catalogue and the
weapon-keyword glossary by shape. Each must match exactly once. On any failure (missing table, two
candidates, a missing field, an unmatched model type) nothing is written.

On success it prints a report against the previous manifest: factions whose `generatedAt` changed,
and datasheets, Detachments and Enhancements added or removed per faction. "No changes." means the
bundle's catalogue is unchanged.

After a refresh: add overrides for any unmatched model types and rerun, review the git diff, run
the test suite, then commit `src/ProbHammer.Web/Warmind/` and the overrides file together.

## Cadence

Manual only, after a codex or dataslate Warmind has picked up (check the report's changed
factions). Don't refresh before a game day without running the tests: a catalogue change can
rename an option or datasheet that a stored list refers to.
