# Proposal

## Why

`/LivePlay` stacks every unit on one long page laid out for landscape, so on a phone in portrait the
player scrolls past other units to reach the one they are playing, and the statline/ability grid is
too wide for a 390px screen. The game is played unit by unit, and the GW app's habit of making the
player drill in and out of an Attached Unit's parts is the complaint this tool exists to fix.

## What Changes

- **BREAKING (layout):** `/LivePlay` shows one playable unit (a whole Attached Unit or a plain
  Unit) at a time. ‹ › controls and a horizontal swipe step through units in the existing order. The
  current unit is kept in the URL fragment, so a reload lands on it.
- New **Army Sheet** screen: the jump list of every unit, with the Army Header (army metadata,
  Army and Detachment rules) and the All Keywords filter at its top. While a keyword filter is
  active, each unit row shows its combined keywords with the matches highlighted. Replaces the
  filter's expand-and-scroll behaviour on the long page.
- The unit screen is reorganised into sections that each collapse on their own: **Models**,
  **Abilities**, **Ranged Weapons**, **Melee Weapons**, **Keywords**.
  - **Models:** one row per statline entry/loadout with its stats inline (invulnerable save as a
    column), entries sharing a profile under one stats row, grouped by component. Tapping a row
    still filters weapons. The alive count is a button that opens a large casualty stepper under the
    row, replacing inline − / + controls.
  - **Abilities:** moved out of the statline grid into a list. Each row has a source tag naming its
    component and a one-line preview of its text, and opens the rule sheet when tapped.
  - **Weapons:** contribution lines (`Initiates 2×1`, then `+ Ability` lines indented under the
    contributors they reach) under the weapon name, each with its share of the total under A,
    folded until the weapon name is tapped.
  - **Keywords:** kept on the unit screen, collapsed by default.
- **Feel No Pain** moves out of its statline tile into a new **callout area** under the Models
  header. FNP is its only content in this change; roll-modifier callouts follow separately.
- Rule text, provenance and Apply controls open in one **bottom sheet** with a back stack instead of
  centered popovers: a `[BRACKET]` reference swaps the sheet's content, and ‹ steps back.
- The phase/turn tracker moves into the unit screen's sticky top bar as a turn toggle plus five
  phases. **BREAKING:** the no-phase (row-label) selection and its whole-page collapse are removed.
- **BREAKING:** "Unit Block Full Collapse" and "Army Header Full Collapse" are removed.
- Portrait and landscape share this one layout.

## Capabilities

### New Capabilities

None. Paging and the Army Sheet are how `/LivePlay` presents its roster, so they belong in
`live-play-view`.

### Modified Capabilities

- `live-play-view`: one-unit paging, swipe and URL-kept position; Army Sheet with the Army Header
  and keyword filter; Models/Abilities/Weapons/Keywords section rendering; tap-to-open casualty
  stepper; Feel No Pain callout; bottom rule sheet with back stack; removal of whole-unit and
  whole-header collapse.
- `live-play-phase-tracker`: tracker placement in the unit bar; ten selections (no row-label
  selection); relevance table over the new sections; removal of the unit-block collapse it drove.

## Impact

- `src/ProbHammer.Web/Pages/LivePlay.cshtml`, `Shared/_UnitBlock.cshtml`, `Shared/_ArmyHeader.cshtml`,
  `Shared/_PhaseTurnTracker.cshtml`: restructured markup; a new Army Sheet partial.
- `LivePlay.cshtml.cs` view models: ability list with source tags and previews, contribution lines,
  FNP callout data; `ExpandedSections` over the new section set.
- `wwwroot/js/live-play.js`: paging, swipe, URL fragment, stepper, rule sheet and back stack, keyword
  filter on the Army Sheet; the server-rendered unit-block swap after a sync stays as it is.
- `wwwroot/css/site.css`: portrait-first layout; `.claude/design-tokens.md` updated with it.
- `tests/ProbHammer.Tests/Web/LivePlay*Tests.cs`: rendering assertions rewritten for the new markup.
- No domain (`ProbHammer.Core`) or persistence change: casualty, status, activation and phase
  storage are unchanged, apart from mapping a stored no-phase selection to a phase.
