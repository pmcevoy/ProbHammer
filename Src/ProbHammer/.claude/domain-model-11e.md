# Domain Model — 11th Edition (Attached Units)

Full requirements: `openspec/changes/attached-unit-domain-model/`. This file summarizes the shape
that landed in code.

**Status:** implemented and tested (`src/ProbHammer.Core/Domain/`). `ProbHammer.Web`/`/LivePlay` is
fully wired: a pasted Warmind share link or code is decoded (`Domain/Import/Warmind/`), built against
the checked-in Warmind snapshot (`Domain/Catalogue/Warmind/`), and rendered. `Examples/` fixture
data is unreferenced by `Web` but kept in-tree for future domain-model exploration. The earlier
GW-app text and BattleScribe/BSData pipelines were removed by `replace-bsdata-with-warmind-import`.

---

## Namespaces

- `ProbHammer.Core.Domain.Catalogue` — reference/rules data (Catalogue context)
- `ProbHammer.Core.Domain.Roster` — army-list composition and live game state (Roster context)

---

## Topic Files

This file used to hold every subsystem inline; it exceeded the 150k-character auto-load limit and
was split (2026-09-09, mechanical reorg only) into topic files under `.claude/domain-model/`. Each
is loaded on demand — reference by path, not by `@`-include, the same convention this project
already uses for the archived 10e docs.

- `.claude/domain-model/catalogue-context.md` — `Datasheet`/`Statline`/`WeaponProfile`/`Ability`
  shapes, `AbilityOrigin` classification, `DiceExpression`.
- `.claude/domain-model/characteristic-value-domain-model.md` — `CharacteristicValue`/
  `CharacteristicView` abstract hierarchies (unconsumed except `InvulnerableSaveCharacteristicView`).
- `.claude/domain-model/characteristic-modification-kind.md` — the `RollThreshold`/
  `ArmourPenetration`/`Plain` sign-and-clamp resolver for applying an `Improve`/`Worsen`/`Set`
  verb to a characteristic.
- `.claude/domain-model/warmind-catalogue-snapshot.md` — the checked-in Warmind 11e catalogue
  snapshot: layout, model-type → statline resolution and overrides, refresh procedure.
- `.claude/domain-model/warmind-roster-import.md` — the Warmind share link/code import: decoding,
  loadout and option-migration rules, squad leaders, attachments, Enhancements, invulnerable-save
  phrasings, glossary.
- `.claude/domain-model/rules-glossary-and-popovers.md` — `RuleGlossary`, `[BRACKET]` token
  resolution, `/LivePlay`'s rule sheet, and the Army Header and Army Sheet.
- `.claude/domain-model/army-list-import-pipeline.md` — the import flow end to end: share input,
  link resolution, Detachment rule targets, session-backed storage.
- `.claude/domain-model/roster-context.md` — `Unit`/`AttachedUnit`/`ModelLine`/`ICombatUnit`,
  `AttachedUnitAggregator`'s aggregate view, and `ArmyRoster`.
- `.claude/domain-model/statline-flag-rules.md` — how an ability's classification derives a
  flagged, per-unit Statline value at roster-Build time.
- `.claude/domain-model/ability-classification-catalogue.md` — the runtime catalogue of LLM
  ability classifications: hash key, file/export, the unconditional-effect rule, its consumers.
- `.claude/domain-model/invulnerable-save-effect-resolution.md` — resolving a classified
  `InvulnerableSaveCharacteristicEffect` into a real `InvulnerableSaveCharacteristicView`.
- `.claude/domain-model/phase-turn-tracker.md` — the player-set phase/turn control and the
  section-relevance table driving which unit-block sections render open.
- `.claude/domain-model/deliberate-omissions.md` — what this app permanently does not model, and
  why.

Archived 10e docs, kept only as reference material, not auto-loaded:
`legacy/10e-pipeline/.claude/domain-model.md`, `web-app.md`, `simulation-engine.md`,
`bsdata-parsing.md`, `rules/combat-rules.md`, `design-tokens.md`,
`implementation-notes.md`.
