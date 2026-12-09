# Design

## Context

See proposal.md for why. Warmind's formats are documented in `.claude/warmind-catalogue-schema.md`;
this design relies on its findings rather than restating them. Relevant current state:

- `ArmyRosterProvider.Build(StoredArmyImport)` already switches on a format-discriminated session
  record (`TextArmyImport`, `BattleScribeArmyImport`) and runs
  `DetachmentRuleInboundAbilityResolver.Apply` after any pipeline. A Warmind variant slots in the
  same way, and the BattleScribe pipeline (`BattleScribeRosterMapper`) is the working precedent for
  synthesizing `Datasheet`/`ModelLine`s directly from a source rather than from BSData.
- Everything downstream of `ArmyRoster` (`AttachedUnitAggregator`, the effect resolvers,
  `/LivePlay` rendering) is format-neutral and does not change.
- `Domain/Catalogue/Bsdata/` mixes BSData-specific loading (`BsdataClosure*`, `BsdataDatasheetMapper`,
  `BsdataNameResolver`, `BsdataCatalogueCache`) with format-neutral rule-text code (`RuleGlossary`,
  `RuleTextTokenizer`, `RuleTextEmphasisRenderer`, `WeaponKeywordParser`) used by `/LivePlay`.
- The AbilityPipeline Extractor walks the corpus through `BsdataClosureResolver` and
  `BsdataDatasheetMapper`, so it stops building once those are deleted.

## Goals / Non-Goals

**Goals:**
- One import path: Warmind link or code → `ArmyRoster`, with `/LivePlay` unchanged.
- A snapshot the app can trust without defensive checks at import time: shape problems and
  model-type/statline mismatches are caught at refresh, not at the table.
- The whole repo still builds and tests pass after the removal, Extractor included.

**Non-Goals:**
- Unit nicknames (`nk`), keyword choices (`kc`), character upgrades (`ch`), per-model names (`mn`),
  battle-ready/open-play flags: decoded and ignored. Nicknames can follow later as a display nicety.
- Validating list legality or points. Warmind does that; ProbHammer reads what was saved.
- Legends units (880 of 2,237 snapshot datasheets). The snapshot keeps Warmind's `legends` flag and
  the import rejects them by name. Their profiles are often pre-codex (Big Gunz' Zzap gun has
  Strength 2D6), and supporting them would mean handling shapes no current datasheet has.
- Stratagems in `/LivePlay` or in the classification corpus. The snapshot keeps them because they
  are part of a Detachment, but nothing consumes them yet.

## Decisions

