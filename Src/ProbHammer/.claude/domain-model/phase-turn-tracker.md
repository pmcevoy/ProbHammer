# Phase/Turn Tracker

Full requirements: `openspec/changes/live-play-phase-turn-tracker/`, reshaped by
`live-play-portrait-redesign`. A player-set phase/turn control in `/LivePlay`'s sticky unit bar,
plus a section-relevance table that drives which of each unit screen's Models/Ranged/Melee/Keywords
sections open by default. Abilities is never driven (it starts open). No rules interpretation: the
tracker only reflects what the player asserts and only reorganizes existing content.

```
ProbHammer.Core.Domain.Roster.GameTurn = Mine | Theirs
ProbHammer.Core.Domain.Roster.GamePhase = Command | Movement | Shooting | Charge | Fight
PhaseTurnSelection(GameTurn Turn, GamePhase? Phase)   // Domain/Roster/PhaseTurnSelection.cs - see
                                       // record's own doc comment. Placed in Domain.Roster (not
                                       // ProbHammer.Web) specifically so a future Core-level
                                       // capability (e.g. phase/turn-aware ability highlighting) can
                                       // consume it directly with no rework - this record holds only
                                       // the raw asserted value.

IPhaseTurnStore / PhaseTurnStore      // ProbHammer.Web/Services/PhaseTurnStore.cs - see interface's
                                       // own doc comment. Registered as a singleton alongside
                                       // ISessionArmyListStore. Rides the same non-persistent
                                       // session backing that store already does - a lost session
                                       // (see live-play-view's "Live Play Redirects Without An
                                       // Active Import") loses the recorded selection too, an
                                       // accepted, matching limitation rather than a new one.
```

**Section-relevance table** (`ProbHammer.Web.Pages.LivePlayModel`, not `ProbHammer.Core` - the
section names are this page's own concept):

```
UnitBlockSection = Models | Abilities | Ranged | Melee | Keywords   // LivePlay.cshtml.cs
LivePlayModel.Normalize(PhaseTurnSelection?) -> PhaseTurnSelection
                                       // null -> My Turn / Command; a stored turn with no phase
                                       // (a row-label selection from before the unit bar) reads as
                                       // that turn's Command phase. Applied on load and on save.
LivePlayModel.ExpandedSections(selection) // Models always; + Ranged in My Turn / Shooting;
                                       // + Melee in either turn's Fight.
LivePlayModel.ForcedSections(selection)   // a superset of Expanded: Their Turn forces Models,
                                       // Ranged, Melee, Keywords; My Turn Shooting/Fight force
                                       // Models, Ranged, Melee; any other My Turn phase forces
                                       // Models only. Abilities is never forced.
LivePlayModel.SectionName(section)        // the data-section token (models/abilities/ranged/
                                       // melee/keywords) shared by _UnitBlock.cshtml and live-play.js.
```

Unit-tested against all ten selections and the stored-row-label fallback in
`LivePlayPhaseTurnRelevanceTests`.

**Server computes the table; client applies a scoped carry-forward.** The server renders each
section's initial `open` from `Expanded`, and a sync response reports the page-wide `Forced` set
(`LivePlaySyncResponse.ForcedSections`, empty when the request carried no phase change). The
client's `swapUnitBlock` carries forward every section's open state except the forced ones, whose
fresh server state wins. A casualty or status sync sends no forced set, so nothing is overridden.
There is no unit-level collapse any more: the page shows one unit at a time.

**Rendering** (`_PhaseTurnTracker.cshtml`, inside `LivePlay.cshtml`'s `header.unit-bar`, under the
unit name row): one `.phase-turn-toggle` button (`data-turn="mine|theirs"`, reading "My Turn" /
"Their Turn") and five `.phase-turn-cell` buttons (`data-phase`, `aria-pressed`, the current one
`.is-active`), model-driven so the right cell is marked on first paint. Tapping the toggle keeps the
current phase and flips the turn; tapping a phase keeps the turn. Plain buttons, not rule-sheet
triggers. One control for the page, never one per unit.

**Sync endpoint**: `LivePlaySyncRequest` gained an optional `PhaseTurnAdjustment(GameTurn Turn,
GamePhase? Phase)` field, handled by the existing `/api/live-play/casualties` endpoint rather than
a new route (keeps the "one POST, one rebuild, one set of re-rendered fragments" guarantee).
`LivePlayCasualtyService.SyncAsync`, when a `PhaseTurnAdjustment` is present: saves it via
`IPhaseTurnStore` before rebuilding, expands the affected-unit-index set to every unit in the
roster (any unit's disclosure state can change, not just one a casualty/status batch happened to
also touch), and returns the newly selected cell's own `ForcedSections`. The endpoint's response
envelope changed from a bare `Dictionary<int, string>` fragment map to
`LivePlaySyncResponse(Fragments, ForcedSections)` — a breaking shape change for any client reading
it directly; `live-play.js`'s `syncLivePlayState` and `syncPhaseTurn` both send through
`postState`, which reads it. `Program.cs` registers a global
`JsonStringEnumConverter(JsonNamingPolicy.CamelCase)` on `HttpJsonOptions` so `GameTurn`/`GamePhase`
round-trip over this endpoint as their lowercase names (`"mine"`, `"command"`) rather than raw
integers, matching the grid's own `data-turn`/`data-phase` attribute values with no separate
client-side encoding table.
