# Visual Design Specification

GW-datasheet-inspired light theme, shared by every current live page (`/LivePlay`, `/Import`). One
bundled, self-hosted variable font (Inter, Latin subset, SIL OFL — `wwwroot/fonts/Inter-
Variable.woff2`, ~47KB) throughout, not a system font — see "Typography" below for why. No
monospace outside `/Import`'s paste textarea — stat/weapon numbers render in the regular body
weight.

---

## Colour Palette

Eleven semantic colours cover the page (eight, plus `--amber-bright` added by
`consolidate-unit-toolbar`, plus `--cond`/`--cond-tint` added by `granted-weapon-keyword-chips`). Named as CSS custom properties — do not hardcode hex values in
components.

| Name | Value | Semantic role |
|---|---|---|
| `--bg` | `#eeece6` | Page background |
| `--bg2` | `#fbfaf7` | Card/panel surfaces |
| `--bg3` | `#24413f` | Section header bars; since `consolidate-unit-toolbar`, also a `.unit-toolbar-icon-btn`'s (unchanging) background — actionable/inert is opacity-only there, matching `.casualty-btn:disabled` |
| `--accent` | `#24413f` | Emphasis: stat sub-values (e.g. invulnerable save), primary headings, a `.rule-reference` link (a resolved `[BRACKET]` cross-reference inside popover text) |
| `--text` | `#262622` | Primary text |
| `--text-dim` | `#6f6c62` | Labels, counts, dim info — including, since `consolidate-unit-toolbar`, a `.unit-toolbar-label` caption's own (always-static) color, identical to `.stat-label`'s |
| `--amber` | `#a86a1d` | Draw-the-eye **controls** when active on this page's light (`--bg`/`--bg2`) surfaces (e.g. the filter badge, a `.provenance-tile`'s border and corner tick) — never a stat *value*'s own ink; see the "Battle-Shocked Objective Control Rendering" note below. Confirmed by `consolidate-unit-toolbar` to read poorly (~2.8:1 contrast) as icon ink directly on a solid `--bg3` fill — that context uses `--amber-bright` instead, below |
| `--amber-bright` | `color-mix(in srgb, var(--amber) 55%, white)` | Foreground only — `--amber` lightened towards white specifically for icon-on-`--bg3` legibility (~4.9:1 contrast). Added by `consolidate-unit-toolbar` for `.unit-toolbar-icon-btn.is-active`'s icon color (Half Strength/Battle-shock/Reset Casualties), after bare `--amber` was confirmed, by direct user testing, not to "pop" against the toolbar buttons' solid `--bg3` background. Not a general `--amber` replacement — every other existing `--amber` use stays on `--amber` itself, since those all sit on light surfaces where it already reads fine |
| `--amber-tint` | `color-mix(in srgb, var(--amber) 20%, white)` | Background only, for a `.provenance-tile` (the value provenance highlight, `value-provenance-popovers`: any Statline tile or weapon A/BS/WS/S/AP/D value an ability has something to say about, a caveated value and a Battle-shocked OC tile included, but not a conditional-only one, which uses `--cond-tint`), a granted keyword chip, and a filter-matched keyword pill — a separate token from `--amber` itself, not a reinterpretation of it; `--amber`'s other uses stay foreground-only |
| `--cond` | `#3d6fa3` | Conditional: the border and corner tick of a value tile, and the border of a keyword chip, that an ability could change but did not (not added). Muted blue, chosen 2026-10-04 over violet and dusty rose: clearest against warm amber ("pending" next to amber's "active"), distinct from it under common colour blindness, and clearly different from the green-teal `--bg3` |
| `--cond-tint` | `color-mix(in srgb, var(--cond) 20%, white)` | Background only, for a conditional tile or chip - derived the same way `--amber-tint` is |
| `--border` | `#d9d5c9` | Borders and dividers |
| `--bg3-tint` | `color-mix(in srgb, var(--bg3) 55%, white)` | Background only, for `.lp-section` summary bars (Statline/Ranged Weapons/Melee Weapons disclosure headers) — a lighter, flat step down in visual weight from the solid `--bg3` unit-name h2 above them, so the two don't read as the same priority. Same "derived tint, not an opacity fade" pattern as `--amber-tint`: a named, independently redefinable token rather than `--bg3` at reduced opacity, which would also fade the bar's own arrow/icon children and whose rendered color would depend on whatever sits behind it. |

## Mechanism

Declared once on `:root` in `site.css` (not split by page, not a separate stylesheet), so every
page shares the same theme by default — `body`'s own `background`/`color` already reference these
tokens, so a new page needs no per-page redeclaration to pick up the theme, only its own layout
rules (e.g. `.import-page`'s padding/max-width, alongside `.live-play-page`'s). Originally declared
locally on `.live-play-page` only, back when it was the sole live page; promoted to `:root` when
`/Import` (`import-army-list-for-live-play`) became a second page needing the identical theme,
per this file's own prior guidance not to copy the pattern a second time. A future page wanting a
*different* theme would still redeclare the tokens it wants to override on its own page-scoped
selector, same mechanism as before, just no longer the default case.

---

## Typography

- **Font:** `'Inter', system-ui, sans-serif` — bundled self-hosted variable font, not the OS's own
  UI font. Originally `system-ui` alone ("native feel, zero load"); switched because a system font
  resolves to a genuinely different typeface per platform (Segoe UI on the Windows dev machine,
  San Francisco on an iPhone), so identical CSS viewport dimensions still wrapped text differently
  between a desktop testing browser and a real phone — confirmed directly: the same sentence on
  `/Import` wrapped one line on Windows/Chrome and two lines on an actual iPhone at the same 375px
  width. On a page this real-estate-constrained (a live-game companion meant to fit on a phone
  screen with Safari's own chrome eating into it), that gap made emulator-based mobile layout work
  untrustworthy - a fix that looked right in the emulator could still be wrong on the actual device,
  forcing a round-trip to a real phone to confirm every layout change. A bundled font file's glyph
  metrics are identical on every engine that loads it (standard OpenType/WOFF2 behavior, confirmed
  across Chrome/Windows and iOS WebKit alike), closing that gap outright rather than approximating
  it. `system-ui` stays as a fallback only (the font failing to load/parse). Self-hosted rather than
  a Google Fonts CDN link - keeps the zero-network-dependency property `system-ui` already had,
  which matters for a tool used at the table with no guaranteed venue wifi. One variable-font file
  (weight axis 100–900) rather than four static per-weight files - Google's own CSS2 API serves the
  identical file for every discrete weight requested once a client is known to support variable
  fonts, relying on each browser's standard `fvar`-table instance selection per declared
  `font-weight`, so bundling that one file is both correct and simplest. Latin-only subset - every
  string this app renders is English.
- **Scale:** compact — section headers `0.82rem` bold uppercase, stat labels `0.65rem` uppercase,
  stat values `0.95rem` bold, most secondary text in the `0.6–0.78rem` range. No more than a
  handful of distinct sizes on any one screen. Since `live-play-portrait-redesign`, every Models stat is a box (`.stat-cell`) with its
  label (`0.6rem` uppercase, dim) stacked over its value (`0.82rem` bold); InSv is a seventh box in
  the same row. A caveated save's box is a `.provenance-tile` like any other value an ability has
  something to say about (see "Value Provenance Highlight" below). Feel No Pain is a callout under
  the Models header instead of a tile (see "Models Section" below). A
  popover's own body (`.rule-popover-text`, `rules-glossary-popovers`) renders at `0.8rem`, with
  `white-space: pre-line` so a real line break in the source text (e.g. "Lethal Hits"' own
  Designer's Note, a separate paragraph from its main description) renders as one. A popover's
  `^^small-caps^^` markup renders via `font-variant: small-caps` (`.rule-text-smallcaps`) — the
  correct CSS tool for real small caps: it shrinks only the lowercase letters, leaving an
  already-uppercase letter at full size, matching how a proper name like `^^Fabius Bile^^` is
  meant to look.

---

## Spacing & Shape

- Spacing is tight — this is a game tool, not a marketing page.
- Border radius: `4px` on unit-block cards, `3px` on section/chip/control surfaces, `2px` on the
  smallest inline controls. Since `rules-glossary-popovers`: a weapon-keyword chip (`.weapon-tag`)
  follows the `3px` chip scale; the rule sheet follows the `4px` card scale on its top corners.
- All borders use `--border`. No drop shadows; the rule sheet reads as floating from its backdrop.

---

## Interaction States

- **Hover** (toggles, disclosure controls): opacity fades to `0.8`
- **Disabled** (e.g. a casualty control at its bound): opacity `0.4`–`0.55`, cursor `default`
- **Zebra striping** (weapon tables): each weapon is its own `<tbody>` (name and values, a chips
  row, its contribution rows), and alternate weapons tint the whole group `var(--bg)` against the
  card's `--bg2`, from the weapon's list index server-side (`weapon-row-alt`), so hidden rows never
  shift the parity. A `--border` rule sits under each group
- **Weapon contribution lines** (`live-play-portrait-redesign`): folded until the weapon's name
  (a `.weapon-name-toggle` button, with a dim ▸/▾ after it) is tapped. Each line is a table row,
  "Name (count×A)" at `0.68rem` dim, indented `1rem`, with its share of the total centered under
  the A column so the lines add up visibly. A row-bound Attacks line ("+ Ability (n×a)") indents
  to `2rem` under its contributor; a group-wide line (e.g. Crusade of Wrath) comes last at `1rem`.
  The value cells (Rng/A/BS-WS/S/AP/D) are fixed narrow centered columns, so the name column takes
  the rest, and the values sit level with the weapon name. A changed S/AP/D value adds no line; the
  value itself is its provenance trigger.
- **Zebra striping** (stacked `.ability-name-line` buttons in a provenance sheet; the
  Abilities section's `.ability-row`): an unstriped button is `var(--bg)`; an even one is the darker
  `color-mix(in srgb, var(--border) 70%, var(--bg2))`, via `:nth-of-type(even)`, which counts only
  same-tag siblings, so the hidden rule-sheet panel `<div>`s interleaved between the buttons never
  shift the parity. See `openspec/changes/restyle-ability-list-rows/design.md` for how the mix was
  chosen.
- **Weapon-keyword chip, resolved vs. unresolved** (`rules-glossary-popovers`): a chip with a
  matching glossary entry (`.weapon-tag-resolved`, itself a rule-sheet trigger `<button>`) renders at
  full opacity with the existing Hover convention above as its only "this is tappable" cue; a chip
  with no match (`.weapon-tag-unresolved`, a plain non-interactive `<span>`) is dimmed via the
  existing Disabled convention (`opacity: 0.55`) rather than a distinct color, so it reads as "not
  tappable" without inventing a new state. Every chip, tappable or not, uses `.weapon-tag`'s
  `0.65rem`, weight 400, uppercase text (GW datasheet style); the button reset on tappable chips
  touches only `font-family`, since a `font: inherit` there overrode it with the table cell's text.
- **Unit status toolbar, and the rule it establishes** (`consolidate-unit-toolbar`, superseding
  `half-strength-and-battleshock-indicators`' original unit-header placement): Half Strength,
  Battle-shock, and Reset Casualties (the latter relocated here from the Statline section's own
  summary bar) now render in their own row, between the unit-name header and the Statline section —
  moved out of the header specifically because a long unit name wrapping onto multiple lines could
  push the old header-cornered glyphs out of view, with no amount of header-width tuning fixing it
  for an arbitrarily long name. Each is a `.unit-toolbar-item` containing one `.unit-toolbar-
  icon-btn` `<button>` that wraps both a small square glyph (`.unit-toolbar-glyph`, sized exactly
  like `.mod-step-btn`/`.casualty-btn`'s existing inc/dec controls) and its plain
  `.unit-toolbar-label` caption — never itself a status indicator (styled identically to
  `.stat-label`: `--text-dim`, `0.65rem`, uppercase, unchanging regardless of the button's state).
  Since `live-play-touch-target-improvements`, the **entire item — glyph and label together — is
  the clickable area**, not the glyph alone: the label used to sit outside the button as inert
  text, which meant the visible affordance (a labeled control) was bigger than its actual hit area
  — an easy mis-tap on a phone. Moving the label inside the button fixed the hit area with no
  visual change (the glyph's own filled-square look, previously the button's own background, now
  lives on the inner `.unit-toolbar-glyph` span so the outer button itself can be a plain,
  unstyled flex row spanning the full item). Adjacent items are separated by a `border-left` rule
  rather than a literal "|" character — a bordered cell, not a punctuation mark. All three controls
  always render now (no more hide-when-irrelevant per control), and the glyph alone communicates
  two independent states, both built from existing tokens only:
  - **Actionable** (can this be clicked right now) via **opacity**: full while clickable, `0.4`
    once `disabled` — reusing `.casualty-btn:disabled`'s own exact treatment, so an inert toolbar
    control looks like every other disabled control on this page instead of inventing a second
    "this is inert" visual vocabulary. (An earlier draft of this toolbar used a `--bg3`-to-
    `--text-dim` background swap instead, specifically to keep an inert-but-active icon's amber
    fully legible — see the next point's note on the resulting trade-off.)
  - **Active** (is the fact this control represents currently true) via **icon color**: white
    (matching `.casualty-btn`'s own icon-color override) when inactive, `--amber-bright` when
    `.is-active` — bare `--amber` was tried first and confirmed, by direct testing against a real
    build, to read poorly (~2.8:1 contrast) directly on this button's solid `--bg3` fill; see
    `--amber-bright`'s own Colour Palette entry above. Reset Casualties has no independent "active"
    fact of its own — its icon is amber-bright exactly when it's actionable (there's something to
    reset). Trade-off of reusing the plain opacity fade above: an inert-but-active control (the
    multi-model Half Strength case, at or below half-strength) renders its amber-bright icon at the
    same faded `0.4` opacity as any other disabled control — a deliberate choice, made after
    hands-on comparison, to match this page's one existing "disabled" look everywhere rather than
    keep a second, toolbar-only vocabulary.

  Reset Casualties' icon is a hand-authored inline SVG skull (`SkullSvgIcon`,
  `fill-rule="evenodd"` carving the eye sockets/nasal cavity as true holes out of one silhouette),
  not the U+1F480 emoji character this button used before `consolidate-unit-toolbar` — the emoji
  ignored `color`/`currentColor` entirely on most platforms (a fixed, full-color glyph), which is
  the actual reason its icon never turned amber before this fix. Shares `.unit-toolbar-svg-icon`
  with the Battle-shock bolt, so both respond to white/`--amber-bright` identically.

  This is also where the page's controls-vs-values amber rule, first established by
  `half-strength-and-battleshock-indicators`, keeps holding: a **control** gets `--amber`(-bright)
  ink directly when active; a **stat value** never does, even when flagged — the Battle-shocked OC
  tile still reuses the same bolt glyph but renders it in the tile's ordinary `.stat-value` color,
  letting `.provenance-tile`'s background (`--amber-tint`) carry that signal instead.

The page is a single centered column, `max-width: 900px`, portrait-first. One breakpoint,
`@media (orientation: landscape) and (max-height: 500px)`, puts the phase tracker beside the unit
name so the sticky unit bar stays one line on a phone held sideways; everything else is the same
layout in both orientations.

---

## Army Header (`display-army-header-and-detachment-rules`)

Deliberately introduces no new visual pattern. Since `live-play-portrait-redesign` it lives inside
the Army Sheet (below) and no longer collapses: a plain `div.army-header` card with its `--bg3`
`h1.army-header-name` bar and the meta line. The Rules section sits below the card, a sibling of
All Keywords with the same weight, not nested inside the header.

- `.army-header`/`.army-header-name` reuse the unit card's shape and `--bg3` name bar.
- `.army-header-meta`'s bordered-cell dividers (`border-left` between adjacent items, no literal
  "|" character) reuse `.unit-toolbar-item`'s convention.
- The Rules list reuses the Abilities section's `.ability-row` rows (see "Abilities Section"),
  tagged "Army" or with the Detachment's name. A Detachment with no rule is a plain
  `.ability-row.is-plain` row (no hover fade, nothing to open).

---

## Page Nav (`import-flow-reliability`)

`.page-nav` is a slim, right-aligned link bar above a page's content: "Back to current list" on
`/Import` (only when the session has a list), and the error page's links. Existing tokens only:
`--accent` link text at `600` weight, a `--border` bottom rule, `0.78rem`, and the Hover fade.
`/LivePlay` has no page nav since `live-play-portrait-redesign`: its "Import a new list" link sits
at the top of the Army Sheet (`.army-sheet-top`), styled the same way.

---

## Unit Bar And Phase/Turn Tracker (`live-play-portrait-redesign`)

`/LivePlay` shows one unit at a time under a sticky `header.unit-bar` (`--bg3`, white text),
bleeding to the page edges. See `.claude/domain-model/phase-turn-tracker.md` for the wiring.

- **Name row**: `‹` / `›` step buttons either side (≥44px, the Disabled fade at `0.3` at the ends),
  and a centred title button holding the unit name (`0.88rem` bold uppercase, one line with an
  ellipsis, a `▾` after it) over "n of N" (`0.65rem`, `--bg3-tint`). The title opens the Army
  Sheet, with the Hover fade.
- **Tracker**: under the name row. A turn toggle (`.phase-turn-toggle`, `0.65rem` bold uppercase):
  My Turn is a light pill (`--bg2` fill, `--bg3` text), Their Turn a `--bg3-tint` pill with white
  text, so the two turns read differently at a glance. Then five phase cells in one outlined strip
  (`--bg3-tint` border and dividers, no gaps, `0.62rem`); the current phase is filled `--bg2` with
  `--bg3` text. Cells are `2.25rem` tall. Plain buttons, not rule-sheet triggers.
- **Paging**: the incoming unit slides in full-width from the side it was paged towards (500ms, `ease-out`),
  skipped under `prefers-reduced-motion`.
- **Landscape** (short viewport): the tracker moves beside the name row, keeping the bar one line.
- **Unit toolbar** (Half Strength / Battle-shock / Reset Casualties) is the first thing in the unit
  card below the bar, unchanged.

---

## Rule Sheet (`live-play-portrait-redesign`, replacing `rules-glossary-popovers`' popovers)

Every ability row, keyword chip, provenance value and FNP callout is a `data-sheet-target` trigger
for one shared bottom sheet, `dialog.rule-sheet`, instead of a native popover. See
`.claude/domain-model/rules-glossary-and-popovers.md` for the wiring.

- **Sheet**: pinned to the bottom, full width up to `900px`, at least `12rem` and at most `75vh`
  tall (never shrinking while drilling down), its body scrolling (`overscroll-behavior: contain`), `--bg2`, `--border` outline, `4px` top corners. The
  page behind is dimmed by a `--text` 45% backdrop; tapping it closes the sheet.
- **Title bar**: `--bg3-tint` with white `0.82rem` 600 uppercase text, the same look as an
  `.lp-section` summary, holding a `‹` back button (hidden at the first level), the subject's name
  (an Enhancement keeps its `✦`), and a `✕` close button. Both buttons are ≥44px; the focus ring
  shows for keyboard focus only.
- **Source line** (`.rule-source`): a sheet opened from an ability row or Army Sheet rule row starts
  with where it comes from, in full (`0.68rem` uppercase, `--text-dim`): the row's model or
  component, "Whole unit", "Army rule", or "Detachment rule · Name". It restores what a cut-short
  row tag hides; nested references and provenance lines don't get one.
- **Back stack**: a `[BRACKET]` reference or a provenance popover's ability line opens its target
  in the same sheet, with `‹` returning to the previous one. No nested panels.
- **Provenance content** (`value-provenance-popovers`): a `.provenance-body` table: the original
  value (labelled "Datasheet" for a caveated value), one row per ability line with its change
  right-aligned (a not-added line's change dimmed) and its notes beneath in the dim caption size,
  then a "Total"/"Shown" result row above a `--border` rule (none for a caveated value).
- **Apply section** (`condition-toggles`): an ability inside a unit block ends with
  `.apply-section` under its rule text - an `.apply-title` bar copying the title bar's look (not
  sticky), then one full-width `.apply-row` `<label>` per control (`min-height: 2.25rem`, a
  `--border` rule between rows, the Hover fade). A switch is a native checkbox with `role="switch"`;
  a choice group is radios (first option "None") or capped checkboxes in an `.apply-choice`. An on
  or selected row fills `--bg3` with white text; its control takes `accent-color: var(--bg2)`. A
  capped-out option uses the Disabled opacity. Changes apply when the sheet closes.

---

## Models Section (`live-play-portrait-redesign`)

- **Rows**: each entry's name and count share one line; its stats sit under it (a run of one) or on
  one shared stats row after the run's entries (a run of several identical statlines). A component
  band (`0.65rem` bold uppercase dim, `--border` rule above) names each component of an Attached
  Unit; runs are separated by a dashed `--border` rule. Loadout lines indent `0.9rem`, `0.72rem`
  dim.
- **Stat boxes**: `.stat-cell`, `--bg` fill, `--border` outline, `3px` radius, `2.3rem` tall, label
  over value. Seven columns: six `2.6rem` (M T Sv W Ld OC) and InSv at `3.2rem`. A dead or
  fully deselected run collapses its boxes (`display: none`) but keeps its name rows.
- **Count button**: `.count-btn`, a small bordered `--bg` pill showing "remaining/initial", filled
  `--bg3` while its stepper is open. Opens a `.casualty-stepper` strip under the row: "n of m alive",
  `2.75rem` square −/+ buttons; tapping the count again closes it. One strip is open at a time.
- **Callout area**: under the Models header. Feel No Pain renders as `.fnp-callout` chips
  ("Prefix: Feel No Pain 5+"), provenance-highlighted like any value; a callout whose models are all
  dead dims to `0.45`.

## Abilities Section (`live-play-portrait-redesign`)

One `.ability-row` button per ability: a source tag column (`5.5rem`, dim, centred), then the name
(`0.8rem` bold, `✦` for an Enhancement) over a one-line plain-text preview with an ellipsis.
Rows zebra-stripe with the `.ability-name-line` mix; a row whose source models are all dead dims to
`0.45`.

## Army Sheet (`live-play-portrait-redesign`)

A full-screen `dialog.army-sheet` (`--bg`, up to `900px`), opened from the unit bar's title. Top
row: the "Import a new list" link and a "Back to unit" button. Then the Army Header, the All
Keywords section, and one `.army-unit-row` per unit (`--bg2` card, `--border`, `4px`, ≥44px tall):
name (`0.85rem` bold) and "alive/initial" (`0.78rem` dim). The current unit's row has a `2px`
`--bg3` border. While a keyword filter is active each row also shows its keywords as chips, the
matching ones highlighted; otherwise they're hidden.

---

## Value Provenance Highlight (`value-provenance-popovers`)

A highlighted value means "an ability has something to say about this value; tap to judge."
Amber marks an applied change, a caveat or a Battle-shocked OC; the conditional colour (`--cond`)
marks a value whose popover holds only not-added conditional lines (`ValueProvenance.
IsConditionalOnly`, rendered as `provenance-tile provenance-cond`). Replaced
the footnote markers (`OC*`, `5*`, a weapon name's `*`) and every flag-legend line/row, which
repeated the same source ability once per run or weapon row. See
`.claude/domain-model/statline-flag-rules.md` for where the data comes from; this section covers
only the visual decisions.

- **Tile**: `.provenance-tile` is the existing flagged-tile treatment (`--amber-tint` fill, 1px
  `--amber` border, 3px radius) plus a 5px `--amber` corner triangle bottom-right (`::after`). No new
  colour tokens. Chosen from four mocks at 667×315: border plus tick reads as "there's a note about
  this" and as tappable on a six-column weapon table.
- **Trigger shape**: on a Models stat box the `<button>` is the whole `.stat-cell`, so the whole
  box is the tap target. In a weapon table the `<td>` keeps the row's zebra colour and an inner
  `<button class="provenance-tile">` carries the amber, so a column of highlighted values is framed
  by the row colours instead of reading as a column tint (the old full-cell `.weapon-value-flagged`
  did). The A cell's number sits in `.weapon-attacks-number` inside the trigger, the span
  `live-play.js` rewrites on selection changes. The BS/WS cell is a trigger like S/AP/D; its value keeps
  the `+` suffix.
- **Activated effects** (`condition-toggles`): a player-activated effect renders exactly like an
  applied one (amber tile or granted chip); its popover line carries an "activated" note.
- **Labels stay plain**: a highlighted tile's label is just its characteristic ("OC", "InSv"); a
  weapon name is never marked.
- **Caveated values are amber too**: a deliberate reversal of `classify-characteristic-modifier-
  caveats`' rule that a still-caveated value must not be amber (it read as "already adjusted for
  you"). The popover now states which case applies (modified, caveated, not added), so no separate
  "possibly modified" style is needed (user decision 2026-10-03).
- **Battle-shocked OC** keeps the bolt glyph in the ordinary value colour (controls get amber ink,
  values never do); the tile is a provenance trigger whose popover ends "Battle-shocked → 0".
- **Absent InSv**: a run with no save shows "–" in its InSv box, highlighted in the conditional
  colour when a not-added conditional save reaches it (Waaagh!).
- **FNP is always highlighted**: Feel No Pain is always ability-granted, so even a datasheet's own
  "Feel No Pain 5+" is an amber callout whose sheet names that ability; amber on FNP does not mean
  "changed from the datasheet" (user decision). A component with no FNP shows a "–" callout only
  when an ability reaches it: conditional colour for a not-added grant (Living Fortress), amber for a
  qualified one (e.g. against mortal wounds), which is a caveat line, never part of the value.
- **Granted keyword chips** (`granted-weapon-keyword-chips`): a keyword an applied grant added or
  replaced is a `.weapon-tag-granted` chip (`--amber-tint` fill, `--amber` border); a not-added
  grant is a `.weapon-tag-cond` chip (`--cond-tint` fill, `--cond` border) after the weapon's own
  chips. Both are popover triggers with the resolved chip's button reset and hover fade. A grant the
  weapon already has adds nothing; the native chip renders as before.

### Ability button vs. container: the general rule (`resolve-known-ability-effects`)

Every ability/rule name in a provenance sheet is an `.ability-name-line` button opening the rule
sheet; the Abilities section and the Army Header's rules use `.ability-row` (see "Abilities
Section"). The settled rule, after several rounds of user correction:

- **The button carries the fill**: `var(--bg)`, or the darker
  `color-mix(in srgb, var(--border) 70%, var(--bg2))` on even rows when several stack (no token,
  just the inline mix). Height is its own content; width fills the container.
- **The container never carries a fill**: a container of these buttons stays `--bg2` whether it
  holds one button or several. Filling the container instead was tried and
  read as one grey blob once a container was taller than its buttons.
