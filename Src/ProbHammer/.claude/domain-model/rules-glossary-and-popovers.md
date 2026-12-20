# Rules Glossary & Popovers

Full requirements: `openspec/specs/rules-glossary/`. Builds a name/alias-queryable glossary per
roster from the Warmind snapshot (`WarmindRuleGlossaryBuilder`: the faction's army rules and the
selected Detachments' rules, then the weapon-keyword glossary, then every datasheet ability of the
faction, first definition per name winning), and mechanically extracts `[BRACKET]`-style cross-reference
tokens from ability/rule text for lookup against it. Text lookup and display only, never
behavioral interpretation, consistent with "ability text is never auto-parsed into behavior"
(Deliberate Omissions, deliberate-omissions.md). Wired into `/LivePlay`: every weapon-keyword chip and ability name
is a tap trigger opening that keyword's/ability's full rule text in the page's one rule sheet; a
resolved `[BRACKET]` reference inside becomes a further trigger that opens on the sheet's back
stack.

```
RuleDefinition(Name, Aliases, Text, Modifiers)   // Domain/Catalogue/Rules/RuleDefinition.cs - see
                                       // record's own doc comment

RuleGlossary                          // Domain/Catalogue/Rules/RuleGlossary.cs
  BuildFrom(IEnumerable<RuleDefinition>) -> RuleGlossary
                                       // indexes each definition by Name and every Alias,
                                       // normalized, first occurrence wins
  TryResolve(string nameOrAlias) -> RuleDefinition?   // see method's own doc comment (non-throwing,
                                       // same Normalize pipeline)
  WithFallback(RuleGlossary fallback) -> RuleGlossary
                                       // merged index, receiver's definition wins on a shared key

  Normalize(string text) -> string    // private; every Name/Alias and query goes through this
                                       // ordered pipeline (lowercase, drop a ": qualifier" via
                                       // WeaponKeyword.SplitQualifier, strip trailing value/dice
                                       // suffix, collapse "Anti-*"/"Anti *" to bare "anti", strip
                                       // non-alphanumeric) since real text references a generic
                                       // mechanic's bare name with a value, target category or
                                       // qualifier appended (e.g. "SUSTAINED HITS 1", "LETHAL HITS:
                                       // non-MONSTER/VEHICLE") - see the method's own
                                       // comment for the exact ordering constraints and real
                                       // examples.

RuleTextTokenizer                     // Domain/Catalogue/Rules/RuleTextTokenizer.cs - see the
                                       // class's own doc comment
  ExtractBracketTokens(text) -> IReadOnlyList<string>
                                       // simple non-nested "[...]" regex extraction; normalizes
                                       // each captured token (below)
  Normalize(string token) -> string   // see method's own doc comment; a "light" pass distinct from
                                       // RuleGlossary's own "aggressive" Normalize (a bracket goes
                                       // through this first, then that when resolving)

RuleTextEmphasisRenderer              // Domain/Catalogue/Rules/RuleTextEmphasisRenderer.cs - see
                                       // the class's own doc comment
  Render(text, renderBracket: Func<string, (string Inline, string Popovers)>)
    -> (string Inline, string Popovers)
                                       // see class's own doc comment

WarmindRuleGlossaryBuilder            // Domain/Catalogue/Warmind/WarmindRuleGlossaryBuilder.cs
  Build(faction, selectedDetachments, weaponKeywords) -> RuleGlossary
                                       // built per request by ArmyRosterProvider. A weapon keyword's
                                       // Name is its title without {…} placeholders ("Anti-{KW} {Y}"
                                       // → "Anti"), its glossary key an Alias, its text verbatim
                                       // (placeholders like {X} stay in the text)
```

**`/LivePlay` wiring** (`ProbHammer.Web`): `IArmyRosterProvider.Build` returns
`ArmyRosterBuildResult(ArmyRoster Roster, RuleGlossary Glossary)` (was bare `ArmyRoster`) so both
`LivePlayModel.OnGet` and `LivePlayCasualtyService`'s fragment re-render have the glossary;
`UnitBlockRenderModel` carries it as a third field. Since `display-army-header-and-detachment-rules`,
the trigger/panel-building logic previously local to `_UnitBlock.cshtml` is extracted into
`ProbHammer.Web.Rendering.RulePopoverRenderer` — see its own class doc comment for why and how it's
scoped; `_UnitBlock.cshtml`'s own `BuildRulePopover` is now a one-line forwarder. Every
weapon-keyword chip and ability name is looked up via `TryResolve`; a match becomes a
`<button id="t-{id}" data-sheet-target="p-{id}">` trigger with a sibling hidden
`<div id="p-{id}" class="rule-popover" hidden data-depth="{d}">` panel holding a title bar and the
rule text (never nested inside the button).

