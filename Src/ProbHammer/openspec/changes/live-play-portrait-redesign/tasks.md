# Tasks

Live checks use chrome-devtools emulation at 375×539 (portrait) and 667×315 (landscape) against the
December Templars list (`data/warmind-templars-multi-weapons-2026-12.wmr1`), driving the
interaction and reading DOM state, not just screenshots.

## 1. Unit bar, paging and the phase tracker

- [x] 1.1 Add the sticky unit bar (name, "n of N", ‹ ›) and show one unit block at a time over the existing server-rendered blocks, with ‹/› inert at the ends; verify by rendering tests for the bar markup and a live check of paging, inert ends and state kept across paging ("Unit Paging" scenarios)
- [x] 1.2 Keep the current unit in the fragment (`#unit-n`, `replaceState`, unknown → first); verify live: reload lands on the same unit, back leaves the page, `#unit-12` shows the first unit
- [x] 1.3 Add swipe paging (clearly horizontal gesture, ignoring edge starts and horizontally scrollable content); verify live with emulated touch, and note it for the real-device pass in 8.2
- [x] 1.4 Move the phase tracker into the unit bar as a turn toggle plus five phases; drop row-label cells; read a stored null phase as Command; delete the unit-block collapse path; verify with `LivePlayPhaseTurnRelevanceTests` updated for the "Phase/Turn Selector In The Unit Bar" scenarios, including the stored-row-label fallback
- [x] 1.5 Rewrite `ExpandedSections` and the forced-section map for Models/Ranged/Melee/Keywords per the new table (Abilities never forced); verify with tests for every "Section Defaults By Turn And Phase" and "Phase Change Applies Only The Forced Sections" scenario
- [x] 1.6 Remove "Unit Block Full Collapse" markup, script and tests; verify the suite passes and no unit-level `<details>` remains
- [x] 1.7 Update `.claude/domain-model/phase-turn-tracker.md` and `.claude/design-tokens.md` (unit bar, tracker) for this group

## 2. Models section

- [x] 2.1 Render the Models section: component bands, run rows with M/T/Sv/W/Ld/OC/InSv under the entry name or on a shared stats row, entry rows with counts; verify with rendering tests for every "Models Section Rows" scenario
- [x] 2.2 Render the InSv column shapes ("–" when absent, indicators, stacked ranged-over-melee, caveated as a highlight); port `LivePlayInvulnerableSaveRenderingTests` to the "Invulnerable Save Column" scenarios
- [x] 2.3 Render loadout lines with the existing label computation, and keep the selection toggles and "stats hide" rules on the new markup; verify with ported tests for "Loadout Lines", "Model Row Selection Toggles" and "Stats Hide For Deselected Or Dead Runs", and a live check of toggling and dead-run hiding
- [x] 2.4 Replace inline casualty buttons with the count button and hidden stepper strip (≥44px −/+, Done, one open at a time), reusing the existing casualty handlers; verify with `LivePlayCasualtyEndpointTests` still green, rendering tests for the stepper markup, and a live check of every "Casualty Marking Control" scenario
- [x] 2.5 Move Feel No Pain into the Models callout area (grouping by value and provenance, component/entry prefix, dimming, provenance trigger); port `LivePlayFeelNoPainRenderingTests` and the FNP scenarios of "Value Provenance Highlight", "Conditional Effects Are Shown But Not Added", "Qualified Feel No Pain Popover Line" and "Valueless Feel No Pain Entry Hidden Beside An FNP Tile"
- [x] 2.7 Give a squad leader its own statline at Warmind import (the one type fixed at exactly one on a shared profile, not a one-off weapon swap); verify with mapper tests for Plague Marines, Crusader Squad, Hyperadapted Raveners and Aquila Kill Team, a live check of Plague Marines, and update `.claude/domain-model/warmind-roster-import.md`
- [x] 2.6 Update `.claude/design-tokens.md` (Models grid, callout area, stepper) and the statline notes in `.claude/domain-model/statline-flag-rules.md` for this group

## 3. Abilities section

