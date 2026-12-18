# Design

## Context

See proposal.md for why. Current state that shapes the approach:

- `LivePlay.cshtml` renders every unit block server-side (`_UnitBlock.cshtml`), plus
  `_ArmyHeader.cshtml` and `_PhaseTurnTracker.cshtml`. `live-play.js` keeps casualties, statuses and
  activations in `localStorage`, posts the whole map to `/api/live-play/casualties`, and swaps in the
  re-rendered unit blocks it gets back. Selection filtering and the keyword filter are client-side.
- Popovers are native `popover="auto"` panels rendered next to their triggers by
  `RulePopoverRenderer`, nested through `popovertarget`.
- Phase/turn is session state on the server (turn plus a nullable phase); `ExpandedSections` maps
  it to the sections each unit block opens.
- The target is Firefox on an iPhone 17e in portrait (a WebKit engine), checked in the Chrome
  emulator at 375×539 and 667×315 and then on the real device (`.claude/implementation-notes.md`).

The canvas "LivePlay portrait redesign" (https://claude.ai/artifact/TP5KwHxMuaTLJ2GkH1oKdE) is a
**non-normative** sketch built from `data/warmind-templars-multi-weapons-2026-12.wmr1`. The specs
win wherever the canvas disagrees: abilities open the sheet instead of expanding in place, there is
no "· now" badge, and callout styling is unsettled.

## Goals / Non-Goals

**Goals:**
- Keep the domain model, effect resolution and persistence unchanged; this is a view change.
- Keep the existing sync model: one POST of the whole state, server-rendered unit blocks swapped in.

**Non-Goals:**
- Splitting an Attached Unit into separate leader/support/bodyguard views, or sorting units or
  sub-units alphabetically.
- Phase-aware ability highlighting (the canvas's "Fight · now" badge): parked in
  `.claude/vnext-ideas.md` under "Phase/turn ability highlighting".
- Roll-modifier callouts ("+1 to hit", "−1 damage", Advance/Charge/Battle-shock/Save modifiers):
  a follow-up change, see "Callout area, seeded with Feel No Pain".

## Decisions

The user-facing decisions below were settled with the user while reviewing the canvas; the specs
hold the requirements, so each entry gives only the reasoning.

### One unit per screen, in the existing order, kept in the URL
Specs: "Unit Paging", "Swipe Between Units", "Current Unit Kept In The URL".
- *Why:* the game is played unit by unit, and drilling in and out of attached sub-units, then
  landing on an alphabetical list, is the GW app's main failing.
- ‹ › do not wrap from the last unit to the first: wrapping makes it easy to lose track of where
  you are in the list.
- The fragment holds the position (`#unit-3`), not a name: positions are stable for a given list
  (the order depends only on initial counts and names) and need no escaping.
- `history.replaceState` on each step, so back leaves `/LivePlay` instead of rewinding units.

### Client-side paging over server-rendered blocks
Every unit block is still rendered in the page; JS shows one and hides the rest.
- *Alternative:* one request per unit. Rejected: a round trip per swipe on venue wifi, and the
  casualty sync already re-renders individual blocks, so nothing needs a per-unit endpoint.
- A roster is around 8–20 units, so the hidden blocks cost little.

### Army Sheet as an in-page overlay
Specs: "Army Sheet", "Army Header Rendering", "Army-Wide Keyword Filter Section Rendering",
"Keyword Filter Highlights Matching Units On The Army Sheet".
A full-screen panel in the same page, not a route, so the unit shown, the keyword filter and
selections survive opening and closing it. `_ArmyHeader.cshtml` moves into it; the import link
moves to its top. Unit rows are rendered server-side with their combined keywords, hidden unless a
filter is active; the existing client-side keyword scan feeds the highlighting.
- *Why the header lives here:* army and Detachment rules are consulted rarely and shouldn't take
  space on every unit screen.
- The filter replaces scroll-to-first-match: with one unit per screen there is nothing to scroll.
  Keywords show on rows only while a filter is active, so the jump list stays compact.

### Unit screen sections
Specs: "Models Section Rows", "Invulnerable Save Column", "Loadout Lines", "Model Row Selection
Toggles", "Stats Hide For Deselected Or Dead Runs", "Abilities Section Rendering", "Ability Rows
Follow Their Source's Liveness", "Weapon Sections And Columns", "Weapon Contribution Lines",
"Weapon Rows Follow The Selection", "Keyword Section Rendering".
- *Models:* one grid per row with fixed stat boxes (M T Sv W Ld OC InSv), each stacking its label
  over its value (user decision 2026-12-18, replacing a single heading row at the top of the
  section), and the count, so stats line up across bands at 390px. An entry's name and count take their own line above its stats
  (user decision 2026-12-18): long names wrapped badly when squeezed beside seven stat columns.
  A run of several entries shows its shared stats below their names, so stats always follow the
  names they belong to.
  Invulnerable save becomes a stat box, showing "–" when absent so the
  box never looks broken. The "stats hide" rule for deselected or dead runs is kept rather than
  replaced by dimming, so the existing state logic carries over.
- *Abilities:* a list with a source tag, because once abilities leave the statline grid, "this
  model" text needs another way to say which model has it. The tag is the component's name, or the
  entry's name for a row-bound ability. A row dims once its source has no models left; the weapon
  selection no longer touches abilities, since it exists to filter weapons and abilities are no
  longer laid out beside the rows being filtered.
- *Ability preview, not expansion:* each row shows the first line of its text as a reminder, but a
  tap always opens the sheet. The sheet is where nested references and condition controls (Apply)
  live, and expanding in place would give two ways to read the same ability, one without
  activation.
- *Weapons:* contribution lines fold behind the weapon name, as before, so they stay out of the
  way until needed (user decision 2026-12-18), and keep today's nesting: an ability reaching
  only some contributors indents under each of them, a whole-row one follows the base lines. A
  single-ModelLine unit shows lines only when there is an ability line, so a lone model's weapons
  stay one row each.
  The values sit on the weapon name's line, chips run full width beneath, then each contribution
  line is its own table row, "Name (count×A)", with its share of the total under A so the lines
  add up visibly (user decisions 2026-12-18; it saves two to three lines per weapon on a phone). A contribution line is named like its Models entry, never by its loadout's
  other weapons, since the row already names the weapon; a merged line stays merged under a
  partial selection, counting only the selected models (user decision 2026-12-18).
- *Squad leaders:* Warmind names the model types you pick (the Champion, the basic marines, each
  weapon swap), usually all on one profile, so grouping by profile hid the Champion. At import, a
  squad leader gets its own copy of the profile: the one type fixed at exactly one model on a
  profile other types share, unless it is just the profile name plus " with "/" w/ " and a weapon.
  Checked against the snapshot: 130 types qualify, nearly all sergeants and champions under
  faction titles; Gun Servitors (Inquisitorial Agents) is not a leader but is a distinct model, so
  its own line is still right. A profile named after the squad (Relic Terminators) leaves the
  folded line with the squad's name (user decision 2026-12-18).
- *Collapse defaults:* Models is forced open by every phase selection (it holds the casualty
  controls); Abilities starts open and is never forced (a starting choice, to revisit after table
  use); Ranged/Melee/Keywords keep the phase table.

### Tap-to-open casualty stepper (experimental)
Spec: "Casualty Marking Control".
The count is a button; the stepper strip is rendered with each countable line, hidden, and its −/+
buttons keep today's `data-` attributes and handlers, so the casualty sync code is unchanged. JS
keeps at most one open.
- *Why:* 44px inline buttons don't fit beside seven stat columns at 390px, and inline controls are
  noise when no casualty is being marked. Costs one extra tap per casualty; to be judged at the
  table.

### Callout area, seeded with Feel No Pain
Spec: "Feel No Pain Callout".
Feel No Pain moves from its statline tile into a callout area under the Models header, its only
content in this change. Callout data comes from each run's existing Feel No Pain characteristic view
and `ValueProvenance`; runs with the same value and provenance share one callout.
- *Why now:* there is no room for an FNP column at 390px, and the area is where FNP belongs once the
  follow-up arrives.
- *Prefix:* the component's name when it reaches only part of the unit, as agreed for callouts. FNP
  adds one exception: wargear can give it to a single model-line, so a callout reaching only part of
  a component is prefixed with the entry's name instead.
- *Follow-up (not in this change):* the agreed shape for roll-modifier callouts, so it isn't lost.
  Ranged/Melee headers get the unit's own Hit/Wound/Damage modifiers (`RolledBy: friendly`) whose
  weapon selector reaches that section; the Models area gets everything else (enemy rolls against
  the unit, the unit's Save/Advance/Charge/Battle-shock modifiers). One area per section, never
  under individual rows; scope goes in the text ("Marshal: +1 to charge"); a scoped callout dims
  when its component is dead and hides from a weapon section when the selection excludes its
  component. Styling is the user's to iterate on (the canvas's boxes read as too loud). It needs the
  first `RollModifierEffect` consumer and depends on reclassifying the Warmind texts.

### One bottom sheet with a back stack
Specs: "Rule Sheet", "Rule Sheet Back Stack", "Popover Dismissal".
One `<dialog>` opened with `showModal()`, styled as a bottom sheet. Its `::backdrop` gives the
dimming, and the browser handles Esc and the focus trap. The existing server-rendered popover panels
stay in the page as hidden content; opening one moves its content into the dialog, and a reference
or ability line inside pushes the current entry's id onto a stack and swaps in the next. ‹ pops.
Closing the dialog clears the stack and raises the existing "popover closed" hook, so condition
changes still apply on close.
- *Why:* drilling 1–2 levels into nested rules is a real need, and stacked centered popovers get
  cramped at 390px. One sheet stays within thumb reach.
- *Alternative:* keep native nested popovers, restyled. Rejected: nesting is what we're leaving,
  and anchor positioning already misbehaves on the target browser.
- *Cost:* the parent rule isn't visible while reading a child, and the stack is hand-written.

### Phase tracker in the unit bar, ten selections
Specs: `live-play-phase-tracker` delta.
The sticky unit bar holds the unit name, position, ‹ ›, and under them the turn toggle plus five
phases. Server state is unchanged; a stored null phase (an old row-label selection) is read as
Command, so no stored-state migration is needed. `ExpandedSections` is rewritten for the new table,
and the row-label/unit-block collapse path is deleted.
- *Why drop the no-phase selection:* it existed to collapse every unit block into a list of names,
  which the Army Sheet now does.

### One layout in every orientation
Spec: "Any Orientation".
Portrait-first CSS; landscape uses the same structure, with the extra width going to the name and
weapon columns. *Why:* two layouts would double the spec and the verification work.

## Risks / Trade-offs

- [Large rewrite of `_UnitBlock.cshtml`, `live-play.js` and most `LivePlay*RenderingTests`] →
  Implement in slices (unit bar and paging, Models, Abilities, Weapons, sheet, Army Sheet), each
  ending with green tests and an emulator check.
- [Moving popover content into a `<dialog>` could break handlers or `id` references inside it] →
  Move nodes rather than cloning them, and return them on close; cover Apply controls and nested
  references with a live check.
- [Swipe fighting vertical scroll or the browser's edge-swipe back] → Require a clearly horizontal
  gesture and ignore starts near the screen edges and inside horizontally scrollable content;
  verify on the real device.
- [The tap-to-open stepper may feel slower at the table] → Kept isolated in its own markup and
  handler, so reverting to inline buttons is one slice.
- [Ability rows no longer hide when their model rows are deselected, a behaviour change] → Called
  out in the specs; revisit if it's missed at the table.
- [Chrome emulation misses WebKit text boosting and similar] → Final check on the real iPhone, as
  for every mobile layout change.

## Migration Plan

No data migration. Casualty, status and activation `localStorage` keys and the sync endpoint are
unchanged; phase state is read compatibly. Ship as one change on `ftr/warmind`; rollback is
reverting it. `.claude/design-tokens.md` and the relevant `.claude/domain-model/` topic files
(`phase-turn-tracker.md`, `rules-glossary-and-popovers.md`) are updated with the implementation.

## Not In This Change

- Duplicate Initiate loadout rows in the heavy bolt pistol breakdown on the real Templars list
  (A 14, expected 10). Investigate separately; it predates the redesign.
