# live-play-view Specification

## Purpose
Renders the session's imported army at `/LivePlay` as a phone-first reference for the table: each
unit (or Attached Unit) with its statlines, weapons, abilities and keywords, the values its rules
change and why, and the player's live game state — casualties, unit status, condition activations
and the current phase/turn — tracked per player and rebuilt from the stored list on every request.

## Requirements

### Requirement: Live Play Page Lists Example Army Units
The `/LivePlay` page SHALL provide one unit screen per `AttachedUnitAggregateView` produced from the
current session's imported and enriched `ArmyRoster` (see `army-list-import`'s Per-Session Roster
Storage requirement), with no unit omitted or duplicated, shown one at a time (see "Unit Paging") and
listed on the Army Sheet, ordered as follows: views whose source
`ICombatUnit` is an `AttachedUnit` SHALL come before views sourced from a plain `Unit`; within
each of those two groups, views SHALL be ordered by descending total model count (the sum of
`InitialCount` across the view's `Statlines`). Views with equal total model count within a group
SHALL be ordered by ascending `Name` (ordinal, case-insensitive). Each unit screen and Army Sheet row
SHALL be labeled with that view's `Name` rather than a positional ordinal.

An `AttachedUnit` with zero attached units still counts as attached-sourced for this ordering —
it sorts ahead of plain `Unit`-sourced views even though its rendered content (statlines, weapons,
abilities) is identical to what a plain `Unit` with the same Bodyguard would produce.

#### Scenario: Page loads with the example army
- **WHEN** a user with an active session import navigates to `/LivePlay`
- **THEN** the page shows the first unit's screen, and the Army Sheet lists one row for each unit in
  that session's enriched `ArmyRoster`, with no unit omitted or duplicated

#### Scenario: Unit block is labeled with its resolved Name
- **WHEN** a unit's aggregate view has `Name` "Sword Brethren with Marshal"
- **THEN** its unit bar and Army Sheet row display "Sword Brethren with Marshal", not a positional
  label such as "Unit 3"

#### Scenario: Attached-sourced units render before plain units
- **WHEN** the session's imported army contains both `AttachedUnit`-sourced and plain
  `Unit`-sourced views
- **THEN** every attached-sourced unit comes before every plain unit, in paging order and on the
  Army Sheet, regardless of either group's model counts

#### Scenario: Larger units render first within a group
- **WHEN** two views in the same group (both attached-sourced, or both plain-unit-sourced) have
  different total model counts
- **THEN** the view with the larger total model count comes first

#### Scenario: Equal-sized units within a group break ties by name
- **WHEN** two views in the same group have equal total model counts (e.g. two "Crusader Squad
  with ..." units with the same total model count)
- **THEN** they are adjacent, ordered by ascending `Name`

#### Scenario: An attached unit with no attachments still sorts as attached
- **WHEN** a view is sourced from an `AttachedUnit` with zero attached units
- **THEN** it is grouped with the attached-sourced units for ordering purposes, ahead of
  plain-`Unit`-sourced views, even though its unit screen looks identical to a plain unit's

### Requirement: Live Play Redirects Without An Active Import
When `/LivePlay` is requested by a session with no successfully imported army list, the system
SHALL redirect the user to the import page (per `army-list-import`'s Import Submission
requirement) rather than rendering an empty or erroring page.

#### Scenario: A session with no import is redirected
- **WHEN** a user with no prior successful import navigates to `/LivePlay`
- **THEN** they are redirected to the import page instead of seeing a roster

### Requirement: Any Orientation
`/LivePlay` SHALL render the roster in both portrait and landscape orientation, at any viewport
width, with no prompt to rotate the device, using the same one-unit layout in both orientations.

#### Scenario: A phone in portrait shows the roster
- **WHEN** a session with a phone-class viewport navigates to `/LivePlay` while held in portrait
  orientation
- **THEN** the page renders the roster, with no rotate prompt

#### Scenario: Landscape uses the same layout
- **WHEN** a phone is turned from portrait to landscape on `/LivePlay`
- **THEN** the same unit stays shown in the same one-unit layout, with the same sections

### Requirement: Selection-Scoped Weapon Filtering
Each unit block SHALL maintain one shared statline/loadout selection state, driving both its
Models section's selection indicators (see "Model Row Selection Toggles") and its Ranged/Melee
Weapons sections' filtering (see "Weapon Rows Follow The Selection") — a single act of selecting or
deselecting a statline or loadout affects all three sections of the same unit block together, never
just one of them. Selection state SHALL default to every statline and loadout selected when the
page loads, matching this page's rendering before this requirement existed. Each unit block SHALL
render a "Clear filter" control that resets its own selection state back to fully selected; this
control SHALL be visible only while that unit block's current selection is not fully selected, and
SHALL NOT be shown otherwise. Selection state SHALL be held only in client-side page state and
SHALL NOT persist across a page reload, consistent with this page's existing architecture of
rebuilding every unit block fresh from the server on each request.

#### Scenario: Everything is selected by default
- **WHEN** the page loads and the player has not yet interacted with any statline or loadout
- **THEN** every statline and loadout in every unit block is selected, and every unit block's
  Ranged/Melee sections render their full, unfiltered totals exactly as they did before this
  requirement existed

#### Scenario: Clear filter control appears only while filtering is active
- **WHEN** a unit block's current selection differs from fully selected
- **THEN** that unit block renders a Clear filter control; deactivating it restores every statline
  and loadout in that unit block to selected, and the control itself stops rendering once the
  selection is fully selected again

#### Scenario: One selection state drives all three sections of a unit block
- **WHEN** a statline or loadout in a unit block's Models section is deselected
- **THEN** that same unit block's Ranged and Melee Weapons sections immediately reflect the change
  (per "Weapon Rows Follow The Selection"), without any separate, section-specific selection state

#### Scenario: Selection state does not persist across a page reload
- **WHEN** the player has deselected one or more statlines or loadouts and then reloads the page
- **THEN** the reloaded page shows every statline and loadout selected again, since selection state
  is not part of any persisted session or server-side state

### Requirement: Casualty Marking Control
Each statline entry with exactly one loadout SHALL provide a casualty control on its own header
line; a statline entry with more than one loadout SHALL provide a casualty control on each of its
nested loadout lines instead, never on the parent header line itself, since the header's remaining
count is a sum across its loadouts with no single model-line of its own to adjust. The control SHALL
be the line's remaining/initial count rendered as a button; activating it SHALL open a stepper
directly beneath that line, showing the count and offering decrease and increase buttons at least
44px high, and activating the count again SHALL close it. At most one
stepper SHALL be open at a time on a unit screen. The stepper's decrease action marks a casualty and
its increase action undoes a mistaken mark, each applying only to the one entry or loadout it
belongs to, without affecting any sibling
entry, loadout, or statline. A decrease action SHALL have no effect once that entry's or loadout's
remaining count is already 0; an increase action SHALL have no effect once it already equals its
initial count. Activating either action SHALL update the page without a full page reload, and SHALL
NOT change that entry's or loadout's own current selection state (see "Casualty Tracking Is
Independent of Selection Filtering") — including on an entry or loadout whose header/line also acts
as a selection toggle, where activating the count, the stepper or its actions SHALL NOT also toggle
that selection.

#### Scenario: Marking a casualty on a single-loadout entry
- **WHEN** a player opens the stepper on a statline entry showing 5/5 remaining and activates its
  decrease button
- **THEN** that entry's remaining count becomes 4/5, and no other entry's count changes, and the
  entry's own current selection state is unchanged

#### Scenario: Marking a casualty on one loadout of a multi-loadout entry
- **WHEN** a player activates the decrease button in the stepper of one loadout line of a statline
  entry with two loadouts
- **THEN** only that loadout's own remaining count decreases; its sibling loadout's remaining count
  is unaffected, and the parent statline entry's own remaining count (the sum across its loadouts,
  per the Aggregate Statline View requirement) decreases to match

#### Scenario: A multi-loadout entry's own header line has no casualty control
- **WHEN** a statline entry has more than one loadout
- **THEN** its own header line (showing the summed remaining/initial count) shows that count as plain
  text, not as a button; only its individual loadout lines offer a stepper

#### Scenario: Activating a casualty control does not toggle selection
- **WHEN** a player activates the count button, or a stepper action, on an entry or loadout whose
  header or line also acts as a selection toggle (per "Model Row Selection Toggles")
- **THEN** that entry's or loadout's remaining count changes as expected (or the stepper opens),
  and its current selection state (selected/deselected/partial) is unchanged by that activation

#### Scenario: Decrease control has no effect at zero
- **WHEN** a player activates the decrease button on an entry or loadout already at a remaining
  count of 0
- **THEN** its remaining count stays at 0

#### Scenario: Undoing a mistaken casualty mark
- **WHEN** a player activates the increase button on an entry or loadout whose remaining count is
  currently below its initial count
- **THEN** its remaining count increases by 1

#### Scenario: Increase control has no effect at the initial count
- **WHEN** a player activates the increase button on an entry or loadout already at its initial
  count
- **THEN** its remaining count stays at the initial count

#### Scenario: A casualty adjustment does not trigger a page reload
- **WHEN** a player activates a decrease or increase button
- **THEN** the page reflects the updated count without a full page navigation/reload

#### Scenario: Tapping the count opens the stepper under its line
- **WHEN** a player taps the count "4/4" on the Neophytes row
- **THEN** a stepper opens directly beneath that row, showing "4 of 4 alive" with decrease and increase
  controls

#### Scenario: Only one stepper is open at a time
- **WHEN** the Neophytes stepper is open and the player taps the Sword Brother's count
- **THEN** the Neophytes stepper closes and the Sword Brother's stepper opens

#### Scenario: Tapping the count again closes the stepper
- **WHEN** a stepper is open and the player taps its count again
- **THEN** the stepper closes and the row shows its current count

### Requirement: Casualty State Persists Across Reloads and Restarts
The page SHALL record every casualty adjustment so that reloading the page, or restarting the
browser, on the same browser/device reproduces the same remaining counts shown before the
reload — without the player needing to re-mark anything. This persistence SHALL survive the
server process itself restarting between requests. Casualty state recorded in one browser/device
is not required to appear when `/LivePlay` is opened from a different browser or device.

#### Scenario: Reloading the page preserves marked casualties
- **WHEN** a player marks one or more casualties and then reloads the page
- **THEN** the reloaded page shows the same remaining counts as immediately before the reload

#### Scenario: A browser restart preserves marked casualties
- **WHEN** a player marks one or more casualties, closes the browser entirely, and later reopens it
  to `/LivePlay`
- **THEN** the page shows the same remaining counts as before the browser was closed

#### Scenario: A server restart between requests does not lose casualty state
- **WHEN** the server process restarts after a player has marked one or more casualties, and the
  player then reloads or revisits the page
- **THEN** the page still shows the previously marked remaining counts

#### Scenario: A browser with no recorded adjustments shows the pristine army
- **WHEN** `/LivePlay` is opened in a browser that has never recorded any casualty adjustment
- **THEN** every unit's remaining counts equal its initial counts

### Requirement: Casualty Adjustments Drive the Existing Aggregate View Rules
A casualty adjustment made through the controls in this capability SHALL be treated as a change to
the affected model-line's remaining count for every purpose already governed by
`attached-unit-tracker`'s Aggregate Statline View, Aggregate Weapon Count View, and Aggregate
Ability View requirements — this requirement does not restate those rules, it establishes that a
player-initiated casualty adjustment is an input to them like any other remaining-count change.

#### Scenario: A statline entry persists at 0/N once its last model-line is fully removed
- **WHEN** a player marks casualties until every model-line sharing a statline name reaches a
  remaining count of 0
- **THEN** that statline entry still renders, showing 0 remaining against its initial count, per
  the existing Aggregate Statline View requirement (see "Stats Hide For Deselected Or Dead Runs" for
  how it renders once every entry in its run is in this state)

#### Scenario: A weapon's total recomputes after a casualty
- **WHEN** a player marks a casualty on a model-line that contributes to an aggregated weapon entry
- **THEN** that weapon entry's total Attacks decreases to reflect the reduced remaining count, per
  the existing Aggregate Weapon Count View requirement

#### Scenario: A fully-removed loadout's contribution row disappears from a weapon's breakdown
- **WHEN** a player marks casualties until one loadout of a multi-loadout statline entry reaches a
  remaining count of 0, and that loadout shared a weapon with a still-surviving contributor
- **THEN** that weapon's contribution lines no longer include any line for the fully-removed
  loadout — not a line showing a Count of 0 — per the existing Aggregate Weapon Count View
  requirement

#### Scenario: A model-line-sourced ability disappears once its bearer is fully removed
- **WHEN** a player marks casualties until a model-line carrying its own Ability reaches a
  remaining count of 0
- **THEN** that ability no longer appears in the aggregate view, per the existing Aggregate Ability
  View requirement

### Requirement: Casualty Tracking Is Independent of Selection Filtering
Casualty state and the statline/loadout selection state introduced by selection-scoped weapon
filtering SHALL operate independently: marking or undoing a casualty SHALL NOT change which
statlines or loadouts are currently selected, and an entry's or loadout's current selection state
SHALL NOT gate whether its casualty controls are available or functional.

#### Scenario: Marking a casualty does not change the current filter
- **WHEN** a player has deselected some statlines or loadouts and then marks a casualty on a still-
  selected entry
- **THEN** the deselected entries remain deselected, unaffected by the casualty adjustment

#### Scenario: Casualty controls remain functional on a deselected entry
- **WHEN** a statline entry or loadout is currently deselected
- **THEN** its casualty controls still function, decreasing or increasing its remaining count as
  usual

### Requirement: Ability And Rule Text Popover
Tapping an ability row (in the Abilities section) or a weapon keyword chip that has a matching
entry in the glossary (per `rules-glossary`) SHALL open the rule sheet (see "Rule Sheet") showing
that entry's full descriptive text, without navigating away from or reloading the page. A weapon
keyword chip with no matching glossary entry is not an interactive trigger and opens nothing (see
"Weapon Sections And Columns").

#### Scenario: Tapping an ability name opens its rule text
- **WHEN** a player taps an ability row in the Abilities section
- **THEN** the rule sheet opens showing that ability's full descriptive text

#### Scenario: Tapping a resolvable weapon keyword chip opens its rule text
- **WHEN** a player taps a weapon keyword chip that has a matching glossary entry (e.g. a
  `[LETHAL HITS]` chip resolving to the universal "Lethal Hits" rule)
- **THEN** the rule sheet opens showing that rule's full descriptive text

#### Scenario: Opening a popover does not reload the page
- **WHEN** a player taps an ability row or a resolvable weapon keyword chip
- **THEN** the page's existing state (casualty marks, current statline/loadout selection, expanded
  disclosure sections, the unit shown) is unchanged and no full page navigation occurs

### Requirement: Popover Dismissal
The rule sheet SHALL be dismissable either by tapping anywhere outside it, or by tapping its own
explicit close control - the two are independent dismissal paths, neither required over the other.
Either path SHALL close the whole sheet, including every entry in its back stack (see "Rule Sheet
Back Stack").

#### Scenario: Tapping outside a popover closes it
- **WHEN** the rule sheet is open and the player taps anywhere outside it
- **THEN** the sheet closes

#### Scenario: Tapping the close control closes the popover
- **WHEN** the rule sheet is open and the player taps its own explicit close control
- **THEN** the sheet closes

#### Scenario: Closing drops the whole back stack
- **WHEN** the player has drilled two references deep in the sheet and taps outside it
- **THEN** the sheet closes, and the next ability opened starts a fresh stack with no ‹ control

### Requirement: Popover Text Preserves Paragraph Breaks
A popover's rendered text SHALL preserve real line breaks present in the source text as visual
line breaks, rather than collapsing them to a single space or run-on line.

#### Scenario: Multi-paragraph rule text renders with its paragraph break intact
- **WHEN** a popover renders rule text containing a real line break (e.g. the "Lethal Hits" rule's
  Designer's Note, which is a separate paragraph from its main description)
- **THEN** the two paragraphs render as visually distinct lines/paragraphs, not run together as one

### Requirement: Popover Renders Emphasis Markup As Styling, Not As Links
A popover SHALL render source emphasis markup as visual styling only, using three distinct styles:
`*italic*` (single asterisk) as italic text, `**bold**` (double asterisk) as bold text, and
`^^small-caps^^` (double caret) as small-caps text. None of the three SHALL make the wrapped text
an interactive/tappable element merely by virtue of that markup — only a resolved `[BRACKET]`
reference (per "Rule Sheet Back Stack") is tappable, independent of any emphasis markup around
it.

#### Scenario: Single-asterisk text renders italic
- **WHEN** a popover renders text containing `*italic text*`
- **THEN** that text renders in italics

#### Scenario: Double-asterisk text renders bold
- **WHEN** a popover renders text containing `**bold text**`
- **THEN** that text renders in bold

#### Scenario: Double-caret text renders small caps
- **WHEN** a popover renders text containing `^^small caps text^^`
- **THEN** that text renders in small caps

#### Scenario: Bold and small-caps combine when both wrap the same text
- **WHEN** a popover renders text containing `^^**Fabius Bile**^^` (a unit name wrapped in both
  markers at once, confirmed real shape)
- **THEN** that text renders both bold and small-caps, and tapping it opens no popover

#### Scenario: Nested triple-asterisk emphasis renders as combined bold and italic
- **WHEN** a popover renders text containing `***Designer's Note:**` followed by running text that
  stays open until a single closing `*` later in the same paragraph (confirmed real shape — the
  "Lethal Hits" rule's own Designer's Note, where the bold portion closes after two words but the
  italic portion continues to the paragraph's end)
- **THEN** `"Designer's Note:"` renders both bold and italic, and the remaining running text up to
  the closing `*` renders italic only, matching the source markup's own nesting

### Requirement: Keyword Section Rendering
Each unit block SHALL render the view's `Keywords` in a dedicated "Keywords" section, positioned
immediately after the Melee Weapons section, following the same disclosure/section-header
convention as the Models, Abilities, Ranged Weapons, and Melee Weapons sections. Each keyword in
the set SHALL render as its own individual pill/chip, not joined with other keywords into a single
string. The section SHALL be omitted entirely when the view's `Keywords` set is empty.

#### Scenario: Keywords render when present
- **WHEN** a unit's aggregate view has a non-empty `Keywords` set
- **THEN** a "Keywords" section renders after the Melee Weapons section, containing one pill per
  keyword in the set

#### Scenario: Keywords section omitted when empty
- **WHEN** a unit's aggregate view has an empty `Keywords` set
- **THEN** no "Keywords" section renders for that unit block

### Requirement: Empty Sections Render Without Error
If any of `Statlines`, `Weapons`, the per-component ability data, or `Keywords` is empty for a
given unit, the page SHALL render that unit's block without error, omitting or clearly marking the
empty section.

#### Scenario: Unit with no unit-scoped abilities
- **WHEN** a unit's aggregate view has no Unit-scoped ability entries for any of its components
- **THEN** the page renders that unit's block successfully, with no exception and no blank/broken
  markup in the Abilities section

### Requirement: Per-Section Disclosure Defaults to Collapsed
Each unit block's Models, Abilities, Ranged Weapons, Melee Weapons, and Keywords sections SHALL be
independently collapsible. On initial page render (no prior render of that unit block to inherit
state from), the Abilities section SHALL render expanded, and the Models, Ranged Weapons, Melee
Weapons, and Keywords sections SHALL follow the current phase/turn selection's Expanded set
(`live-play-phase-tracker`'s "Section Defaults By Turn And Phase" requirement) rather than always
rendering collapsed. A subsequent re-render of that same unit block (a phase/turn change, a casualty
adjustment, or a status adjustment) is governed by `live-play-phase-tracker`'s own requirements
("Phase Change Applies Only The Forced Sections", "An Unrelated Unit-Block Re-Render Does Not Reset
Section Disclosure"), not by this requirement.

#### Scenario: Sections load collapsed
- **WHEN** a user navigates to `/LivePlay`
- **THEN** every unit block's Abilities section renders expanded, and its Models, Ranged Weapons,
  Melee Weapons, and Keywords sections render expanded if they are in the current phase/turn
  selection's Expanded set, and collapsed otherwise — not unconditionally collapsed

#### Scenario: Expanding one section does not affect others
- **WHEN** a user expands one unit's ranged-weapons section
- **THEN** that unit's other sections, and every section of every other unit block, remain in
  their prior collapsed/expanded state

### Requirement: Enhancement Ability Visual Indicator
Wherever an ability's name renders on the page, an ability whose Origin is Enhancement SHALL
render with a leading `✦` symbol immediately before its name (separated by one space), and an
ability whose Origin is not Enhancement SHALL render its name unprefixed. This applies uniformly
to every place an ability name is displayed, including the rule sheet's title, since that
title reuses the same rendered name as the trigger that opened it.

#### Scenario: An Enhancement-classified ability renders with the indicator
- **WHEN** an ability entry with Origin Enhancement renders in the Abilities section
- **THEN** its rendered name is prefixed with `✦ ` (the symbol, then a space, then the name)

#### Scenario: A non-Enhancement ability renders with no indicator
- **WHEN** an ability entry whose Origin is not Enhancement (Intrinsic, Optional Grant, or Core
  Rule) renders in the Abilities section
- **THEN** its rendered name has no leading symbol

#### Scenario: A Core Rule ability renders alongside Datasheet abilities with no dedicated section
- **WHEN** a unit's Datasheet carries one or more Core Rule-origin abilities (e.g. a Chapter's own
  Vows, or Oath of Moment)
- **THEN** each renders as its own row in the Abilities section, in the same list as the
  unit's Intrinsic abilities, with no separate "Core Abilities" or "Faction Abilities" section

#### Scenario: The indicator carries through to the ability's popover title
- **WHEN** a player taps an Enhancement-classified ability's row to open it in the rule sheet
- **THEN** the sheet's title bar shows the same `✦`-prefixed name as the trigger that opened it

### Requirement: Popover Displays A Title Bar Naming Its Subject
Every rule/ability popover panel SHALL render a title bar above its body text, showing the same
name/label that was tapped to open it (an ability name, a weapon-keyword chip's text, or a nested
`[BRACKET]` reference's rendered label). The title bar SHALL use the same visual style as an
`.lp-section` disclosure summary's title (the section-title style used for the Statline/Ranged
Weapons/Melee Weapons headers): a filled bar spanning the popover's width, positioned flush against
its top edge.

#### Scenario: An ability popover's title bar names the ability
- **WHEN** a player taps an ability name and its popover opens
- **THEN** the popover's title bar shows that same ability's name, above the popover's body text

#### Scenario: A weapon-keyword chip's popover title bar names the keyword
- **WHEN** a player taps a resolvable weapon-keyword chip and its popover opens
- **THEN** the popover's title bar shows that same chip's text, above the popover's body text

#### Scenario: A nested reference popover's title bar names the reference
- **WHEN** a player taps a resolved `[BRACKET]` reference inside an open popover, opening a nested
  popover
- **THEN** the nested popover's title bar shows that reference's own rendered label, above its body
  text

#### Scenario: The title bar shares the section-header visual style
- **WHEN** any rule/ability popover is open
- **THEN** its title bar renders in the same visual style (background, text color, weight, size,
  case, letter-spacing) as an `.lp-section` disclosure summary's title

### Requirement: Half-Strength And Battle-Shocked State Persist Across Reloads and Restarts
The page SHALL record every player-set half-strength toggle (for a combined-starting-strength-1
unit) and every Battle-shocked toggle so that reloading the page, or restarting the browser, on the
same browser/device reproduces the same statuses shown before the reload — without the player
needing to re-set anything. This persistence SHALL survive the server process itself restarting
between requests, the same guarantee `live-play-view`'s existing Casualty State Persists Across
Reloads and Restarts requirement makes for casualty state. State recorded in one browser/device is
not required to appear when `/LivePlay` is opened from a different browser or device.

#### Scenario: Reloading the page preserves a marked half-strength status
- **WHEN** a player sets a single-model unit's half-strength status to true and then reloads the
  page
- **THEN** the reloaded page still shows that unit as at or below half-strength

#### Scenario: Reloading the page preserves a marked Battle-shocked status
- **WHEN** a player sets a unit's Battle-shocked status to true and then reloads the page
- **THEN** the reloaded page still shows that unit as Battle-shocked

#### Scenario: A server restart between requests does not lose either status
- **WHEN** the server process restarts after a player has set a half-strength or Battle-shocked
  status, and the player then reloads or revisits the page
- **THEN** the page still shows the previously set status

#### Scenario: A browser with no recorded toggles shows the default statuses
- **WHEN** `/LivePlay` is opened in a browser that has never recorded a half-strength or
  Battle-shocked toggle
- **THEN** every unit shows a player-set half-strength status of false and a Battle-shocked status
  of false, alongside whatever the computed half-strength determination reports for a
  multi-model unit

### Requirement: Battle-Shocked Objective Control Rendering
Every Objective Control stat-tile belonging to any component of a Battle-shocked combat unit SHALL
render as a value provenance highlight (per "Value Provenance Highlight"), with its displayed value
replaced by the same glyph used for the toolbar's Battle-shock control, rendered in the ordinary
stat-value text color — never the tile's numeric Objective Control value, and never in an amber or
otherwise distinct color. The tile's label SHALL remain "OC", unchanged, and no explanatory text
SHALL render beneath it. Tapping the tile SHALL open its provenance popover, showing the original
value, any ability lines, a "Battle-shocked" line setting the value to 0, and a total of 0. This
rendering applies to every component's Objective Control tile within a Battle-shocked combat unit,
not only whichever statline run happens to sit nearest the unit block's own toolbar.

#### Scenario: An ordinary unit's Objective Control tile shows its numeric value
- **WHEN** a unit block's combat unit is not Battle-shocked
- **THEN** every Objective Control tile in that block renders its numeric value, with no Battle-shock
  treatment

#### Scenario: A Battle-shocked unit's Objective Control tile shows the glyph instead of a number
- **WHEN** a unit block's combat unit is Battle-shocked
- **THEN** every Objective Control tile in that block renders as a value provenance highlight and
  shows the Battle-shock glyph, in the ordinary stat-value text color, in place of the numeric value

#### Scenario: Every component's Objective Control tile is affected, not just one
- **WHEN** an AttachedUnit is Battle-shocked and has more than one statline run across its
  Bodyguard and Attached components
- **THEN** every one of those runs' Objective Control tiles renders the Battle-shock treatment, not
  only the run nearest the unit block's own toolbar

#### Scenario: Clearing Battle-shocked status reverts the tile
- **WHEN** a player clears a unit's Battle-shocked status
- **THEN** every Objective Control tile in that unit's block reverts to its numeric rendering, still
  highlighted if an ability has something to say about it

#### Scenario: Tapping a Battle-shocked tile shows how the value was reached
- **WHEN** a player taps the Battle-shocked OC tile of a Marshal whose OC 1 is raised to 2 by
  Faith-Fuelled Resolve
- **THEN** the popover shows original 1, a Faith-Fuelled Resolve line with +1, a Battle-shocked line
  setting it to 0, and total 0

### Requirement: Unit Status Toolbar
Each unit block SHALL render one status toolbar, in its own row, between the unit bar and the
Models section — never inside the unit bar itself, and never contingent on the unit name's own
text wrapping to more than one line. The toolbar SHALL always render three controls,
in this order: Half Strength, Battle-shock, Reset Casualties, visually separated from one another
(e.g. by a dividing rule) and centered within the toolbar row. All three controls SHALL always be
present, regardless of whether their current state is "nothing to show" — unlike the header glyphs
this toolbar replaces, no control disappears based on state.

Each control SHALL independently communicate two states:
- **Actionable**, when activating it currently has an effect, rendered with a distinct "actionable"
  background; or **inert**, when activating it currently has no effect, rendered with a distinct,
  visually muted "inert" background. An inert control SHALL NOT respond to activation.
- **Active**, when the fact it represents is currently true, rendered with an amber glyph; or
  **inactive**, when that fact is false, rendered with the control's ordinary (non-amber) glyph
  color. This applies even to an inert control — its glyph color still reflects whether the
  represented fact is true.

The three controls' actionable/active semantics:
- **Half Strength**, for a combat unit with a combined starting strength of 1: always actionable;
  activating it toggles that unit's player-set half-strength status (per `attached-unit-tracker`'s
  Single-Model Half-Strength Is Player-Set requirement); active exactly when that status is true.
- **Half Strength**, for a combat unit with a combined starting strength of 2 or more: always
  inert (the computed determination is read-only); active exactly when the unit is at or below
  half-strength per that computed determination.
- **Battle-shock**: always actionable, for every unit regardless of starting strength; activating
  it toggles that unit's Battle-shocked status (per `attached-unit-tracker`'s Battle-Shocked Status
  Is Player-Set requirement); active exactly when that status is true.
- **Reset Casualties**: actionable exactly when the unit currently has at least one casualty
  recorded; inert otherwise. Active (amber glyph) exactly when actionable — there is no separate
  notion of this control's represented fact being true independent of whether it can currently be
  activated.

The toolbar and its controls SHALL remain visible and, for actionable controls, functional
regardless of whether that unit block's Models, Abilities, Ranged Weapons, Melee Weapons or
Keywords sections are currently expanded or collapsed, and regardless of how many lines the unit
name itself wraps to.

Each control's activatable (tap/click) region SHALL be its entire toolbar item — the icon glyph
together with its caption label — not only the icon glyph by itself. The caption label SHALL NOT
render as a separate, non-interactive element sitting outside the control's own hit area; tapping
either the glyph or its adjoining label SHALL activate the same control, with the same
actionable/inert gating.

#### Scenario: The toolbar renders as its own row, independent of the header
- **WHEN** a unit's name is long enough to wrap to multiple lines in the unit bar
- **THEN** the status toolbar still renders as a single row below the unit bar, with all
  three controls fully visible

#### Scenario: All three controls always render
- **WHEN** a unit has no recorded casualties and is not at or below half-strength
- **THEN** its toolbar still renders all three controls, with Reset Casualties shown inert rather
  than omitted

#### Scenario: A single-model unit's Half Strength control is always actionable
- **WHEN** a unit block's combat unit has a combined starting strength of 1
- **THEN** its Half Strength control renders with an actionable background regardless of that
  unit's current half-strength status, and activating it toggles that status

#### Scenario: Marking a single-model unit at half-strength changes only the glyph color
- **WHEN** a player activates the Half Strength control on a unit with a combined starting strength
  of 1, setting its player-set half-strength status to true
- **THEN** the control's glyph renders amber while its background stays actionable; activating it
  again sets the status back to false and the glyph returns to its ordinary color

#### Scenario: A multi-model unit's Half Strength control is always inert
- **WHEN** a unit block's combat unit has a combined starting strength of 2 or more
- **THEN** its Half Strength control renders with an inert background and does not respond to
  activation, regardless of that unit's current half-strength status

#### Scenario: A multi-model unit's Half Strength glyph still reflects the computed status
- **WHEN** a unit block's combat unit has a combined starting strength of 2 or more and casualties
  bring it to at or below half-strength
- **THEN** its (inert) Half Strength control's glyph renders amber; when the unit is above
  half-strength, the same control's glyph renders in its ordinary color

#### Scenario: The Battle-shock control defaults to its ordinary glyph color
- **WHEN** a unit block's combat unit has a Battle-shocked status of false
- **THEN** its Battle-shock control renders with an actionable background and its ordinary
  (non-amber) glyph color

#### Scenario: Activating the Battle-shock control marks the unit Battle-shocked
- **WHEN** a player activates a unit's Battle-shock control
- **THEN** that unit's Battle-shocked status becomes true and the control's glyph renders amber;
  activating it again sets the status back to false and the glyph returns to its ordinary color

#### Scenario: Reset Casualties is inert until there is something to reset
- **WHEN** a unit currently has no recorded casualties
- **THEN** its Reset Casualties control renders with an inert background and an ordinary
  (non-amber) glyph, and does not respond to activation

#### Scenario: Reset Casualties becomes actionable once a casualty is recorded
- **WHEN** a unit has at least one recorded casualty
- **THEN** its Reset Casualties control renders with an actionable background and an amber glyph

#### Scenario: The toolbar stays visible regardless of section disclosure state
- **WHEN** a unit block's Models, Abilities, Ranged Weapons, Melee Weapons and Keywords sections are
  all collapsed
- **THEN** its toolbar and all three controls remain visible and, for actionable controls,
  functional

#### Scenario: Tapping a control's caption label activates it, not only its icon
- **WHEN** a player taps or clicks an actionable control's caption label text rather than its icon
  glyph
- **THEN** the control activates exactly as if its icon had been tapped

#### Scenario: An inert control's caption label does not activate it
- **WHEN** a player taps or clicks an inert control's caption label text
- **THEN** the control does not respond, matching the icon's own inert behavior

### Requirement: Army Header Rendering
The Army Sheet SHALL render a header, at its top beneath the import link and above its unit list,
showing the ArmyRoster's Name,
Faction (in declared order), BattleSize together with PointsSpent and PointsLimit, and
ForceDisposition. Below this, the sheet SHALL render every distinctly-named `ArmyRule`-origin
ability present on any unit in the roster together with every selected Detachment's own resolved
rule(s), as one list of rows in the same style as a unit's Abilities section (a source tag, the
rule's name, and a one-line preview), army-wide rules first, tagged "Army", then each Detachment's
rules, tagged with that Detachment's name, under a section heading of its own. This Rules section SHALL follow the same collapsible `lp-section`
disclosure convention used elsewhere on the page (matching the existing All Keywords section),
collapsed by default. Each individual rule SHALL render as its own named trigger opening the rule
sheet (per the existing Ability And Rule Text Popover mechanism), showing that rule's full text when
tapped, rather than rendering its text inline by default. A Detachment that resolved no rule at all
SHALL render one plain (non-interactive) row naming it. Neither a Detachment's own DP
cost nor any unit's own points cost SHALL be shown anywhere on the page, even though the roster's
own total PointsSpent/PointsLimit renders in the header.

#### Scenario: Army metadata renders above the unit blocks
- **WHEN** a player opens the Army Sheet
- **THEN** the sheet shows the roster's Name, Faction, BattleSize, PointsSpent/PointsLimit, and
  ForceDisposition above its unit list

#### Scenario: Rules section collapses by default
- **WHEN** a player opens the Army Sheet for the first time after navigating to `/LivePlay`
- **THEN** the Rules section renders in a collapsed state, showing no Army/Detachment rule
  triggers until expanded

#### Scenario: A Detachment with one rule shows one popover trigger under its name
- **WHEN** a selected Detachment (e.g. "Marshal's Household") resolved exactly one rule
- **THEN** the rules list shows one row for that rule, tagged "Marshal's Household", with the rule's
  name and a one-line preview, opening the rule sheet when tapped

#### Scenario: A Detachment with more than one rule shows one trigger per rule
- **WHEN** a selected Detachment resolved more than one rule (e.g. "Black Spear Task Force",
  resolving both "Kill Teams" and "Mission Tactics")
- **THEN** the rules list shows one row per resolved rule, each tagged with that Detachment's name

#### Scenario: A Detachment with no resolved rule shows its name with no popover trigger
- **WHEN** a selected Detachment's resolved rule list is empty
- **THEN** the rules list shows one non-interactive row naming that Detachment

#### Scenario: More than one ArmyRule-origin ability renders in the army-wide column
- **WHEN** the roster's units carry more than one distinctly-named `ArmyRule`-origin ability (e.g.
  a Drukhari army's "Power from Pain" and "Corsairs and Travelling Players")
- **THEN** the rules list shows one row tagged "Army" per distinctly-named ability

#### Scenario: No ArmyRule ability omits the army-wide column
- **WHEN** no unit in the roster carries an `ArmyRule`-origin ability
- **THEN** the rules list has no row tagged "Army"

#### Scenario: An ArmyRule ability continues to render on its own unit too
- **WHEN** a unit carries an `ArmyRule`-origin ability that is also shown in the header's army-wide
  column
- **THEN** that unit's own Abilities section still lists the ability (tagged "All"), unchanged by
  the header also showing it

#### Scenario: No per-Detachment or per-unit points cost is shown
- **WHEN** the header renders its Detachment rules, or any unit screen renders
- **THEN** no individual Detachment's own DP cost and no individual unit's own points cost is
  rendered anywhere on the page

### Requirement: Army-Wide Keyword Filter Section Rendering
The Army Sheet SHALL render an "All Keywords" section directly beneath the Army Header's Rules
section and above its unit list, following the same collapsible `lp-section` disclosure convention
used elsewhere on the page, collapsed by default. This section SHALL contain one pill per distinct
keyword currently present in any unit block's own Keywords section, deduplicated and sorted
alphabetically (case-insensitively). The set SHALL reflect only currently-present keywords: a
keyword contributed solely by a model-line or component that is not currently present (e.g. every
carrier is a casualty) SHALL NOT appear. The section SHALL be omitted entirely when no unit
currently has any keyword.

#### Scenario: All Keywords section lists the deduplicated, sorted union
- **WHEN** the roster's units, combined, currently carry a non-empty set of distinct keywords
  across their own Keywords sections
- **THEN** the Army Sheet shows an "All Keywords" section beneath the Rules section, containing
  one pill per distinct keyword, sorted alphabetically case-insensitively, with no duplicates

#### Scenario: All Keywords section collapses by default
- **WHEN** a player opens the Army Sheet for the first time after navigating to `/LivePlay`
- **THEN** the All Keywords section renders in a collapsed state, showing no pills until expanded

#### Scenario: A keyword whose sole carrier is dead is excluded from the union
- **WHEN** every model-line or component that carries a given keyword currently has no present
  models (e.g. marked as a full casualty)
- **THEN** that keyword does not appear as a pill in the All Keywords section

#### Scenario: All Keywords section omitted when no unit has any keyword
- **WHEN** no unit currently has a non-empty Keywords section
- **THEN** the Army Sheet renders no "All Keywords" section at all

### Requirement: Keyword Filter Toggle Selects Multiple Keywords
Each pill in the All Keywords section SHALL act as an independent toggle control for that specific
keyword's active/inactive filter state. A player SHALL be able to activate more than one keyword's
filter at the same time. A unit qualifies as matching the active filter set when it has AT LEAST
ONE currently-active keyword (a union/OR match across active keywords), not only when it has every
active keyword. This filter state SHALL NOT persist across a page reload or navigation, matching
the existing per-unit selection-filter's own non-persistence.

#### Scenario: Selecting a keyword pill activates its filter
- **WHEN** a player selects a keyword pill in the All Keywords section
- **THEN** that keyword's filter becomes active, and the pill renders in its active-control style

#### Scenario: Deselecting a keyword pill deactivates its filter
- **WHEN** a player selects an already-active keyword pill
- **THEN** that keyword's filter becomes inactive, and the pill returns to its non-active style

#### Scenario: Multiple keywords can be active simultaneously
- **WHEN** a player selects two or more distinct keyword pills without deselecting either
- **THEN** both keywords' filters remain active at the same time

#### Scenario: A unit qualifies by matching any one active keyword
- **WHEN** two or more keyword filters are active, and a given unit's Keywords section contains at
  least one but not all of the active keywords
- **THEN** that unit still qualifies as a match (per the expansion/highlight behavior below)

#### Scenario: Active filters reset on page reload
- **WHEN** a player has one or more keyword filters active and then reloads or re-navigates to
  `/LivePlay`
- **THEN** no keyword filter is active on the freshly loaded page

### Requirement: Keyword Filter Reflects Casualty State
The All Keywords section and any active keyword filter's matching/highlighting SHALL update to
reflect a casualty adjustment once the affected unit's block re-renders. If a keyword's only
carrier(s) become fully dead, that keyword SHALL be removed from the All Keywords section and any
filter that was active for it SHALL become inactive. If casualties are later reverted such that a
keyword's carrier becomes present again, that keyword SHALL reappear in the All Keywords section,
initially inactive (not automatically reactivated).

#### Scenario: A keyword drops out when its last carrier dies
- **WHEN** a player marks casualties such that every carrier of a given keyword is no longer
  present
- **THEN** that keyword's pill is removed from the All Keywords section

#### Scenario: An active filter is cleared when its keyword drops out
- **WHEN** a keyword's filter is currently active, and a casualty adjustment removes every carrier
  of that keyword
- **THEN** that keyword's filter becomes inactive along with its pill's removal

#### Scenario: A keyword reappears, inactive, after casualties are reverted
- **WHEN** a keyword had dropped out of the All Keywords section due to casualties, and a
  subsequent casualty adjustment (e.g. Reset Casualties, or restoring a model) brings a carrier of
  that keyword back to present
- **THEN** that keyword's pill reappears in the All Keywords section in its inactive style, without
  automatically reactivating its filter or re-flagging any unit on its own

#### Scenario: An unaffected active filter keeps matching after another unit's casualty update
- **WHEN** a keyword filter is active, and a casualty adjustment is made to a unit that does not
  carry that keyword
- **THEN** every unit matching that active keyword remains flagged on the Army Sheet as before

### Requirement: Value Provenance Highlight
A Statline value (M, T, Sv, W, Ld, OC, InSv), a Feel No Pain callout, or a weapon-table Attacks,
BS/WS, Strength, AP or Damage value
SHALL render as an inset tile with a corner tick whenever an ability has something to say
about it: an applied ability change, a caveat left unresolved, or a conditional effect that was not
added. The tile SHALL be amber, except that a value reached only by conditional effects that were
not added SHALL use the conditional colour. The tile SHALL be a rule sheet trigger. A value nothing
touches SHALL render plain. A Feel No Pain callout is always a trigger, styled as a callout rather
than a tile, with the same amber/conditional colour rule.

#### Scenario: An ability-modified weapon value is highlighted
- **WHEN** Helbrecht leads a Crusader Squad and Crusade of Wrath adds 1 to the Strength of the
  squad's melee weapons
- **THEN** each affected melee weapon's Strength value renders as the highlighted tile, and its AP
  value, which no ability touches, renders plain

#### Scenario: An ability-modified Statline value is highlighted
- **WHEN** Faith-Fuelled Resolve adds 1 to a Sword Brethren Squad unit's Objective Control
- **THEN** each affected run's OC value renders highlighted

#### Scenario: A caveated value is highlighted
- **WHEN** a run's invulnerable save is still caveated because its linked ability could not be
  resolved
- **THEN** that InSv value renders highlighted, the same as a modified value

#### Scenario: A value with only a not-added conditional effect is highlighted
- **WHEN** a Chaos Lord carries Chance for Glory (once per battle, +1 to the Strength, Attacks, AP
  and Damage of its melee weapons)
- **THEN** the Daemon hammer's Attacks, Strength, AP and Damage values each render highlighted in
  the conditional colour, each still showing its unmodified value

#### Scenario: Tapping a highlighted value opens its provenance popover
- **WHEN** a player taps a highlighted value
- **THEN** that value's provenance content opens in the rule sheet, per "Value Provenance Popover
  Content"

#### Scenario: A value with an applied change and a not-added effect stays amber
- **WHEN** one value is reached by an applied ability change and by a different ability's conditional
  effect that was not added
- **THEN** that value renders highlighted in amber, not the conditional colour

#### Scenario: A datasheet or wargear Feel No Pain is highlighted
- **WHEN** a run's Feel No Pain 5+ comes from its own "Feel No Pain 5+" ability, on its datasheet or
  through wargear
- **THEN** its Feel No Pain callout renders in amber showing 5+, and its provenance lists "Feel No
  Pain 5+" as the source of the value

#### Scenario: A granted Feel No Pain is highlighted
- **WHEN** an unconditional Feel No Pain 5+ grant reaches a run with no Feel No Pain
- **THEN** that run's Feel No Pain callout renders in amber showing 5+

#### Scenario: A footnoted Feel No Pain is highlighted
- **WHEN** a run's Feel No Pain is caveated because its datasheet name is "Feel No Pain 3+*" and no
  qualified Feel No Pain 3+ grant reaches it
- **THEN** its Feel No Pain callout renders in amber showing 3+

#### Scenario: A caveated value stays amber
- **WHEN** a run's invulnerable save is still caveated and no other ability reaches it
- **THEN** that InSv value renders highlighted in amber, not the conditional colour

#### Scenario: An ability-modified weapon skill is highlighted
- **WHEN** Knight Diabolus improves the Weapon Skill of the bearer's melee weapons by 1
- **THEN** each melee weapon's WS value renders as the highlighted tile showing the improved value,
  and tapping it opens provenance content listing Knight Diabolus

#### Scenario: An unselected choice-branch skill change is shown as conditional
- **WHEN** a unit has Doctrina Imperatives and no Imperative is selected
- **THEN** its ranged weapons' BS values and its melee weapons' WS values render in the conditional
  colour, each unchanged

#### Scenario: Selecting an Imperative applies only its own skill change
- **WHEN** the player selects the Protector Imperative for a unit with Doctrina Imperatives
- **THEN** its ranged weapons' BS values render highlighted in amber showing the improved value, and
  its melee weapons' WS values render plain

### Requirement: Value Provenance Popover Content
A highlighted value's provenance SHALL show a title naming the characteristic and the statline or
weapon, the original value, one line per ability that has something to say about it, and the
resulting value. Each ability line SHALL be an ability-name trigger (opening that ability's own text
in the rule sheet, per "Rule Sheet Back Stack") with the change it makes, and SHALL note the
ability's unmodelled residue when its classification records one.

#### Scenario: A modified value's popover shows original, ability and total
- **WHEN** a player taps the highlighted Strength 9 of a Power fist in Helbrecht's Crusader Squad
- **THEN** the provenance shows original 8, a Crusade of Wrath line with +1, and total 9

#### Scenario: An ability line opens the ability's text
- **WHEN** a player taps the Crusade of Wrath line inside provenance content
- **THEN** the sheet shows Crusade of Wrath's rules text, and its ‹ back control returns to the
  provenance content

#### Scenario: Residue is noted under its ability
- **WHEN** provenance content lists Faith-Fuelled Resolve, whose classification records an
  unmodelled army-construction restriction
- **THEN** that restriction renders as a note beneath the Faith-Fuelled Resolve line

#### Scenario: A resolved datasheet footnote shows the printed value as the original
- **WHEN** a player taps an Impulsor's InSv value whose footnoted datasheet save was resolved by
  Refractor Field
- **THEN** the provenance shows the printed save as the original, a Refractor Field line, and the
  resolved save as the total

### Requirement: Conditional Effects Are Shown But Not Added
A conditional effect (usage limit, turn restriction, residual condition, or choice branch) reaching
a value SHALL appear in its provenance as an ability line with its change, its condition text, and a
note that it was not added. The value shown SHALL NOT include it. Provenance holding only such lines
SHALL end with the shown value rather than a total. A conditional effect the player has activated is
not shown this way (see "Activated Effects Are Marked In Provenance").

#### Scenario: A once-per-battle effect is listed but not added
- **WHEN** a player taps the highlighted Strength 8 of a Chaos Lord's Daemon hammer
- **THEN** the provenance shows original 8, a Chance for Glory line with +1 noting once per battle
  and not added, and shown value 8

#### Scenario: A conditional effect beside an applied one
- **WHEN** one value is reached by an applied ability change and by a different ability's
  conditional effect
- **THEN** the provenance lists both lines, and its total includes only the applied change

#### Scenario: A conditional invulnerable save gives an otherwise absent save a tile
- **WHEN** a unit with no invulnerable save carries Waaagh! (5+ invulnerable save while riled up)
- **THEN** the run's InSv box shows a highlighted "–" in the conditional colour, and its
  provenance lists Waaagh! with 5+ and the condition "while the unit is riled up", not added

#### Scenario: A once-per-battle Feel No Pain gives an otherwise absent value a tile
- **WHEN** a Custodian Wardens unit with no Feel No Pain carries Living Fortress (once per battle,
  Feel No Pain 4+ until the end of the phase)
- **THEN** the Models callout area shows "Feel No Pain –" in the conditional colour, and its
  provenance lists Living Fortress with 4+, noting once per battle and not added

### Requirement: Caveated Value Popover Content
A caveated value's popover SHALL show the datasheet value and state that it may be modified by the
caveat's linked ability, as an ability-name popover trigger. It SHALL NOT show a total, since no
resolved value exists.

#### Scenario: An unresolved caveat names its ability without a total
- **WHEN** a player taps a still-caveated InSv tile whose linked ability could not be resolved
- **THEN** the popover shows the datasheet save and "may be modified by" that ability, with no total

### Requirement: Weapon Attacks Total Provenance
A weapon row's total Attacks SHALL be highlighted when any contribution carries an applied or
not-added Attacks effect. Its provenance's original SHALL be the total without ability contributions,
each ability line SHALL show its total amount with the per-model amount and model count, and the
total SHALL equal the row's displayed A. The weapon's contribution lines SHALL keep their ability
lines.

#### Scenario: A Power fist's total Attacks popover
- **WHEN** a player taps the highlighted A 8 of a Power fist carried by two Initiates with Crusade of
  Wrath applied
- **THEN** the provenance shows original 6, a Crusade of Wrath line with +2 (+1 per model, 2
  models), and total 8

#### Scenario: The breakdown still lists the ability line
- **WHEN** that Power fist's row renders
- **THEN** its contribution lines show the Initiate line (2×3) followed by the Crusade of Wrath
  (2×1) line, unchanged

#### Scenario: Selection filtering keeps the popover in step
- **WHEN** a player deselects some of a weapon's contributors and the row's displayed A is
  recomputed
- **THEN** the A provenance's original and total match the recomputed value

### Requirement: No Footnote Markers Or Flag Legends
The page SHALL NOT render footnote markers on Statline labels, weapon values or weapon names, nor any
flag-legend line or row. The value provenance popover is the only place a value's source abilities
are listed.

#### Scenario: A modified tile's label is unmarked
- **WHEN** a run's OC is modified by an ability
- **THEN** the tile's label reads "OC" with no marker, and no legend renders beneath the run

#### Scenario: A weapon with a conditional effect has no name marker
- **WHEN** a weapon is reached only by a conditional effect
- **THEN** its name renders unmarked, no legend row renders for it, and its reached values are
  highlighted instead

### Requirement: Weapon Attacks Breakdown Ability Lines
Within a weapon entry's contribution lines, a matched, non-caveated Attacks-characteristic
effect SHALL render as a separate `+ Ability` line naming its source ability (a rule sheet trigger),
in the `(Count×Amount)` notation the base lines use, additive to the line(s) it reaches. Every
rendered number SHALL be a genuine addend of the total, and a base line SHALL show its unmutated
value.

#### Scenario: A row-bound ability contribution nests under its own contributor row
- **WHEN** a weapon entry's contribution lines include one contributor whose Attacks value
  is affected by a matched, non-caveated ability reaching only that contributor
- **THEN** that ability renders as its own line nested directly under that contributor's line, one
  indent step deeper, showing the reaching Count and the resolved per-model Amount, and the
  contributor's own line still shows its base (unaffected) value

#### Scenario: A group-wide ability contribution renders once, after the breakdown's base rows
- **WHEN** a matched, non-caveated ability's effect reaches every one of a weapon entry's current
  contributors identically
- **THEN** that ability renders as a single line after the last base contributor line, at the same
  indent as the base contributor lines, not repeated under any individual contributor line

#### Scenario: A partial-reach ability contribution nests under each contributor row it reaches
- **WHEN** a matched, non-caveated ability's effect reaches some, but not all, of a weapon entry's
  current contributors
- **THEN** that ability renders nested under each of the reached contributor lines, and does not
  render under an unreached line

#### Scenario: Every rendered number is a genuine addend
- **WHEN** a weapon entry's contribution lines include both unaffected contributor lines and one
  or more ability lines
- **THEN** the entry's own aggregated total Attacks value equals the sum of every rendered
  contributor-line value and every rendered ability-line amount, with no rendered number
  itself already including another

#### Scenario: An ability affecting Strength, AP or Damage does not add a breakdown line
- **WHEN** a matched, non-caveated effect targets Strength, Armour Penetration, or Damage rather than
  Attacks
- **THEN** no contribution line renders for it; it surfaces through that value's provenance
  highlight

### Requirement: Granted Weapon Keyword Chips
A keyword an applied grant added to a weapon, or that replaced one of its own keywords, SHALL render
as an amber chip. A not-added keyword grant SHALL render as a chip in the conditional colour, after
the weapon's own chips. A grant that changed nothing (the weapon already had the keyword at an equal
or better value) SHALL render nothing extra, and the weapon's own chip SHALL render as it does today.

#### Scenario: An applied grant renders an amber chip
- **WHEN** an unconditional Lethal Hits grant reaches a weapon without Lethal Hits
- **THEN** the weapon renders a Lethal Hits chip in amber beside its own chips

#### Scenario: A not-added grant renders a conditional-colour chip
- **WHEN** a conditional Lance grant reaches a weapon without Lance
- **THEN** the weapon renders a Lance chip in the conditional colour, and the weapon's own keywords
  are otherwise unchanged

#### Scenario: A keyword the weapon already has renders once, plainly
- **WHEN** a Lethal Hits grant reaches a weapon that already has Lethal Hits
- **THEN** the weapon renders a single, plain Lethal Hits chip

#### Scenario: A better value replaces the weapon's own chip
- **WHEN** an unconditional Sustained Hits 2 grant reaches a weapon that has Sustained Hits 1
- **THEN** the weapon renders a Sustained Hits 2 chip in amber and no Sustained Hits 1 chip

#### Scenario: A not-added better value sits beside the weapon's own chip
- **WHEN** a conditional Sustained Hits 2 grant reaches a weapon that has Sustained Hits 1
- **THEN** the weapon renders its plain Sustained Hits 1 chip and a Sustained Hits 2 chip in the
  conditional colour

### Requirement: Granted Keyword Chip Popover
A granted keyword chip SHALL be a popover trigger even when its keyword has no glossary entry. Its
popover SHALL list each granting ability as an ability-name trigger, with what it replaces for a
replacing grant, or its condition and that it was not added for a not-added grant, above the
keyword's rule text when the glossary has one.

#### Scenario: An applied grant's popover names its source
- **WHEN** a player taps an amber Lethal Hits chip granted by a Detachment rule
- **THEN** the popover lists that Detachment rule as an ability-name trigger above Lethal Hits' rule
  text

#### Scenario: A replacing grant's popover says what it replaces
- **WHEN** a player taps an amber Sustained Hits 2 chip that replaced the weapon's own Sustained
  Hits 1
- **THEN** the popover lists the granting ability and that it replaces Sustained Hits 1

#### Scenario: A not-added grant's popover gives its condition
- **WHEN** a player taps a conditional-colour Lance chip
- **THEN** the popover lists the granting ability with its condition text and that it was not added

#### Scenario: A weapon's own chip popover is unchanged
- **WHEN** a player taps the plain Lethal Hits chip of a weapon that also received a redundant Lethal
  Hits grant
- **THEN** the popover shows only Lethal Hits' rule text, with no granting ability listed

### Requirement: Condition Controls In The Ability Popover
An ability's popover within a unit block SHALL show, below its unchanged rule text, an Apply section
with one control per activatable condition of that ability on that unit (per
`condition-activation`), reflecting the unit's current activation state. An ability with no
activatable condition on that unit, and every popover outside a unit block, SHALL show no Apply
section.

#### Scenario: Chance for Glory shows a switch
- **WHEN** a player opens Chance for Glory's popover in a Chaos Lord's unit block
- **THEN** below its rule text the popover shows an Apply section with one switch labelled with the
  usage limit "Once per battle", off by default

#### Scenario: A condition with text is labelled with that text
- **WHEN** an ability's activatable condition has condition text
- **THEN** its switch is labelled with that condition text

#### Scenario: The Army Header's rule popover has no controls
- **WHEN** a player opens Dark Pacts' popover from the Army Header's Rules section
- **THEN** the popover shows the rule text with no Apply section

### Requirement: Choice Conditions Render As An Option List
A choice condition allowing at most one selection SHALL render as a radio list whose first option is
"None", followed by each option's text as classified. A choice condition allowing more SHALL render
one checkbox per option, preventing more selections than its maximum.

#### Scenario: Dark Pacts renders three radio options
- **WHEN** a player opens Dark Pacts' popover in a Heretic Astartes unit block with no selection
- **THEN** the Apply section shows radio options None, [LETHAL HITS] and [SUSTAINED HITS 1], with
  None selected

#### Scenario: A multi-select group caps its selections
- **WHEN** a choice condition allows at most two selections and two are selected
- **THEN** the remaining options cannot be selected until one is cleared

### Requirement: Condition Changes Apply When The Popover Closes
A change to an Apply control SHALL be recorded immediately, and SHALL take visible effect on the unit
block when the popover holding it closes, without the change itself closing the popover.

#### Scenario: Picking a pact turns its chips amber
- **WHEN** a player selects [LETHAL HITS] in Dark Pacts' popover and then closes the popover
- **THEN** the unit's weapons show an amber Lethal Hits chip and no Sustained Hits 1 chip from Dark
  Pacts

#### Scenario: The popover stays open while changing a control
- **WHEN** a player switches Chance for Glory on
- **THEN** the popover stays open showing the switch on until the player closes it

### Requirement: Activated Effects Are Marked In Provenance
An activated effect reaching a value or keyword chip SHALL appear in its popover as an applied
ability line noting that the player activated it, and the value or chip SHALL render with the
applied (amber) highlight rather than the conditional colour.

#### Scenario: An activated Strength change is noted
- **WHEN** Chance for Glory is activated and a player taps the Daemon hammer's Strength 9
- **THEN** the popover shows original 8, a Chance for Glory line with +1 noting it was activated,
  and total 9

### Requirement: Condition Activation State Persists Across Reloads and Restarts
The page SHALL record every condition activation so that reloading the page, restarting the
browser, or the server restarting reproduces the same activations on the same browser/device, the
same guarantee made for casualty and Battle-shocked state.

#### Scenario: Reloading keeps a selected pact
- **WHEN** a player selects Lethal Hits for a unit's Dark Pacts and reloads the page
- **THEN** the unit's weapons still show the amber Lethal Hits chip and the popover shows Lethal
  Hits selected

### Requirement: Live Play Links To The Import Page
`/LivePlay` SHALL show a link to the import page at the top of the Army Sheet, above the army
header. Following it SHALL NOT change the session's list or any game state.

#### Scenario: The import link is at the top of the page
- **WHEN** a player opens the Army Sheet for an imported list
- **THEN** a link to the import page appears at its top, above the army header

#### Scenario: Following the link and coming back loses nothing
- **WHEN** a player with marked casualties follows the import link and then returns to
  `/LivePlay` without importing
- **THEN** the same list renders with the same casualties and phase/turn

### Requirement: Qualified Feel No Pain Popover Line
A Feel No Pain effect whose record names a qualifier, reaching a run, SHALL highlight that run's Feel
No Pain callout and appear in its provenance as a line naming its ability, its threshold and its
qualifier, noting that it is not included in the shown value. It SHALL NOT change the shown value.
The line SHALL be marked not added, with its condition, when the effect is also conditional and not
activated.

#### Scenario: An always-on qualified Feel No Pain
- **WHEN** a unit with Feel No Pain 6+ carries an ability classified as an unconditional Feel No
  Pain 5+ against mortal wounds
- **THEN** its callout shows "Feel No Pain 6+" in amber, and the provenance lists that ability with
  5+ and its qualifier "mortal wounds", noting it is not included in the value

#### Scenario: A qualified Feel No Pain on a unit without one
- **WHEN** a unit with no Feel No Pain carries an ability classified as an unconditional Feel No
  Pain 4+ for CHARACTER models only
- **THEN** the Models callout area shows an amber "Feel No Pain –", and the provenance lists that
  ability with 4+ and its qualifier "CHARACTER models only", noting it is not included in the value

### Requirement: Valueless Feel No Pain Entry Hidden Beside An FNP Tile
An ability named exactly "Feel No Pain", with no value, SHALL NOT be listed in a component's
abilities while a Feel No Pain callout reaches any run of that component. Otherwise it SHALL be
listed as before.

#### Scenario: Custodian Wardens with Living Fortress
- **WHEN** a Custodian Wardens unit carries a valueless "Feel No Pain" ability and Living Fortress
- **THEN** the Models callout area shows the conditional Feel No Pain callout, and the Abilities
  section lists Living Fortress but no "Feel No Pain" entry

#### Scenario: A valueless entry with nothing to show stays listed
- **WHEN** a component carries a valueless "Feel No Pain" ability and no Feel No Pain callout
  reaches its runs
- **THEN** its abilities still list "Feel No Pain"

#### Scenario: A valued Feel No Pain entry stays listed
- **WHEN** a component carries "Feel No Pain 5+" and a "Feel No Pain 5+" callout reaches its runs
- **THEN** its abilities still list "Feel No Pain 5+"

### Requirement: Unit Paging
`/LivePlay` SHALL show exactly one unit screen at a time, for one aggregate view, in the order of
"Live Play Page Lists Example Army Units". A sticky unit bar SHALL show the unit's name, its
position (e.g. "2 of 8") and ‹ › controls stepping to the previous and next unit; ‹ SHALL be inert
on the first unit and › on the last. Paging SHALL NOT reload the page or change any game state.

#### Scenario: Next shows the following unit
- **WHEN** the second of eight units is shown and the player taps ›
- **THEN** the third unit's screen is shown, and the unit bar reads "3 of 8"

#### Scenario: No previous unit before the first
- **WHEN** the first unit is shown
- **THEN** the ‹ control is inert, and tapping it changes nothing

#### Scenario: No next unit after the last
- **WHEN** the last unit is shown
- **THEN** the › control is inert, and tapping it changes nothing

#### Scenario: Paging keeps game state
- **WHEN** a player marks a casualty on one unit, pages to another unit and pages back
- **THEN** the first unit still shows that casualty, and no page reload occurred

#### Scenario: Paging keeps a unit's weapon selection
- **WHEN** a player deselects a model row on one unit, pages away and pages back without reloading
- **THEN** that model row is still deselected and the weapons are still filtered

### Requirement: Swipe Between Units
A horizontal swipe across the unit screen SHALL step to the previous or next unit exactly as ‹ and
› do, including being inert past the first and last unit. A swipe that starts on horizontally
scrollable content, or within the screen-edge area the browser reserves for its own navigation
gesture, SHALL NOT page.

#### Scenario: Swiping left shows the next unit
- **WHEN** a player swipes from right to left across the unit screen of the second of eight units
- **THEN** the third unit's screen is shown

#### Scenario: Swiping right shows the previous unit
- **WHEN** a player swipes from left to right across the unit screen of the third of eight units
- **THEN** the second unit's screen is shown

#### Scenario: A vertical scroll does not page
- **WHEN** a player scrolls the unit screen vertically with a slight sideways drift
- **THEN** the page scrolls and the same unit stays shown

### Requirement: Current Unit Kept In The URL
The page URL SHALL identify the unit shown, by its position in paging order (e.g. `#unit-3`).
Paging and swiping SHALL update it without adding a browser history entry per step. Opening
`/LivePlay` with a fragment naming a unit SHALL show that unit; with no fragment, or one naming no
unit, it SHALL show the first unit.

#### Scenario: A reload returns to the same unit
- **WHEN** a player pages to the fourth unit and reloads the page
- **THEN** the reloaded page shows the fourth unit

#### Scenario: Paging does not fill the history
- **WHEN** a player pages through three units and then uses the browser's back action
- **THEN** the browser leaves `/LivePlay` for the page visited before it, rather than stepping back
  through the units

#### Scenario: An unknown fragment shows the first unit
- **WHEN** `/LivePlay` is opened with `#unit-12` for a roster of eight units
- **THEN** the first unit is shown

### Requirement: Army Sheet
Tapping the unit name in the unit bar SHALL open the Army Sheet: a screen with, from the top, the
import link, the Army Header, the All Keywords filter, and one row per unit in paging order showing
its name and alive/initial model count, with the currently shown unit marked. Tapping a unit row
SHALL close the sheet and show that unit. The sheet SHALL offer a control that returns to the current
unit unchanged.

#### Scenario: The Army Sheet lists every unit in paging order
- **WHEN** a player opens the Army Sheet for a roster of eight units
- **THEN** it lists eight unit rows, in the same order as paging, each with its name and alive/
  initial model count

#### Scenario: Tapping a unit row jumps to it
- **WHEN** a player opens the Army Sheet while viewing the second unit and taps the sixth unit's row
- **THEN** the sheet closes and the sixth unit is shown, with the unit bar reading "6 of 8"

#### Scenario: The current unit is marked
- **WHEN** a player opens the Army Sheet while viewing the third unit
- **THEN** the third unit's row is visibly marked as the current one

#### Scenario: Closing the sheet keeps the current unit
- **WHEN** a player opens the Army Sheet and uses its return control
- **THEN** the same unit is shown as before the sheet opened

### Requirement: Keyword Filter Highlights Matching Units On The Army Sheet
While at least one keyword filter is active, each Army Sheet unit row SHALL show that unit's
combined keywords, the union across its components, with every keyword matching an active filter
flagged; a row whose unit matches no active keyword SHALL show its keywords unflagged. With no
filter active, unit rows SHALL show no keywords. A matching keyword's chip in the unit screen's own
Keywords section SHALL be flagged too, without expanding that section.

#### Scenario: Activating a filter shows keywords on every unit row
- **WHEN** a player activates the INFANTRY filter on the Army Sheet
- **THEN** every unit row shows its combined keywords, and the INFANTRY chip is flagged on each row
  that has it

#### Scenario: No active filter keeps the sheet compact
- **WHEN** no keyword filter is active
- **THEN** no unit row on the Army Sheet shows its keywords

#### Scenario: An Attached Unit row shows the union of its components' keywords
- **WHEN** a filter is active and an Attached Unit's Leader has CHARACTER and its Bodyguard does not
- **THEN** that unit's row shows CHARACTER among its keywords

#### Scenario: The unit screen flags a matching chip without expanding
- **WHEN** the INFANTRY filter is active and the player views a unit with INFANTRY whose Keywords
  section is collapsed
- **THEN** the Keywords section stays collapsed, and when expanded its INFANTRY chip is flagged

### Requirement: Rule Sheet
Every popover this capability describes (rule and ability text, value provenance, granted keyword
chips) SHALL be presented in one bottom sheet, anchored to the bottom of the viewport, at full width
and scrolling within itself when its content is taller than the sheet allows. At most one sheet
SHALL be open at a time. While it is open, the page behind it SHALL render dimmed. A sheet opened
from a unit's ability row or an Army Sheet rule row SHALL name where that ability or rule comes
from in full above its text, since the row's tag may be cut short: the row's model or component,
"Whole unit" for an ability with no single component, "Army rule", or "Detachment rule" with the
Detachment's name.

#### Scenario: A rule's sheet names its Detachment in full
- **WHEN** a player taps the "Purge and Sanctify" row, tagged with a cut-short "Fist of the
  God-Emperor"
- **THEN** the sheet's title is "Purge and Sanctify" and above its text it reads "Detachment rule ·
  Fist of the God-Emperor"

#### Scenario: Tapping an ability opens the bottom sheet
- **WHEN** a player taps an ability row
- **THEN** a sheet rises from the bottom of the viewport showing that ability, and the unit screen
  behind it renders dimmed

#### Scenario: A provenance tile uses the same sheet
- **WHEN** a player taps a highlighted Strength value
- **THEN** its provenance content opens in the same bottom sheet

#### Scenario: Long content scrolls inside the sheet
- **WHEN** a rule's text is taller than the sheet's maximum height
- **THEN** the sheet's content scrolls while its title bar stays visible

### Requirement: Rule Sheet Back Stack
Within the open sheet, a resolved `[BRACKET]` reference SHALL be an interactive trigger unless it
resolves to a rule already in the sheet's current stack, in which case it SHALL be treated as an
unresolved token. Tapping a trigger, including an ability line in provenance content, SHALL replace
the sheet's content with the referenced entry and push it onto the stack. The title bar SHALL show a
‹ back control whenever the stack holds a previous entry, returning to it.

#### Scenario: A reference replaces the sheet's content
- **WHEN** a player taps `[PRECISION]` while reading a Detachment rule in the sheet
- **THEN** the sheet shows the "Precision" rule, with a ‹ back control in its title bar

#### Scenario: Back returns to the previous entry
- **WHEN** a player has opened `[PRECISION]` from a Detachment rule and taps ‹
- **THEN** the sheet shows the Detachment rule again, with no ‹ control

#### Scenario: Two levels of drill-down
- **WHEN** a player opens a provenance sheet, taps its Crusade of Wrath line, then taps a reference
  inside Crusade of Wrath's text
- **THEN** the sheet shows that reference, and two taps on ‹ return to Crusade of Wrath and then to
  the provenance content

#### Scenario: An unresolved reference is not interactive
- **WHEN** the sheet's text contains a `[BRACKET]` token with no matching glossary entry
- **THEN** that token is not an interactive trigger

#### Scenario: A self-referencing rule's reference to itself is not interactive
- **WHEN** the sheet shows a rule whose own text contains a `[BRACKET]` reference resolving back to
  that same rule (as "Sustained Hits", "Anti" and "Cleave" do), or to any rule earlier in the stack
- **THEN** that reference is not an interactive trigger

### Requirement: Models Section Rows
The Models section SHALL list the view's `Statlines` in order, grouped under one band per component
naming it. Consecutive same-component entries with an identical Statline value (M/T/Sv/W/Ld/Oc,
InSv and FNP) form a run. Each entry row SHALL show its name and remaining/initial count on one line;
a run of one entry SHALL show M, T, Sv, W, Ld, OC and InSv on a second line of that entry's row,
under its name, so a long name never narrows the stats; a run of several SHALL show them once, on a
shared stats row below its entries' rows. Each stat SHALL render as a box with its label stacked
above its value; the section has no separate row of column headings.

#### Scenario: A squad leader lists apart from the models it leads
- **WHEN** a Plague Marines unit has a Plague Champion and nine Plague Marines across six loadouts
  (per "Model Lines From Model-Type Counts" in warmind-roster-import)
- **THEN** the Models section shows "Plague Champion" 1/1 and "Plague Marine" 9/9, the latter with
  one loadout line per loadout, then one shared stats row

#### Scenario: Squad with a distinct sergeant statline sharing the same values
- **WHEN** a unit's aggregate view contains two consecutive same-component statline entries with
  identical values but different names (e.g. "Sword Brother" and "Initiate", both Sv3+)
- **THEN** the Models section shows two entry rows, one per name and each with its own
  remaining/initial count, followed by one shared stats row

#### Scenario: Statlines with differing values stay on separate rows
- **WHEN** three consecutive same-component entries have the first two sharing a value and the
  third differing (Sword Brother and Initiate at Sv3+, then Neophyte at Sv4+)
- **THEN** the first two render above one shared stats row, and Neophyte renders as its own row with
  its stats under its name

#### Scenario: A component boundary breaks the run even when values match
- **WHEN** an AttachedUnit's last Attached-unit entry and its first Bodyguard entry are adjacent and
  share an identical value
- **THEN** they render as two runs, each under its own component band

#### Scenario: A statline with no value-equal neighbour shows its stats on its own row
- **WHEN** an entry's Statline value differs from both neighbours'
- **THEN** it renders as one row showing its name and remaining/initial count, with its stats on the
  line under the name

#### Scenario: Runs differing only in Feel No Pain stay separate
- **WHEN** two consecutive same-component entries share M/T/Sv/W/Ld/Oc and invulnerable save but
  only one has a Feel No Pain
- **THEN** they render as two separate runs

#### Scenario: Each component has its own band
- **WHEN** an AttachedUnit has a Leader and a Bodyguard
- **THEN** the Models section shows a band naming the Leader above its rows and a band naming the
  Bodyguard above its rows

### Requirement: Invulnerable Save Column
A run's invulnerable save SHALL render as the InSv box of its stats, labelled "InSv" like the other
stat boxes:
- A uniform, non-caveated save renders one value with no attack-type indicator.
- A save restricted to one attack type renders that value with an indicator for that type.
- Two differing non-zero values render stacked, ranged above melee, each with its indicator.
- A caveated save renders its kept value as a highlight.
- No save renders "–".

#### Scenario: Invulnerable save renders when present
- **WHEN** a run has a non-caveated invulnerable save whose melee and ranged values are equal and
  non-zero
- **THEN** its InSv box shows that single value with no attack-type indicator

#### Scenario: Invulnerable save shows a dash when absent
- **WHEN** a run's invulnerable save is 0 for both melee and ranged and no ability reaches it
- **THEN** its InSv box shows a plain "–"

#### Scenario: Melee-only invulnerable save renders with a melee-specific indicator
- **WHEN** a run's save has a ranged value of 0 and a non-zero melee value
- **THEN** its InSv box shows the melee value with an indicator for melee attacks only

#### Scenario: Ranged-only invulnerable save renders with a ranged-specific indicator
- **WHEN** a run's save has a melee value of 0 and a non-zero ranged value
- **THEN** its InSv box shows the ranged value with an indicator for ranged attacks only

#### Scenario: Differing melee and ranged values render distinctly
- **WHEN** a run's save has two differing non-zero values
- **THEN** its InSv box shows both values stacked, ranged above melee, each with its own
  attack-type indicator

#### Scenario: Caveated invulnerable save renders as a highlight
- **WHEN** a run's invulnerable save is caveated
- **THEN** its InSv box shows the kept value as a value provenance highlight whose sheet names the
  caveat's ability

### Requirement: Loadout Lines
A statline entry with more than one loadout SHALL list each loadout as a line indented under the
entry's row, with its own remaining/initial count and a label made of the weapons and then ability
names that distinguish it: each loadout's lists minus the multiset intersection shared by every
loadout of that entry. A loadout with nothing distinguishing SHALL show its `DisplayName`. An entry
with one loadout SHALL show no loadout lines.

#### Scenario: Loadout breakdown lists every contributing model-line
- **WHEN** an entry has two loadouts carrying `[Bolt pistol, Heavy Bolt pistol, Power fist]` and
  `[Bolt pistol, Heavy Bolt pistol, Astartes chainsword]`
- **THEN** the entry shows two loadout lines labelled "Power fist" and "Astartes chainsword", each
  with its own remaining/initial count

#### Scenario: Shared weapons need not be contiguous or equally ordered to be excluded
- **WHEN** an entry's loadouts carry `[Bolt pistol, Chainsword, Frag grenades]` and `[Chainsword,
  Plasma pistol, Frag grenades]`
- **THEN** their labels are "Bolt pistol" and "Plasma pistol"

#### Scenario: A loadout keeps its genuinely-extra copy of an otherwise-shared weapon
- **WHEN** one loadout carries two copies of a weapon and its sibling carries one copy
- **THEN** the loadout carrying two copies still shows one copy in its label

#### Scenario: Loadout label falls back to a distinguishing ability when weapons don't distinguish
- **WHEN** two loadouts carry identical weapons, one carries a "Vexilla" ability the other lacks,
  and neither `DisplayName` differs from the entry's `StatlineName`
- **THEN** the loadout without the ability is labelled with its `DisplayName` and the other is
  labelled "Vexilla"

#### Scenario: A loadout with nothing distinguishing it in either weapons or abilities falls back to its own DisplayName
- **WHEN** two loadouts share every weapon and ability and have the `DisplayName`s "Plague
  Champion" and "Plague Marine w/ boltgun"
- **THEN** they are labelled "Plague Champion" and "Plague Marine w/ boltgun"

#### Scenario: A loadout with no DisplayName of its own falls back to the bare statline name
- **WHEN** two loadouts share every weapon and ability and their `DisplayName`s equal the entry's
  `StatlineName`
- **THEN** both are labelled with that `StatlineName`, not left blank

#### Scenario: Single-loadout entry has no redundant breakdown row
- **WHEN** an entry has exactly one loadout
- **THEN** it shows no loadout lines

### Requirement: Model Row Selection Toggles
Each entry row and loadout line SHALL be a selection toggle in the unit's shared selection state
(see "Selection-Scoped Weapon Filtering"). A multi-loadout entry SHALL show fully selected, fully
deselected or partial, derived from its loadouts. A loadout line toggles only itself; an entry row
selects all its loadouts unless fully selected, else deselects all. Toggles stay available at a
remaining count of 0.

#### Scenario: Deselecting one loadout leaves its statline in a partial state
- **WHEN** an entry has two selected loadouts and the player deselects one
- **THEN** the entry shows the partial state, and the other loadout stays selected

#### Scenario: Activating a partial or fully-deselected statline selects all of its loadouts
- **WHEN** an entry is partial or fully deselected and the player activates its row
- **THEN** every one of its loadouts becomes selected

#### Scenario: Activating a fully-selected statline deselects all of its loadouts
- **WHEN** an entry is fully selected and the player activates its row
- **THEN** every one of its loadouts becomes deselected

#### Scenario: A single-loadout entry toggles directly
- **WHEN** an entry has one loadout and the player activates its row
- **THEN** it toggles between fully selected and fully deselected

#### Scenario: A fully-dead entry can still be toggled
- **WHEN** an entry's remaining count is 0 and the player activates its row
- **THEN** its selection state changes, though it contributes nothing to any weapon total

### Requirement: Stats Hide For Deselected Or Dead Runs
A run's stats (on its shared stats row, or on a one-entry run's own row) SHALL hide and give up their
space, leaving entry names, counts and loadout lines, while every entry in the run is fully deselected or every entry is
fully dead. Deselection is client-side and reverses on reselecting any entry; deadness is known when
the server renders, so a dead run SHALL render with its stats hidden and reverse only when a count
rises above 0.

#### Scenario: A single-entry run collapses when its one entry is fully deselected
- **WHEN** a run has one entry (e.g. Helbrecht) and the player deselects it
- **THEN** its stats hide, leaving its name and count

#### Scenario: A multi-entry run stays expanded while any of its entries is still selected
- **WHEN** a run has two entries and the player deselects only one
- **THEN** the shared stats row stays visible

#### Scenario: Deselecting one loadout of a multi-loadout entry does not collapse that entry's run
- **WHEN** an entry has two loadouts and the player deselects only one
- **THEN** the run's stats stay visible, since a partial entry is not fully deselected

#### Scenario: Reselecting any entry in a collapsed run expands it immediately
- **WHEN** a run's stats are hidden because every entry is fully deselected, and the player
  reselects one entry or loadout
- **THEN** the run's stats show again immediately

#### Scenario: A run collapses once every entry in it is fully dead
- **WHEN** every entry in a run has a remaining count of 0
- **THEN** the run's stats hide, and each entry row shows 0 against its initial count

#### Scenario: A fully-dead run is collapsed by default after a reload
- **WHEN** a player reloads the page after every entry in a run reached 0
- **THEN** the run's stats render already hidden

#### Scenario: Reselecting a fully-dead entry does not expand its run
- **WHEN** a run's stats are hidden because every entry is dead and the player toggles an entry's
  selection
- **THEN** the selection changes but the stats stay hidden

#### Scenario: Reverting a casualty on the last entry of a fully-dead run expands it again
- **WHEN** a dead run's entry has its remaining count raised above 0
- **THEN** the run's stats show again

#### Scenario: A run with one dead and one living entry does not collapse
- **WHEN** a run has one dead entry and one living, selected entry
- **THEN** the run's stats stay visible

### Requirement: Abilities Section Rendering
The Abilities section SHALL list each ability entry of the view once, as a row with a source tag, its
name and a one-line preview of its text (markup shown as plain text, truncated with an ellipsis).
Component-less abilities come first, tagged "All"; then each component's in Models order, Model-
scoped before Unit-scoped, tagged with the component's name, or the entry's name when row-bound.
Tapping a row SHALL open the rule sheet; a row SHALL NOT expand in place.

#### Scenario: An ability row shows its tag, name and preview
- **WHEN** a Marshal leads a Crusader Squad and carries Inspirational Exemplar
- **THEN** the Abilities section shows a row tagged with the Marshal's component name, named
  "Inspirational Exemplar", with the first line of its text beneath the name

#### Scenario: An Army Rule ability is tagged All and listed first
- **WHEN** a unit carries an Army Rule-origin ability belonging to no single component
- **THEN** it is listed above every component's abilities, tagged "All"

#### Scenario: A row-bound ability is tagged with its entry
- **WHEN** an ability is bound to the "Sword Brother" statline entry
- **THEN** its row is tagged "Sword Brother"

#### Scenario: Tapping an ability row opens the sheet, not an inline expansion
- **WHEN** a player taps an ability row
- **THEN** the rule sheet opens with that ability's text, and the row itself does not change height

#### Scenario: Model-scoped abilities precede Unit-scoped ones within a component
- **WHEN** a component has a Model-scoped and a Unit-scoped ability
- **THEN** the Model-scoped ability's row comes first

### Requirement: Ability Rows Follow Their Source's Liveness
An ability row SHALL render dimmed once every model-line it belongs to has a remaining count of 0:
its own entry's for a row-bound ability, its component's for a component-wide one, and every
contributing component's for a component-less one. It SHALL return to normal when any of them rises
above 0. The weapon selection SHALL NOT affect ability rows.

#### Scenario: A dead Leader's abilities dim
- **WHEN** a player marks the Marshal of a Crusader Squad as destroyed
- **THEN** every ability row tagged with the Marshal renders dimmed, and the squad's rows do not

#### Scenario: A component-less ability stays normal while any contributor lives
- **WHEN** an Army Rule ability is contributed by a Leader and a Bodyguard, and only the Leader is
  destroyed
- **THEN** its row renders normally

#### Scenario: Deselecting a model row leaves abilities alone
- **WHEN** a player deselects the Marshal's model row
- **THEN** the Marshal's ability rows render normally

### Requirement: Feel No Pain Callout
Feel No Pain SHALL render in a callout area directly under the Models section's header, never as a
statline value. Runs with the same Feel No Pain and provenance SHALL share one callout, "Feel No Pain
5+" (or "Feel No Pain –" when highlighted with no value), prefixed with the component's name when
it reaches only part of the unit, or with the entry's name when only part of a component. The
callout area SHALL render only when it holds a callout.

#### Scenario: A whole-unit Feel No Pain has no prefix
- **WHEN** every run of a Poxwalkers unit has Feel No Pain 5+ from its datasheet ability
- **THEN** the Models callout area shows one callout "Feel No Pain 5+"

#### Scenario: A Leader-only Feel No Pain is prefixed with the Leader
- **WHEN** only the Leader of an Attached Unit has Feel No Pain 4+
- **THEN** the callout reads "Leader name: Feel No Pain 4+", using that component's name

#### Scenario: A wargear Feel No Pain on one entry is prefixed with that entry
- **WHEN** one model-line of a Bodyguard carries Feel No Pain 4+ through its wargear
- **THEN** the callout is prefixed with that entry's name

#### Scenario: No Feel No Pain, no callout area
- **WHEN** no run has a Feel No Pain and no ability reaches one
- **THEN** the Models section renders no callout area

#### Scenario: The callout is a provenance trigger
- **WHEN** a player taps a Feel No Pain callout
- **THEN** the rule sheet opens with that Feel No Pain's provenance content

#### Scenario: A callout dims when its source is gone
- **WHEN** every model-line a prefixed Feel No Pain callout reaches has a remaining count of 0
- **THEN** that callout renders dimmed

### Requirement: Weapon Sections And Columns
Weapons SHALL be split into a Ranged section before a Melee section by `Profile.Type`, a section with
no entries omitted, each ordered by descending expected `TotalAttacks`. Each row SHALL show the
composite name, its keyword chips (`Profile.KeywordsText` tokens, then not-added grants), the
total Attacks, Skill, Strength, AP and Damage; Ranged rows also show Range. A row SHALL NOT show a
raw per-model Attacks value beside a model count, except in its contribution lines.

#### Scenario: Ranged weapons show their Range value
- **WHEN** a unit screen renders its Ranged Weapons section
- **THEN** each row shows that weapon's Range value

#### Scenario: Melee weapons omit the Range column
- **WHEN** a unit screen renders its Melee Weapons section
- **THEN** no row shows a Range value or column, since it would always read "Melee"

#### Scenario: Ranged weapons render before Melee weapons
- **WHEN** a unit's aggregate view has both Ranged- and Melee-typed weapon entries
- **THEN** the Ranged section precedes the Melee section

#### Scenario: A unit with only one weapon type omits the other section
- **WHEN** a unit's aggregate view has weapon entries of only one `WeaponType`
- **THEN** only the matching section renders, with no empty section for the absent type

#### Scenario: Weapons within a section are ordered by descending expected attacks
- **WHEN** a section has two weapon entries whose `TotalAttacks` expected values differ (e.g. a
  fixed value of `12` and a dice expression `D6`)
- **THEN** the entry with the higher expected value renders above the other

#### Scenario: Ability tags render inline next to the weapon name
- **WHEN** a weapon entry's `Profile.KeywordsText` has more than one token (e.g. `"Torrent"`,
  `"Pistol"`, and `"Ignores Cover"`, or a token this system has never seen before)
- **THEN** the row shows one separate chip per token, beneath the weapon's name, showing that
  token's exact source text, never one joined chip and never omitting an unrecognised token

#### Scenario: A keyword chip with no matching glossary entry is not interactive
- **WHEN** a weapon keyword chip's tag text has no matching glossary entry (per `rules-glossary`'s
  "Glossary Lookup By Normalized Name Or Alias" requirement)
- **THEN** the chip still shows that keyword's text, but is not an interactive trigger

#### Scenario: A weapon entry merged from differently-named weapons renders its composite name
- **WHEN** a weapon entry was merged from weapons named "Bolt rifle" and "Combat rifle"
- **THEN** the row's name is "Bolt rifle and Combat rifle"

### Requirement: Weapon Contribution Lines
When the unit has more than one `ModelLine`, or the weapon entry carries a recorded Attacks Effect
amount, each weapon row SHALL show its contributions beneath its name as compact lines, folded by
default: the weapon's name SHALL be a toggle that unfolds and folds them, and a weapon with no
contribution lines SHALL have a plain name. A weapon unfolded before its unit re-renders (a casualty,
a phase change) SHALL stay unfolded. Contributions group by `(ComponentName, StatlineName)`; a group whose
contributions share `PerModelAttacks` and recorded Attacks amounts shows one line,
`name (count×A)`, whose count covers only its selected contributions; otherwise each `ModelLine` gets its own line.
A line's name SHALL be its entry's `StatlineName`, the name its Models entry row shows, never a
list of the loadout's weapons or wargear: the row already names the weapon. Each contribution
line and `+ Ability` line SHALL show its share of the row's Attacks total in the A column, so the
lines visibly add up to the total.

#### Scenario: Tapping a weapon name unfolds its contribution lines
- **WHEN** a unit has several `ModelLine`s and the player taps a weapon's name
- **THEN** that weapon's contribution lines appear beneath it, and tapping the name again folds them

#### Scenario: Contribution subtotals sit under the A column
- **WHEN** a Boltgun row totals 10 Attacks from a Plague Champion (1×2) and Plague Marines (4×2)
- **THEN** the lines read "Plague Champion (1×2)" with 2 under A and "Plague Marine (4×2)" with 8
  under A

#### Scenario: A per-loadout line names the model, not its other weapons
- **WHEN** one Initiate loadout (of several) carries a Bolt Rifle
- **THEN** the Bolt Rifle row's contribution line reads "Initiate (1×2)", not "Initiate w/ Bolt
  Rifle - Focused Fire, Bolt Rifle - Saturation 1×2"

#### Scenario: Weapon count reflects aggregation across components
- **WHEN** a weapon entry's total Attacks was built from contributions with different per-model
  Attacks values
- **THEN** the row's A column shows only the aggregated total, and each contribution's count and
  per-model Attacks appear only in its contribution lines

#### Scenario: A single contribution still renders as one line
- **WHEN** a weapon entry has exactly one contribution and the unit has more than one `ModelLine`
- **THEN** the row shows one contribution line naming that contribution, e.g. "Marshal (1×1)"

#### Scenario: No contribution lines when the unit has only one ModelLine
- **WHEN** a unit has exactly one `ModelLine` and a weapon entry carries no recorded Attacks Effect
  amount
- **THEN** that weapon row shows no contribution lines

#### Scenario: A recorded Attacks amount shows lines on a single-ModelLine unit
- **WHEN** a unit has exactly one `ModelLine` and a weapon entry carries a recorded Attacks Effect
  amount
- **THEN** that row shows its contribution line and the ability's `+ Ability` line

#### Scenario: Uniform contributions within a group collapse to one line
- **WHEN** a group's contributions share `PerModelAttacks`, recorded Attacks amounts and selection
  state
- **THEN** the group renders as one line with its name, summed count and shared per-model Attacks

#### Scenario: Disagreeing contributions within a group render separately
- **WHEN** a group's contributions do not all share the same `PerModelAttacks`
- **THEN** each contributing model-line renders as its own line with its own count and per-model
  Attacks

#### Scenario: A recorded Attacks amount splits a group from an otherwise-identical sibling
- **WHEN** two contributions in one group share a base `PerModelAttacks` and only one has a
  recorded Attacks Effect amount
- **THEN** each renders as its own line, and the affected one's ability line nests beneath it (per
  "Weapon Attacks Breakdown Ability Lines")

#### Scenario: Contribution lines are visually secondary
- **WHEN** a weapon row renders contribution lines
- **THEN** they render smaller and dimmer than the weapon name, as rows under the weapon's name and
  chips, indented, with nothing in any stat column but A

### Requirement: Weapon Rows Follow The Selection
A weapon row SHALL render while at least one of its contributions belongs to a selected statline or
loadout, with its Attacks total and contribution lines computed from selected contributions only;
otherwise it SHALL NOT render. A deselected contribution SHALL be omitted from the lines, not shown
inert. A section's header SHALL show a "filtered" indicator exactly when the selection hides or
resizes at least one of that section's own rows.

#### Scenario: A weapon entry disappears when none of its contributions are selected
- **WHEN** every contribution of a weapon entry belongs to a deselected statline or loadout
- **THEN** that row does not render in its section

#### Scenario: A weapon entry's total recomputes when only some of its contributions are selected
- **WHEN** Crusader Squad's Bolt Pistol totals 10 Attacks across Neophyte, both Initiate loadouts and
  the attached Crusade Ancient, and only the Power-fist-armed Initiate loadout is deselected
- **THEN** the row stays visible with its total dropping from 10 to 8

#### Scenario: A deselected contribution's line disappears rather than rendering inert
- **WHEN** a group contains a deselected contribution alongside selected ones
- **THEN** the deselected contribution's line is absent, not struck through or greyed out

#### Scenario: A merged line counts only its selected contributions
- **WHEN** the Bolt Pistol "Initiate" group's Power-fist-armed loadout (2 models) is deselected while
  the Astartes-chainsword-armed loadout (3 models) stays selected
- **THEN** the group still shows one line, now "Initiate (3×1)" with 3 under A

#### Scenario: A weapon section shows a filtered indicator only when it is itself affected
- **WHEN** the current selection hides or resizes a Ranged row but no Melee row
- **THEN** the Ranged Weapons header shows the filtered indicator and the Melee Weapons header does
  not
