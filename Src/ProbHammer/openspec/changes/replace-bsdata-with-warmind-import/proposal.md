# Proposal

## Why

BSData's upstream and New Recruit went offline on 2026-12-07, so the bundled BSData snapshot is
frozen and will fall further behind every codex and dataslate. Warmind (warmind.online), a fan-made
11e listbuilder that is still online, carries a current, complete catalogue in rephrased text, and a
share link that encodes the list's choices exactly, per-model loadouts included. Lists can be built
and corrected in Warmind; ProbHammer only needs to read them. Investigation findings:
`.claude/warmind-catalogue-schema.md`.

## What Changes

- **New: Warmind share-link import.** `/Import` accepts a Warmind share link (`warmind.online/l/<CODE>`)
  or a pasted share code (`WMR1…`). The server resolves a link through Warmind's public `list_link`
  call, decodes the compact roster, and stores the share code in the session. Every `/LivePlay`
  request decodes it again and rebuilds the `ArmyRoster` against the catalogue snapshot.
- **New: Warmind catalogue snapshot and refresh tool.** A `tools/` console project downloads Warmind's
  current bundle and parses it with Acornima. It locates the 11e catalogue tables by shape, not by
  minified name, and writes a checked-in, normalized snapshot containing datasheets, army rules,
  Detachments (rules, Stratagems, Enhancements) and the weapon-keyword glossary. The tool resolves
  each composition model type to its statline at refresh time and fails loudly on anything it cannot
  map. Refreshes are manual, only after a dataslate or codex, and the tool reports which factions
  changed.
- **Changed: rules glossary source.** Popover rule text comes from Warmind's weapon-keyword glossary,
  army rules, Detachment rules and the datasheets' own core-ability text, not from BSData
  `sharedRules`/`rules`.
- **Changed: ability-corpus extraction source.** The AbilityPipeline Extractor reads the Warmind
  snapshot instead of BSData. This is moved into this change from the follow-up because deleting
  BSData would otherwise break the Extractor's build. It is deterministic code only: no
  classification run.
- **BREAKING: BSData and both existing import paths removed.** The GW-app text pipeline
  (`ArmyListParser`, `ArmyRosterEnricher`, name resolution/suggestion, Detachment name resolution),
  the BattleScribe/New Recruit JSON pipeline, the BSData loader/mapper/closure/cache, the curated
  army-rule name tables, the BSData corpus scans, and the bundled `src/ProbHammer.Web/BsData/`
  snapshot (48 MB) are deleted. A session holding a list stored by a removed pipeline is treated
  as having no list.
- **Accepted gap until the follow-up change.** Warmind's ability text matches none of the existing
  hash-keyed classifications, so until the follow-up reclassification run, `/LivePlay` shows no
  classified effects for any list (no amber tiles, granted keywords, condition controls or inbound
  Detachment-rule abilities). The effect logic itself stays covered: effect-rendering tests are
  rebuilt on synthetic Warmind fixtures with hand-seeded classifications.

Non-goals: using Warmind's own rule-timing tags or effect specs; adopting Detachment rules'
structured `appliesTo` targets; any list-editing UI; Crusade, Combat Patrol, Kill Team or 10e data;
the LLM reclassification run (follow-up change).

## Capabilities

### New Capabilities
- `warmind-catalogue-snapshot`: extracting, normalizing, validating and refreshing the checked-in
  Warmind 11e catalogue snapshot, including model-type-to-statline resolution and the refresh
  report.
- `warmind-roster-import`: recognizing a Warmind share link or code, resolving and decoding it, and
  building an `ArmyRoster` from the decoded roster and the catalogue snapshot (datasheets, model
  lines and loadouts, attachments, warlord, Enhancements, Detachments, army-rule origin).

### Modified Capabilities
- `army-list-import`: submission accepts only a Warmind share link or code, failures include
  Warmind resolution/decoding/catalogue-mismatch diagnostics, and the session stores the decoded
  Warmind roster.
- `rules-glossary`: rule text comes from the Warmind snapshot; the BSData `sharedRules`/`rules`
  extraction requirements are replaced. Lookup normalization, bracket-token extraction and
  resolution are unchanged.
- `ability-corpus-extraction`: the corpus is the Warmind snapshot; the "reuse BSData
  closure-resolution logic" requirement is replaced.
- `roster-model`: gains Detachment Rule Keyword Target Resolution, moved unchanged in behaviour
  from the removed `army-roster-enrichment`. The Faction of a sub-faction army becomes the
  snapshot's own faction name ("Black Templars") instead of parent plus sub-faction.
- `statline-flag-rules`: Target-Scoped Application's cross-reference follows that move.
- `ability-classification-pipeline`: collect-time vocabulary resolution uses the snapshot's
  vocabulary instead of BSData's.

### Removed Capabilities
Every requirement of these specs is removed. Per the archive CLI's limitation on emptying a spec,
their spec directories are deleted by hand at archive time.
- `army-list-parsing`
- `army-roster-enrichment`
- `battlescribe-roster-import`
- `catalogue-json-ingestion`
- `bsdata-corpus-scan`
- `army-rule-name-lookup`

## Impact

- **Core:** new `Domain/Catalogue/Warmind/` (snapshot DTOs and loader) and `Domain/Import/Warmind/`
  (share-code decoding, roster DTOs, mapper). The format-neutral pieces now under
  `Domain/Catalogue/Bsdata/` (`RuleGlossary`, `RuleTextTokenizer`, `RuleTextEmphasisRenderer`,
  `WeaponKeywordParser`) move to `Domain/Catalogue/Rules/`. `Domain/Catalogue/Bsdata/`,
  `Domain/Import/ArmyListParser*`, `Domain/Import/BattleScribe/`, `ArmyRosterEnricher`,
  `DetachmentNameResolver` and `ArmyRuleNameLookup` are deleted.
- **Web:** `/Import` page and model, `ArmyRosterProvider`, session `StoredArmyImport` variants, DI
  registrations, an outbound `HttpClient` for share-link resolution (Warmind's public anon key and
  endpoint in configuration), the Dockerfile's `BsData` copy replaced by the snapshot.
- **Tools:** new `tools/WarmindSnapshot/` (refresh tool, Acornima dependency);
  `tools/AbilityPipeline/Extractor` repointed at the snapshot.
- **Tests:** about 71 of 113 test files depend on BSData or the old pipelines. BSData-specific
  tests are deleted, and rendering and effect tests are rebuilt on Warmind fixtures.
- **Data:** `data/` gains the decoded Warmind captures of the December Templars list. The
  BSData-era captures (`gw-*.txt`, `nr-*.json`) are deleted along with their pipelines.
  `src/ProbHammer.Web/Data/ability-classifications.json` stays in place, unused by Warmind text
  until the follow-up.
- **Deployment:** Cloud Run needs outbound HTTPS to `icbosqpjxqwlphurlwde.supabase.co`, used only
  when resolving a link (a pasted code needs no network).
- **Docs:** `.claude/domain-model/` topic files for the removed pipelines are replaced by Warmind
  ones; `CLAUDE.md` and `domain-model-11e.md` updated.