**Rule sheet** (`live-play-portrait-redesign`, replacing native popovers): `LivePlay.cshtml` has
one `dialog.rule-sheet` (back button, heading, close button, body). `live-play.js` delegates clicks
on any `[data-sheet-target]`: it moves the target panel's content into the sheet body and pushes the
panel on a back stack (`sheetStack`). A trigger inside the open sheet (a `[BRACKET]` reference, a
provenance popover's ability line) pushes again; `‹` pops, moving content back to its panel;
closing (✕, backdrop tap, Escape) returns everything. Moving content, not copying, keeps Apply
inputs and provenance total spans live; an Apply change marks the sheet dirty and syncs once the
sheet closes. A reference to a rule already above it in the chain renders as plain text, not a
trigger (`RenderNestedReference`'s `shownRuleNames` guard). `RenderNestedReference` recurses
into a resolved reference's own `RuleDefinition.Text` to arbitrary depth (confirmed live to 3
levels) — see `BuildRulePopover`'s own doc comment for the `shownRuleNames` self-reference guard
and the real stack-overflow bug it fixes. A chip for a keyword an ability granted, or could grant
but did not (`granted-weapon-keyword-chips`, `WeaponRowViewModel.Chips`), is built by
`BuildKeywordChipPopover` instead: always a trigger, even with no glossary match, its panel listing
each granting ability (a depth-1 nested trigger) and its note ("replaces …", or the condition plus
"not added") above the keyword's rule text. A weapon's own chip keeps the markup above unchanged.
`BuildRulePopover`'s optional `sourceLabel` adds a `.rule-source` line above the text; the unit's
ability rows pass their full tag ("Whole unit" for "All"), the Army Sheet's rule rows pass "Army
rule" or "Detachment rule · Name".

**Army header** (`display-army-header-and-detachment-rules`): `LivePlay.cshtml` renders a new
`_ArmyHeader.cshtml` partial above the unit-block loop, fed
`ArmyHeaderRenderModel(ArmyHeaderViewModel Header, RuleGlossary Glossary)` — mirrors
`UnitBlockRenderModel`'s pairing. See `ArmyHeaderViewModel`'s own doc comment for what
`LivePlayModel.BuildArmyHeader(roster)`/`BuildArmyRules(roster)` compute, why the ArmyRule
aggregation is deliberately separate from `AttachedUnitAggregator.PromoteArmyRuleAbilities`'s
existing per-unit dedup (which is unchanged — the per-unit box keeps rendering alongside the new
header), and why it carries no DP/points cost. The rules section is one `.ability-list` of
`.ability-row` triggers, the same rows as a unit's Abilities section: Army rules tagged "Army", then
each Detachment's rules tagged with its name; a Detachment with no rule gets one plain row.

Since `live-play-portrait-redesign` the header renders inside the Army Sheet (`_ArmySheet.cshtml`,
a full-screen `<dialog>` opened from the unit bar's title): first the "Import a new list" link and
a "Back to unit" button, then `_ArmyHeader.cshtml` as a plain, always-expanded
`div.army-header`, then the All Keywords section (moved out of the header partial), then one row
per unit with its alive/initial count, jumping to that unit when tapped. The keyword filter shows
each row's keywords and flags matches only while a filter is active; it no longer opens or
scrolls the unit screens.

### Remaining Scalar Characteristics Retyped

`Statline.M`/`T`/`Sv`/`W`/`Ld` and `WeaponProfile.S`/`Ap`/`Bs`/`Ws` (`Bs` on `RangedWeapon`, `Ws` on
`MeleeWeapon`) are `ScalarCharacteristicView`, not plain `int` — the same shape `Oc`/`InSv` already
had (`unify-objective-control-characteristic-view`/`unify-invulnerable-save-characteristic-view`).
`InSv` itself is untouched (still `ResolveInvulnerableSave`'s own dedicated path). The Warmind
datasheet factory wraps its parsed base value as a plain,
non-caveated view (`ContributingAbilities: []`) — nothing populates a real caveat on any of these
five characteristics yet. `/LivePlay`'s rendering (`LivePlayModel.GetScalarField`/`GroupStatlines`,
`_UnitBlock.cshtml`'s `RenderScalarCell`) already reads and displays all six scalar characteristics
uniformly through the same provenance-highlight mechanism `Oc`/`InSv` established, so a real
caveat source landing on any of `M`/`T`/`Sv`/`W`/`Ld` in the future needs no rendering change — only
something that actually populates `ContributingAbilities`.
