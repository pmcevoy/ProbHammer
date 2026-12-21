# Proposal

## Why

The Warmind snapshot refresh no longer works: Warmind split its desktop build, and the 11e catalogue
now ships in `/builder/assets/data-11e-<hash>.js` while the tool only downloads `index-*.js`, so a
live refresh fails with "Could not find the 11e datasheet catalogue". Separately, the normalizer
keeps only the fields the app reads today and drops rule data the upcoming ability reclassification
wants: Warmind's own structured effects (`simFx`, `leaderGrants`, `ownSave`, `useLimits`,
`appliesTo`, ...), its per-ability phase/turn table, and its CP-gain and points-change tables. None
of it is in version control, so its shape can't be studied and changes between downloads can't be
seen.

## What Changes

- The refresh reads every JS asset the `/builder/` page references (its module script and each
  `modulepreload` link) and locates the catalogue and glossary by shape across all of them.
  `--bundle` may be given more than once for an offline run.
- The manifest records each chunk's name and hash in place of the single `bundle` and
  `bundleSha256` fields.
- New raw capture in `tools/WarmindSnapshot/raw/`: the full 11e catalogue table verbatim, plus
  named 40K side tables from the bundle (rule timing, army-rule and Detachment-rule effects, CP
  gains, points changes, and small faction config maps), each found by its own shape predicate and
  written as indented JSON, split per faction where the table is keyed by faction. The folder is
  cleared and rewritten on every refresh, so it mirrors exactly the current bundle and git shows
  what changed.
- A named raw table that is not found is reported and the refresh continues; the catalogue and
  glossary stay required.
- The refresh report lists every faction-keyed table no predicate claims, so new Warmind tables
  surface. The 10e Crucible of Champions custom-character table is explicitly ignored.
- The normalized snapshot the app reads is unchanged in shape.
- A live refresh with the fixed tool is committed as the change's last step, updating the snapshot
  and creating the first raw capture.
- The vnext-ideas entry "Warmind refresh tool needs the new `/app` bundle" is removed.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `warmind-catalogue-snapshot`: tables are located across every chunk the builder page
  references; the refresh also writes a raw capture of the catalogue and named side tables; the
  report gains missing-raw-table and unclaimed-table lines; the manifest records every chunk.

## Impact

- `tools/WarmindSnapshot/` (downloader, table location, report, store, new raw writer, tests).
- New checked-in folder `tools/WarmindSnapshot/raw/` (~33 MB of indented JSON). Not read by the app
  and not part of the Docker image.
- `src/ProbHammer.Web/Warmind/` contents change with the final refresh (`manifest.json` fields, new
  datasheets, changed texts). The app reads only the manifest's `factions`, so the new chunk fields
  need no app change.
- `.claude/domain-model/warmind-catalogue-snapshot.md` and `.claude/vnext-ideas.md`.
