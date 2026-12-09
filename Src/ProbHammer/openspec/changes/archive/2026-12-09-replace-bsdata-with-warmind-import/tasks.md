# Tasks

## 1. Snapshot refresh tool

- [x] 1.1 Create `tools/WarmindSnapshot` (console, `net10.0`, Acornima package) and its xUnit test project, add both to the solution; verify `dotnet build` of the solution succeeds
- [x] 1.2 Implement the static-literal walker (Acornima AST → `JsonNode`, skipping any non-static initializer) and the two shape predicates (11e catalogue, weapon-keyword glossary) with exactly-one-match enforcement; verify with tests against a small hand-written bundle fixture covering: correct shapes, renamed variables, a missing `composition` field, and two matching tables
- [x] 1.3 Implement normalization to the snapshot layout (`factions/<id>.json`, `weapon-keywords.json`, `manifest.json`; fixed property order, source order, indented) including `optionMigrations`; verify a test asserting two runs on the same fixture produce byte-identical files
- [x] 1.4 Implement model-type → statline resolution (normalization ladder plus `statline-overrides.json`), failing the refresh with faction/datasheet/model type for any unmatched case and leaving existing files untouched; verify with tests for the spec's Crusader Squad, Grimaldus, Scout Squad and unmatched scenarios
- [x] 1.5 Implement bundle download (`/builder/index.html` → `assets/index-*.js`) and `--bundle <file>`, and the refresh report against the previous manifest (changed factions; added/removed datasheets, Detachments, Enhancements); verify the report with a fixture test that changes one faction
- [x] 1.6 Run a real refresh, add overrides for any unmatched model types it reports, and commit `src/ProbHammer.Web/Warmind/`; verify all 28 factions are present and the Black Templars Crusader Squad, Assault Brethren and the weapon-keyword glossary match `.claude/warmind-catalogue-schema.md`
- [x] 1.7 Write `.claude/domain-model/warmind-catalogue-snapshot.md` (layout, refresh procedure, overrides, refresh cadence) and link it from `.claude/domain-model-11e.md` and `CLAUDE.md`
- [x] 1.8 Keep each datasheet's faction keywords (`cardFactionKeywords`) in the snapshot as `factionKeywords`, found missing in the 2.2 triage; verify with a normalizer test and a re-refresh
- [x] 1.9 Keep each option's `text` and `grantsAbility` in the snapshot, found missing while writing 3.2; verify with a normalizer test and a re-refresh
- [x] 1.10 Keep Warmind's `legends` flag on datasheets (written only when true), so the import can reject Legends units; verify with a normalizer test and a re-refresh

## 2. One-off BSData cross-check (before anything is deleted)

