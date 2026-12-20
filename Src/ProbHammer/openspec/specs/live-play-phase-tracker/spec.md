# live-play-phase-tracker Specification

## Purpose

Gives `/LivePlay` a genuine server-side notion of the current turn and phase of the battle round,
so this and future features can rely on it, and uses it to reduce on-screen clutter by driving
which of each unit block's own sections open by default.

## Requirements

### Requirement: Phase/Turn Selection Is Genuine Server-Side State
The current phase/turn selection SHALL be recorded as server-side state (not merely client-side
browser storage), associated with the same session as the player's imported army list, so that any
`/LivePlay` server-side rendering — including future capabilities — can read the current selection.
The selection SHALL persist across an ordinary page reload for as long as that session remains
valid. A session whose imported army list has been lost (e.g. session expiry, an application
restart, or a browser restart that does not carry the session forward — the same conditions under
which `live-play-view`'s "Live Play Redirects Without An Active Import" requirement already sends
the player back to the import page) SHALL also lose its recorded phase/turn selection; a fresh
import begins again at the default selection.

#### Scenario: Reloading the page preserves the current selection
- **WHEN** a player selects Their Turn / Charge and then reloads the page within the same session
- **THEN** the reloaded page still shows Their Turn / Charge as the current selection

#### Scenario: A lost session resets the selection to default
- **WHEN** a player's session has expired or the server has restarted, and the player re-imports
  their army list
- **THEN** the newly started session's phase/turn selection is the default (My Turn / Command),
  independent of whatever was selected before the session was lost

### Requirement: An Unrelated Unit-Block Re-Render Does Not Reset Section Disclosure
A unit block's Models, Abilities, Ranged Weapons, Melee Weapons, and Keywords sections' current
expanded/collapsed state SHALL be unaffected by a re-render triggered by something other than a
phase/turn selection change (e.g. a casualty or unit-status adjustment on that same unit),
regardless of whether that state came from the current selection's Forced set or from a section left
untouched by it.

#### Scenario: A casualty adjustment does not reset any section's disclosure state
- **WHEN** a unit block's sections are in some combination of expanded/collapsed states (from the
  current phase/turn selection, an earlier selection's leftover state, or a manual toggle), and a
  player marks a casualty on that same unit
- **THEN** every one of that unit block's sections renders in the exact same expanded/collapsed
  state after the casualty-triggered re-render as immediately before it

### Requirement: No Rules Interpretation
The phase/turn selection SHALL only reflect what the player asserts and SHALL only affect which
existing sections default open or closed. It SHALL NOT gate, trigger, compute, or auto-apply any
change to a unit's statline, weapon, ability, casualty, half-strength, Battle-shocked, or condition
activation state.

#### Scenario: Selecting a phase/turn cell changes no game data
- **WHEN** a player selects any phase/turn cell
- **THEN** no unit's Statline values, weapon totals, abilities, casualty counts, half-strength
  status, or Battle-shocked status change as a result — only section disclosure state changes

#### Scenario: Re-rendered unit blocks keep recorded state after a phase change
- **WHEN** a player has marked casualties, set a Battle-shocked status and activated a condition,
  and then selects a phase/turn cell
- **THEN** every re-rendered unit block still shows those casualties, that status and that
  activation

### Requirement: Phase/Turn Selector In The Unit Bar
`/LivePlay` SHALL render exactly one phase/turn selector, in the sticky unit bar beneath the unit
name, staying visible while the unit screen scrolls and when paging. It SHALL show a turn control
(My Turn or Their Turn, swapped on tap) and five phase cells (Command, Movement, Shooting, Charge,
Fight). The selection is always one turn and one phase; a session with none recorded SHALL default
to My Turn / Command.

#### Scenario: One selector in the unit bar
- **WHEN** a player navigates to `/LivePlay` with a roster of several units
- **THEN** exactly one selector renders, in the unit bar, with a turn control and five phase cells

#### Scenario: The selector stays put while paging
- **WHEN** a player pages from one unit to the next
- **THEN** the selector stays in the unit bar with the same selection

#### Scenario: A session with no prior selection defaults to My Turn / Command Phase
- **WHEN** `/LivePlay` is opened in a session that has never recorded a phase/turn selection
- **THEN** the turn control shows My Turn and the Command cell renders as selected

