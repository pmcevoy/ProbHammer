# CLAUDE.md — wh40k-army-enricher

## Documentation Maintenance

After every implementation change — feature, bug fix, or design decision — update the relevant file in `.claude/`. Keep this root file lean: it describes intent and architecture, not implementation detail.

---

## Project Purpose

A live-game tool for use on a phone or tablet at the Warhammer 40K table. The end goal: paste
two army list exports (attacker and defender), enrich them against catalogue data, and use the
resulting page to select weapons and run instant Monte Carlo simulations for expected damage and
kills. Today's app implements the first half of this — paste a Warmind share link or code at
`/Import`, have it decoded and built against a checked-in Warmind catalogue snapshot, and view the
result at `/LivePlay`: a portrait-first reference view, one unit per screen, with live casualty
tracking, per user session. No attacker
+ defender two-roster flow or simulation wired up yet.

---

## Solution Structure

```
wh40k-army-enricher/
  ProbHammer.Web/        ASP.NET Core web application (Razor Pages + JS) — /Import and /LivePlay
  ProbHammer.Core/       Domain logic — the live 11e model (Domain/Catalogue, Domain/Roster,
                          Domain/Examples)
  ProbHammer.Tests/      xUnit test suite
  legacy/10e-pipeline/   Retired 10th-edition pipeline — excluded from compilation, kept only
                          for reference, including its own .claude/ docs (domain-model.md,
                          web-app.md, simulation-engine.md, bsdata-parsing.md, rules/combat-
                          rules.md)
```

- **Language:** C# 14, `net10.0`, nullable reference types enabled, implicit usings enabled
- **Key dependencies:** `xunit` + `FluentAssertions` + `Moq` (tests)
- **No third-party XML library** — use `System.Xml.Linq` (XDocument / LINQ to XML)

---

## Architecture Overview

`ProbHammer.Core` holds the live 11e domain model — `Domain/Catalogue` (Datasheet, Statline,
WeaponProfile, plus `Domain/Catalogue/Warmind` for the Warmind snapshot and `Domain/Catalogue/Rules`
for rule text), `Domain/Roster` (Unit, AttachedUnit, per-model-line remaining-count tracking),
`Domain/Import/Warmind` (share link/code decoding and `WarmindRosterMapper`), `Domain/Examples` (hand-authored fixture army, no longer
wired into `Web`, kept for future domain-model exploration). `ProbHammer.Web` serves two pages:
`/Import` (paste a share link or code, built and stored in ASP.NET Core Session) and `/LivePlay` (a
reference view over the current session's imported army, one unit per screen with an Army Sheet
overlay and one rule sheet for every rule and value explanation, with live casualty tracking —
browser `localStorage` plus a full-map POST that rebuilds and re-renders server-side from the
session's stored share code, no server-held roster state between requests). No simulation wiring
exists yet.

Full domain model detail: @.claude/domain-model-11e.md  
Implementation gotchas and defensive notes: @.claude/implementation-notes.md  
`/LivePlay` visual design tokens: @.claude/design-tokens.md  

`domain-model-11e.md` is now just the intro/status, namespace list, and an index — it was split
(2026-09-09) into topic files under `.claude/domain-model/` once it exceeded the 150k-character
auto-load limit. Each topic file is loaded on demand, by path, not by `@`-include:

- `.claude/domain-model/catalogue-context.md` — `Datasheet`/`Statline`/`WeaponProfile`/`Ability`
  shapes, `AbilityOrigin` classification, `DiceExpression`.
- `.claude/domain-model/characteristic-value-domain-model.md` — `CharacteristicValue`/
  `CharacteristicView` abstract hierarchies.
- `.claude/domain-model/characteristic-modification-kind.md` — the sign-and-clamp resolver for
  applying an `Improve`/`Worsen`/`Set` verb to a characteristic.
- `.claude/domain-model/warmind-catalogue-snapshot.md` — the checked-in Warmind 11e catalogue
  snapshot: layout, model-type → statline resolution and overrides, refresh procedure.
- `.claude/domain-model/warmind-roster-import.md` — the Warmind share link/code import: decoding,
  loadout and option-migration rules, squad leaders, attachments, Enhancements, invulnerable-save
  phrasings, glossary.
- `.claude/domain-model/rules-glossary-and-popovers.md` — `RuleGlossary`, `[BRACKET]` token
  resolution, `/LivePlay`'s rule sheet, the Army Header and Army Sheet.
- `.claude/domain-model/army-list-import-pipeline.md` — the import flow end to end: share input,
  link resolution, Detachment rule targets, session-backed storage.
- `.claude/domain-model/roster-context.md` — `Unit`/`AttachedUnit`/`ModelLine`/`ICombatUnit`,
  `AttachedUnitAggregator`'s aggregate view, `ArmyRoster`.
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

---

## Running Locally

```bash
docker compose up --build   # first run
docker compose up           # subsequent runs
# browse to http://localhost:8080/LivePlay
```

---

## Key Design Constraints

- **AP is stored as a negative integer** throughout (e.g. AP-2 → `-2`), matching the game value —
  see `WeaponProfile.Ap` and `.claude/implementation-notes.md`.