### Snapshot layout: one indented JSON file per faction, plus a glossary and a manifest
`src/ProbHammer.Web/Warmind/` holds `factions/<faction-id>.json`, `weapon-keywords.json` and
`manifest.json` (source bundle name and hash, refresh time, each faction's `generatedAt`). Files are
indented with a fixed property order, written in source order, so a refresh is a reviewable git
diff and the refresh report can diff against the previous manifest.
- *Alternative:* one file (≈10 MB). Rejected because diffs are unreadable and the app would load
  every faction to serve one.
- The app loads a faction file on first use and caches it, as `BsdataCatalogueCache` did. The
  Dockerfile copies `Warmind/` in place of `BsData/`.
- The snapshot keeps Warmind's field names where it can (`a`, `skill`, `s`, `ap`, `d`), so that
  checking it against the bundle stays mechanical. The C# DTOs map them to readable property names.

### Refresh tool: `tools/WarmindSnapshot`, Acornima, shape matching over static literals
A console project with `refresh [--bundle <file>]`. Without `--bundle` it downloads
`/builder/index.html`, reads the `assets/index-*.js` name and downloads the bundle into a temp
folder. It parses the bundle with Acornima and visits every variable declarator whose initializer
is a *static* literal tree: objects, arrays, strings, numbers, `!0`/`!1`, unary minus and
expression-free template literals. Each one is converted to a `JsonNode`. Anything else (calls,
spreads, identifiers, functions, computed keys) is skipped, so no bundle code ever runs.
Two shape predicates select the inputs, and each must match exactly once:
- **Catalogue:** an array whose elements all have `id`, `edition`, `units[]`, `armyRules[]` and
  `detachments[]`; only `edition == "11e"` elements are kept.
- **Weapon-keyword glossary:** an object whose values all have `title`, `kind` (`weapon` or
  `keyword`) and `text`.

`--bundle` makes the tool testable offline. Tests run it against a small hand-written bundle
fixture: correct shapes, renamed variables, a missing field, and two matching tables.
- *Alternative:* Node + acorn (proven in the investigation). Rejected by user decision: it would add
  a second toolchain.
- *Alternative:* regex extraction. Rejected because minified literals contain nested quotes,
  template strings and escapes.

### Model type → statline resolved at refresh, with an override file
The refresh resolves each `composition.models[].name` to a statline label using the spec's
normalization ladder, and writes it into the snapshot as `statline` on each model type. Unmatched
cases fail the refresh unless `tools/WarmindSnapshot/statline-overrides.json` names them
(`faction/datasheet/model type → statline label`). The import never guesses.
- *Alternative:* resolve at import. Rejected because a mismatch would then surface mid-game, and
  only for lists that hit it.

### Share link resolution in Web, decoding in Core
- `Core/Domain/Import/Warmind/WarmindShareInput.TryRecognize(text)` returns a link code or a share
  code. Its regexes are ported from Warmind's own `R2e` recognizer.
- `WarmindShareCode.Decode(code)` → `WarmindListDto`: base64 → `DeflateStream` (raw deflate) →
  UTF-8 JSON. The decompressed size is capped at 512 KiB, matching Warmind's own cap.
- `Web/Services/WarmindListLinkClient` is a typed `HttpClient` that POSTs `{"p_code": code}` to the
  configured URL with the anon key as `apikey` and `Bearer`, a 5 s timeout, and parses a JSON
  string reply. Missing or empty data means "not found". The URL and key live in
  `appsettings.json` under `Warmind`. The key is Warmind's public anon key, shipped to every
  browser, so it is configuration, not a secret.
- Recognition and decoding sit in Core, so they are unit-testable with no network; only the HTTP
  call is in Web.

### Session stores the share code
`WarmindArmyImport(string ShareCode)` is registered as `[JsonDerivedType(..., "warmind")]`, and a
link is stored as the code it resolved to. The code is about 1 KB, and decoding it on every request
costs microseconds. `TextArmyImport`/`BattleScribeArmyImport` are deleted.
`SessionArmyListStore.Load` catches the `JsonException` and `NotSupportedException` that an
unknown discriminator raises and returns `null`, which gives "treated as having no list".

### Mapper: `WarmindRosterMapper.Map(WarmindListDto, WarmindCatalogue) → ArmyRoster`
Per decoded unit:
1. **Datasheet.** Look up the id in `af ?? f`; a Legends datasheet fails the import. Build a `Datasheet` per unit with
   `WarmindDatasheetFactory`: keywords; abilities, with "Invulnerable Save" removed and Army Rule
   origin by name against the faction's `armyRules`; statlines; and every weapon profile from
   `weapons`, `fixedWeapons`, options and any granted Enhancement weapon. Characteristic text goes
   through the same parsers the BSData mapper used (`DiceExpression.Parse`; the threshold,
   measurement and int helpers move out of `BsdataDatasheetMapper` into a shared
   `CharacteristicText` helper). Keywords are joined with `", "` into `KeywordsText`, the
   established single vocabulary. `Datasheet.Keywords` is the datasheet's `keywords` plus its
   `factionKeywords` (Warmind's `cardFactionKeywords`), so keyword targets such as ADEPTUS ASTARTES
   still match.
2. **Loadouts.**
   - Each model type with count > 0 gets per-model option lists. Recorded `inst` entries are used
     verbatim.
   - Otherwise, each option recorded under `weapons` is assigned to models in order, group by
     group, using its own group (looked up by option name after `optionMigrations`).
   - A `one` group's unassigned models take `options[0]`.
   - A model's weapons are `fixedWeapons` plus its options' weapons.
   - Identical weapon multisets collapse into one `ModelLine(count, statline, weapons)`.
   - Wargear abilities: a chosen option's `grantsAbility` names become `OptionalGrant` abilities,
     taking the datasheet ability's text when one has that name and the option's `text` otherwise.
     An option with no weapons and no `grantsAbility` but with `text` (Rampart Crest, Shield
     drone) becomes an ability named after the option. Datasheet abilities named by any option's
     `grantsAbility` are withheld unless chosen, so an unchosen storm shield shows nothing. Options
     with weapons and text but no `grantsAbility` carry only loadout instructions ("Swap this
     model's…") and add nothing. Effects of these abilities (a storm shield's 4+) come from the
     classification layer, like any other ability.
   The in-order pairing across two partially-filled groups is the one place this rule is
   arbitrary. Warmind records `inst` exactly when pairings vary, and wrong pairings are the
   player's to fix in Warmind.
3. **Attachments.** `at` is an index into `u`. Group Leaders by Bodyguard index and build
   `AttachedUnit`s as `BattleScribeRosterMapper.BuildUnits` does.
4. **Enhancement / upgrade.** `en` (in `ed` when present) or `ug` is looked up in the selected
   Detachments' `enhancements` and `upgrades`. It becomes an Enhancement-origin ability on the
   bearer, plus `grants[]` as abilities and `grantsWeapon[]` as weapons. For a multi-model bearer,
   granted weapons go to the model line of the model type listed first.
5. **Invulnerable save.** Statline `InvSv`, else the ability-phrasing table from the spec. The
   exact phrasings are anchored regexes with the value captured. A ranged-only value uses the
   existing melee/ranged `InvulnerableSave` shape, and anything else uses the existing `Caveated`
   value, so the existing Build-time single resolution attempt still applies.

Army metadata:
- Faction is `[faction.name]`.
- Battle size comes from `l`: ≤1000 Incursion, ≤2000 Strike Force, otherwise Onslaught.
- `ForceDisposition` is `di`.
- Points are Σ(`pricing[t].points` + `w` + `ep` + `up`).

Unknown ids, options, Detachments and Enhancements throw `WarmindImportException` with the
spec's messages.

### Glossary: built per roster from the snapshot
`WarmindRuleGlossaryBuilder.Build(faction, selectedDetachments, weaponKeywords)` produces
`RuleDefinition`s:
- weapon keywords: `Name` is the title with `{…}` placeholders and a dangling hyphen or space
  removed ("Anti-{KW} {Y}" → "Anti"), and `Alias` is the glossary key;
- the faction's army rules and the selected Detachments' rules;
- each distinct datasheet ability name in the faction, first text wins.

Army and Detachment rules are added first, so they win. `RuleGlossary.BuildFrom` and the existing
normalization pipeline are reused unchanged.

### Format-neutral rule-text code moves to `Domain/Catalogue/Rules`
`RuleGlossary`, `RuleDefinition`, `RuleTextTokenizer`, `RuleTextEmphasisRenderer` and
`WeaponKeywordParser` move with Rider's move-to-namespace refactoring, without behavior changes.
Then `Domain/Catalogue/Bsdata/` is deleted whole. Rider safe-delete confirms nothing outside the
removal set still references a type before it goes.

### Extractor reads the snapshot
`CorpusWalker` is rewritten to iterate the snapshot's factions. Source kinds:
- Datasheet ability, from `abilities`;
- Army rule;
- Detachment rule;
- Enhancement, from `enhancements` and `upgrades` text;
- Granted ability, from `grants`;
- Raw shared rule, from the weapon-keyword glossary.

Core rule has no separate source in Warmind (core abilities are inline datasheet abilities), so it
yields no records. `CorpusVocabulary` collects weapon keywords, ability names, weapon names and unit
keywords from the snapshot. Hashing (`AbilityTextKey`) and the output format are unchanged.

### Tests
- Delete every BSData-, GW-text- and BattleScribe-specific test and fixture, and the corpus scans.
- **Real data:** `data/warmind-templars-multi-weapons-2026-12.wmr1` is the share code captured
  from `/l/YV99UC46Y2`. End-to-end tests post it to `/Import` (a code, so no network) and assert
  the spec's December Templars scenarios against the checked-in snapshot.
- **Synthetic lists:** a test-only `WarmindListBuilder` builds and encodes compact lists against
  real snapshot datasheets, replacing the old real-export fixtures for the rendering tests (FNP,
  InSv, attacks contribution, keyword chips, conditions…).
- **Effects:** rendering tests that need classified effects replace the
  `AbilityClassificationCatalogue` singleton in `WebApplicationFactory` with
  `AbilityClassificationCatalogue.FromRecords(...)`, keyed by the Warmind ability texts they use.
- **Link client:** tested with a stub `HttpMessageHandler` for success, not found, timeout and a
  malformed reply.
- **Snapshot invariants:** a fast test over the checked-in snapshot checks that every model type
  has a `statline` naming an existing statline, and that every option's weapons exist.

## Risks / Trade-offs

- **[Warmind changes its bundle shape or share format]** → Refresh fails loudly and leaves the
  snapshot as it was. Import of an unexpected decoded shape fails with a clear message. The app
  keeps working on the last snapshot.
- **[Warmind's `list_link` endpoint changes or disappears]** → Pasting the `WMR1` share code
  needs no network and stays as the fallback; the unreachable-link message says so.
- **[Rephrased text is wrong or ambiguous]** → Warmind is the source of truth by user decision;
  the classification layer (change 2) is where interpretation lives.
- **[No classified effects until change 2]** → Accepted by user decision; tests keep the effect
  logic covered with seeded classifications.
- **[In-order pairing across partially-filled groups]** → Documented above; Warmind records `inst`
  for varied pairings, and the player corrects lists in Warmind.
- **[Faction no longer shows parent codex]** → "Black Templars" instead of "Space Marines - Black
  Templars" in the header; spec updated (roster-model Sub-faction army).
- **[Large deletion]** → Done in task order: add the Warmind path, switch `/Import` over, then
  delete, building and testing after each group.

## Migration Plan

1. Add the snapshot tool, run a refresh and commit the snapshot.
2. Add the Core import, glossary and Web wiring next to the old paths, then switch `/Import` to
   Warmind only.
3. Delete the BSData code, the two old pipelines, `BsData/`, the Dockerfile copy and their tests.
4. Repoint the Extractor.

Rollback is a revert on `ftr/warmind`; main is unaffected. Existing sessions holding old-format
imports fall back to "no list" and the user re-imports.