#### Scenario: Tapping a phase selects it in the current turn
- **WHEN** the selection is My Turn / Command and the player taps the Shooting cell
- **THEN** the selection becomes My Turn / Shooting, and Command no longer renders as selected

#### Scenario: Tapping the turn control swaps the turn and keeps the phase
- **WHEN** the selection is My Turn / Fight and the player taps the turn control
- **THEN** the selection becomes Their Turn / Fight

#### Scenario: A stored turn-only selection falls back to Command
- **WHEN** a session recorded a turn with no phase before this change (a row-label selection)
- **THEN** the page treats it as that turn's Command phase

### Requirement: Section Defaults By Turn And Phase
Each unit block's Models, Ranged Weapons, Melee Weapons and Keywords sections SHALL have an
**Expanded** set and a **Forced** set (a superset of Expanded) per selection, as tabled below. The
Abilities section is never Forced. A Forced section renders expanded if also Expanded, else
collapsed; a section outside the Forced set keeps its most recent state.

| Selection | Expanded | Forced |
|---|---|---|
| My Turn / Command, Movement or Charge | Models | Models |
| My Turn / Shooting | Models, Ranged | Models, Ranged, Melee |
| My Turn / Fight | Models, Melee | Models, Melee, Ranged |
| Their Turn / Command, Movement, Shooting or Charge | Models | Models, Ranged, Melee, Keywords |
| Their Turn / Fight | Models, Melee | Models, Ranged, Melee, Keywords |

#### Scenario: Models is open in every phase
- **WHEN** any phase/turn selection is made
- **THEN** every unit block's Models section is in the Forced and Expanded sets, so it renders open

#### Scenario: My Turn Command/Movement/Charge force only Models
- **WHEN** the selection is My Turn / Command, My Turn / Movement, or My Turn / Charge
- **THEN** only Models is in the Forced set; Ranged, Melee and Keywords are not Forced

#### Scenario: My Turn Shooting expands Ranged and forces Melee closed
- **WHEN** the selection is My Turn / Shooting
- **THEN** Models and Ranged Weapons are Forced and expanded, Melee Weapons is Forced and
  collapsed, and Keywords is not Forced

#### Scenario: My Turn Fight expands Melee and forces Ranged closed
- **WHEN** the selection is My Turn / Fight
- **THEN** Models and Melee Weapons are Forced and expanded, Ranged Weapons is Forced and
  collapsed, and Keywords is not Forced

#### Scenario: Any Their Turn phase before Fight forces all four sections
- **WHEN** the selection is Their Turn / Command, Movement, Shooting or Charge
- **THEN** all four sections are Forced; only Models is Expanded

#### Scenario: Their Turn Fight forces all four sections and expands Melee too
- **WHEN** the selection is Their Turn / Fight
- **THEN** all four sections are Forced; Models and Melee Weapons are Expanded

#### Scenario: The Abilities section is never forced
- **WHEN** a player has collapsed a unit's Abilities section and then selects any phase
- **THEN** the Abilities section stays collapsed

#### Scenario: The Army Sheet's sections are untouched
- **WHEN** any phase/turn selection is made
- **THEN** the Army Sheet's Rules and All Keywords sections keep their own expanded/collapsed state

### Requirement: Phase Change Applies Only The Forced Sections
Selecting a different turn or phase SHALL set, for every unit block, only the sections in the new
selection's Forced set to their dictated state, overriding any manual toggle of those sections.
Every other section SHALL stay exactly as it was, whether that state came from an earlier selection,
a manual toggle or the section's default.

#### Scenario: Switching to a Their Turn phase overrides a manual toggle on a forced section
- **WHEN** a player manually expands a unit's Ranged Weapons section and then selects any Their Turn
  phase
- **THEN** that Ranged Weapons section collapses

#### Scenario: My Turn Command leaves a manually-expanded Keywords section alone
- **WHEN** a player manually expands a unit's Keywords section and then selects My Turn / Command
- **THEN** that Keywords section stays expanded

#### Scenario: Switching between two My Turn phases can leave a section exactly as it was
- **WHEN** a unit's Ranged Weapons section is expanded from an earlier My Turn / Shooting selection
  and the player selects My Turn / Charge
- **THEN** that Ranged Weapons section stays expanded

#### Scenario: A manual collapse of Models lasts until the next selection
- **WHEN** a player collapses a unit's Models section and then selects another phase
- **THEN** the Models section opens again, since every selection Forces it expanded