- [x] 3.1 Render the Abilities section (source tag, name with `✦` for Enhancements, one-line plain-text preview, ordering: All first, then components in Models order, Model- before Unit-scoped); port `LivePlayAbilityRenderingTests` to the "Abilities Section Rendering" and "Enhancement Ability Visual Indicator" scenarios, including both component-less-ability regressions from `implementation-notes.md`
- [x] 3.2 Dim ability rows by source liveness and stop the selection from touching them; verify with rendering tests for the dead-source cases and a live check that deselecting a model row leaves abilities alone
- [x] 3.3 Update `implementation-notes.md` ("WholeUnitAbilitySpans") for the list layout, removing what no longer applies

## 4. Weapons sections

- [x] 4.1 Render weapon rows with keyword chips under the name and always-visible contribution lines (grouping, single-ModelLine rule, `+ Ability` lines indented under the contributors they reach, whole-row lines last); port `LivePlayAttacksContributionRenderingTests`, `LivePlayWeaponNameRenderingTests` and `LivePlayKeywordChipRenderingTests` to the "Weapon Sections And Columns", "Weapon Contribution Lines" and "Weapon Attacks Breakdown Ability Lines" scenarios
- [x] 4.2 Recompute rows and contribution lines from the selection, with the per-section filtered indicator; verify with ported tests for "Weapon Rows Follow The Selection" and a live check of the Bolt Pistol 10 → 8 scenario
- [x] 4.3 Update `.claude/design-tokens.md` (weapon rows, contribution line indent) for this group

## 5. Rule sheet

- [x] 5.1 Add the bottom-sheet `<dialog>` and route every popover trigger (ability rows, keyword chips, provenance tiles, granted chips, FNP callout) into it, moving content in and back out; verify with rendering tests that every trigger targets the sheet, and a live check of the "Rule Sheet" scenarios
- [x] 5.2 Add the back stack (references and provenance ability lines push, ‹ pops, cycle references inert, closing clears); verify with `RulePopoverRendererTests` updated for the stack-aware cycle rule and a live check of a two-level drill-down
- [ ] 5.3 Keep Apply controls working inside the sheet, applying on close; verify `LivePlayConditionControlRenderingTests` and a live check of Dark Pacts and Chance for Glory, including after a back-stack round trip
- [x] 5.4 Update `.claude/domain-model/rules-glossary-and-popovers.md` and `.claude/design-tokens.md` ("Popovers") for the sheet

## 6. Army Sheet and keyword filter

- [x] 6.1 Add the Army Sheet overlay (import link, Army Header, All Keywords, unit rows with alive/initial counts and the current unit marked, return control), opened from the unit name; port `LivePlayArmyHeaderRenderingTests` and add tests for the "Army Sheet" and "Live Play Links To The Import Page" scenarios; remove "Army Header Full Collapse"
- [x] 6.2 Show combined keywords on unit rows only while a filter is active, flag matches there and in the unit screen's Keywords section, and remove expand/scroll-to-match; verify with tests for "Keyword Filter Highlights Matching Units On The Army Sheet" and "Keyword Filter Reflects Casualty State", and a live check of filtering then jumping to a matched unit
- [x] 6.3 Update `.claude/design-tokens.md` (Army Sheet, keyword rows) and the Army Header notes in `.claude/domain-model/rules-glossary-and-popovers.md`

## 7. Layout and orientation

- [x] 7.1 Finish the portrait-first CSS and the shared landscape layout (status toolbar below the unit bar, section headers, collapse controls); verify live at both sizes that nothing clips or overflows on the three largest units in the Templars list, and that rotating keeps the same unit and sections

## 8. Integration checks

- [x] 8.1 Run the full test suite and `openspec validate live-play-portrait-redesign --strict`; verify both pass
- [ ] 8.2 Real-device pass on the iPhone (Firefox), portrait and landscape: paging, swipe against vertical scroll and edge-back, stepper, sheet with back stack and Apply, Army Sheet filter; record findings under this task and fix or park each
- [x] 8.3 Re-read the root `CLAUDE.md` and `.claude/domain-model-11e.md` summaries of `/LivePlay` and update any statement this change made untrue
