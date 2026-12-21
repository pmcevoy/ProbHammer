# Tasks

## 1. Read every chunk

- [x] 1.1 Make the downloader collect every `/builder/assets/*.js` named by a module `<script>` or a `<link rel="modulepreload">`, and download each; verify with a test on a page snippet naming `index-<hash>.js` and `data-11e-<hash>.js` (replacing the single-name `InlineData` test)
- [x] 1.2 Parse each chunk on its own and search the union of their static tables for the catalogue and glossary; verify with a `BundleTables` test where the two tables come from separate sources, and that two matching catalogues across chunks still fail as ambiguous
- [x] 1.3 Let `--bundle` repeat and pass every file through; verify by downloading the current builder chunks to a scratch folder and running the tool offline on them into a scratch copy of the snapshot, which succeeds
- [x] 1.4 Replace the manifest's `bundle`/`bundleSha256` with a name-sorted `chunks` list of name and SHA-256, keeping `refreshedAt` unchanged when the list is identical; verify with updated `SnapshotNormalizerTests` manifest tests and that `WarmindCatalogue` tests still pass
- [x] 1.5 Update `.claude/domain-model/warmind-catalogue-snapshot.md` "Refreshing" and the manifest description for chunk discovery and the `chunks` list; verify the documented commands run as written

## 2. Raw capture

- [x] 2.1 Inspect each faction-keyed table in the chunks downloaded for 1.3 and fix its name, file layout and shape predicate as listed in design.md, including the Crucible ignore predicate and the units/Enhancements split of CP gains; record the final name list in design.md
- [x] 2.2 Write the raw catalogue: the 11e entries of the catalogue table, verbatim, one indented file per faction under `raw/catalogue/`; verify with a fixture test that a field the normalizer drops (an ability's `simFx`) is present in the raw file
- [x] 2.3 Write each named side table found by its predicate, split per faction where design.md says so; verify with fixture tests that a table is written to the same file whichever source holds it, and that identical duplicate tables collapse to one
- [x] 2.4 Compute everything before writing, then clear and rewrite `raw/` only after the required tables and statline resolution succeed; verify with tests that a removed side table's files are gone after a refresh, that a failed refresh leaves `raw/` byte-identical, and that two runs on the same bundle give byte-identical raw files
- [x] 2.5 Report each named side table not found and carry on; verify with a test where the rule-timing table is absent: the refresh succeeds, the snapshot and other raw tables are written, and the report names it
- [x] 2.6 Report every unclaimed faction-keyed table (direct or under `"11e"`) with its top-level keys and first entry's field names, skipping claimed and ignored ones; verify with a fixture test for a new table and one for the Crucible table not being listed
- [x] 2.7 Document the raw capture (purpose, layout, the named tables, clear-and-rewrite, report lines) in `.claude/domain-model/warmind-catalogue-snapshot.md`; verify it matches the folder the offline run from 1.3 writes

## 3. Live refresh

- [x] 3.1 Run the refresh against the live site; verify it succeeds, the report lists no unclaimed tables and no missing named tables (or each is explained and resolved), and `raw/` holds the layout in design.md
- [x] 3.2 Run the full test suite on the refreshed snapshot and fix or explain each failure; verify all tests pass
- [ ] 3.3 Review the refresh report and git diff with the user, then commit the snapshot and `raw/` on their own, after the tool commit; verify `git status` is clean and the commit holds only `src/ProbHammer.Web/Warmind/` and `tools/WarmindSnapshot/raw/`
- [x] 3.4 Delete the vnext-ideas entry "Warmind refresh tool needs the new `/app` bundle"; verify it no longer appears in `.claude/vnext-ideas.md`