- [x] 2.1 Write a throwaway comparison (scratch console or explicit-only test; not kept) that loads both the BSData snapshot and the Warmind snapshot and matches datasheets by name per faction, then reports differences in statlines (M, T, Sv, W, Ld, OC, InSv), Feel No Pain, weapon profiles (A, BS/WS, S, AP, D, keywords), datasheet keywords and points; verify the report runs over every faction both sources have
- [x] 2.2 Triage the report: split expected differences (factions Warmind has updated since BSData's 2026-10-26 snapshot, deliberate rephrasing) from suspected errors on either side, and bring a summary to the user before continuing; record the agreed findings in `.claude/warmind-catalogue-schema.md`

## 3. Core: catalogue model, decoding and mapping

- [x] 3.1 Add `Domain/Catalogue/Warmind` snapshot DTOs and a `WarmindCatalogue` that loads a faction file on first use and caches it; verify with a test loading the checked-in Black Templars file
- [x] 3.2 Add a fast snapshot-invariant test over every checked-in faction: each model type's `statline` names an existing statline, and every option carries weapons, a granted ability or its own rule text; verify it passes on the committed snapshot
- [x] 3.3 Move `RuleGlossary`, `RuleDefinition`, `RuleTextTokenizer`, `RuleTextEmphasisRenderer` and `WeaponKeywordParser` to `Domain/Catalogue/Rules` (Rider move-to-namespace), and extract the characteristic-text parsing helpers from `BsdataDatasheetMapper` into a shared `CharacteristicText`; verify the full test suite still passes unchanged
- [x] 3.4 Add `WarmindShareInput.TryRecognize` and `WarmindShareCode.Decode` (512 KiB cap, edition and game-type checks) with `WarmindImportException`; verify with tests for every Share Input Recognition, Share Code Decoding and Only Standard Matched-Play Lists scenario, using `data/warmind-templars-multi-weapons-2026-12.wmr1` (captured from `/l/YV99UC46Y2`) as the real code
- [x] 3.5 Add `WarmindDatasheetFactory` (keywords plus faction keywords, abilities with Army Rule origin by name and "Invulnerable Save" excluded, statlines, every weapon profile, the invulnerable-save phrasing table); verify with tests for each Invulnerable Save From Statline And Ability scenario and the Combat Doctrines Army Rule scenario
- [x] 3.6 Add `WarmindRosterMapper` loadout assembly (fixed weapons, option groups with migrations and `options[0]` default, `inst`, collapsing identical loadouts into model lines, wargear-granted abilities); verify with tests for every Model Lines and Loadouts, Wargear-Granted Abilities and Per-Model Loadouts scenario
- [x] 3.7 Add attachments, Enhancements/upgrades (with `grants` and `grantsWeapon`), Detachments, allied-faction resolution, Legends rejection and army metadata (battle size, points from tier, wargear, Enhancement and upgrade points); verify with tests for those spec scenarios, including a Legends unit being reported and the December Templars list reporting 1550 of 2000 points and three Attached Units
- [x] 3.8 Add `WarmindRuleGlossaryBuilder`; verify with tests for the rules-glossary delta's scenarios (Sustained Hits 1, ANTI-VEHICLE 3+, a `[DEEP STRIKE]` reference, Faith-Fuelled Resolve)
- [x] 3.9 Re-home the Detachment Rule Keyword Target Resolution tests (from `army-roster-enrichment`) onto a Warmind-built roster with seeded classifications; verify they pass
- [x] 3.10 Write `.claude/domain-model/warmind-roster-import.md` (decode format, mapping rules, loadout pairing rule, invulnerable-save phrasing table, ignored fields) and link it from `.claude/domain-model-11e.md`

## 4. Web: import page, link resolution and session

- [x] 4.1 Add the `Warmind` configuration section and `WarmindListLinkClient` (typed `HttpClient`, 5 s timeout); verify with stub-handler tests for success, not found, timeout and malformed reply
- [x] 4.2 Add `WarmindArmyImport(ShareCode)` to `StoredArmyImport`, build it in `ArmyRosterProvider` (mapper plus snapshot glossary, then `DetachmentRuleInboundAbilityResolver`), and make `SessionArmyListStore.Load` return null for an unknown discriminator; verify with tests, including the old-format-session scenario
- [x] 4.3 Switch `/Import` to Warmind only (recognize, resolve link, build, save the code; new failure handling and messages; page copy asking for a share link or code; credit line for Warmind); verify with the army-list-import delta's scenarios as `ImportFlowTests`
- [x] 4.4 Add a test-only `WarmindListBuilder` that encodes compact lists against real snapshot datasheets, plus a `WebApplicationFactory` hook to substitute a seeded `AbilityClassificationCatalogue`; verify with one rendering test using both
- [x] 4.5 Port every `/LivePlay` rendering test that imports a list to Warmind lists, seeding classifications keyed to Warmind text wherever an effect is asserted; verify the ported suite passes
- [x] 4.6 Run the app, import `https://warmind.online/l/YV99UC46Y2` through a real link, and check `/LivePlay` at 667×315 and 375×539 with chrome-devtools: units, attachments, loadouts, Furious Assault and casualty tracking all work; verify by recording what was checked in the task notes
  - Checked 2026-12-09 with `dotnet run` and chrome-devtools: the real link `/l/YV99UC46Y2` resolved through Warmind and imported
    with no 404s; header "Templars November", Black Templars, Strike Force, 1550 / 2000 pts, Take and Hold; 8 combat
    units, the three Attached Units named as expected; Crusader Squad loadouts split (Initiate Chainsword 7, Power Fist 4,
    Neophytes 8); Sword Brethren `inst` loadouts as four lines; Furious Assault shown as an Enhancement (✦) on the other
    Sword Brethren Squad; weapon-keyword chips open glossary text; removing a Neophyte gave 7/8 and survived a reload.
    667×315 renders without overflow; at 375×539 `/LivePlay` shows its rotate prompt (landscape-only by design) and
    `/Import` fits. Seen: a two-mode weapon's loadout label lists both raw mode names (`➤ Plasma pistol - supercharge,
    ➤ Plasma pistol - standard`).
- [x] 4.7 Update `.claude/domain-model/army-list-import-pipeline.md` (or replace it) and `.claude/domain-model/rules-glossary-and-popovers.md` for the Warmind path

## 5. Remove BSData and the old pipelines

- [x] 5.1 Delete the GW-text pipeline (`ArmyListParser`, `ParsedArmyList`, `ArmyRosterEnricher`, `DetachmentNameResolver`, name resolution/suggestion) and its tests, using Rider safe-delete; verify the solution builds and tests pass
- [x] 5.2 Delete the BattleScribe/New Recruit pipeline and its tests; verify build and tests pass
- [x] 5.3 Delete `Domain/Catalogue/Bsdata/`, `ArmyRuleNameLookup`, the corpus scans and BSData fixtures, `src/ProbHammer.Web/BsData/`, its csproj exclusion and Dockerfile copy, and the BSData DI registrations; add the `Warmind/` Dockerfile copy; verify build, tests and `docker compose up --build` serve `/Import`
  - 2026-12-09: Docker Desktop was not running, so `docker compose up --build` is still to run. Instead: a Release
    `dotnet publish` (no `Warmind/` or `BsData/` in the output), the Dockerfile's `Warmind/` and `Data/` layers copied
    in by hand, run in Production on :8080: `/Import` served and a share code imported (8 units, 1550 / 2000 pts).
- [x] 5.4 Delete the BSData-era captures in `data/` (`gw-*.txt`, `nr-*.json`) once no test reads them; verify with a grep that nothing references them
- [x] 5.5 Delete the retired `.claude/domain-model/` topic files (`bsdata-json-ingestion.md`, `battlescribe-import-pipeline.md`, BSData-specific parts of the others) and update `CLAUDE.md`, `domain-model-11e.md` and `implementation-notes.md` (the BSData source-locations memory notes become historical); verify with a grep for `BSData`/`Bsdata` under `.claude/` and `CLAUDE.md`

## 6. Extractor

- [x] 6.1 Rewrite `CorpusWalker` and `CorpusVocabulary` to read the Warmind snapshot (source kinds per design), keeping `AbilityTextKey` hashing and the output format; verify with an Extractor test over the Black Templars file (Furious Assault tagged Enhancement, Inheritors of Sigismund's granted Fights First extracted)
- [x] 6.2 Run the Extractor over the full snapshot; verify it completes and reports per-kind counts, then commit the output so change 2 can start from it
  - 2026-12-09: 7,535 occurrences → 2,901 distinct texts (Datasheet ability 1,600, Enhancement 787, Detachment rule
    278, Optional grant 111, Army rule 96, raw shared rule 29). Only 13 match a previous text; the 4,299 BSData-era
    records stay in the file, as the Extractor merges rather than prunes.

## 7. Integration and archive preparation

- [x] 7.1 Run the whole test suite and `openspec validate replace-bsdata-with-warmind-import --strict`; verify both are clean
- [ ] 7.2 At archive: move the six removed-capability delta dirs aside, run `openspec archive`, delete those six main spec dirs by hand, move the deltas back into the archived change; update the `army-list-import` and `rules-glossary` main specs' Purpose text to stop naming BSData; grep `openspec/specs` and `.claude/` for the retired capability names and fix stale references
