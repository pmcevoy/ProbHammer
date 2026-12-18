# Warmind Roster Import

Full requirements: `openspec/specs/warmind-roster-import/` (added by
`replace-bsdata-with-warmind-import`). Warmind's share format is described in
`.claude/warmind-catalogue-schema.md`; the snapshot the import reads is in
`warmind-catalogue-snapshot.md`.

Code: `src/ProbHammer.Core/Domain/Import/Warmind/` (recognition, decoding, mapping) and
`Domain/Catalogue/Warmind/` (snapshot DTOs, `WarmindDatasheetFactory`, `WarmindRuleGlossaryBuilder`).
Every failure is a `WarmindImportException` whose message is shown to the player.

## Recognition and decoding

- `WarmindShareInput.TryRecognize(text)` finds, anywhere in the text, a link code
  (`warmind.online/l/<CODE>` or `#/pretty?l=<CODE>`, 10 characters from Warmind's alphabet) or a
  share code (`WMR1…`, bare or as `#/pretty?c=…`).
- `WarmindShareCode.Decode(code)`: `WMR1` + base64 of raw deflate, decompressed size capped at
  512 KiB, then JSON into `WarmindListDto`. A missing `e` counts as 11e; anything else fails, naming
  the edition. A game type `g` (`cp`, `kotc`) fails as not a standard list.
- Read and ignored: nicknames `nk`, keyword choices `kc`, character upgrades `ch`, model names `mn`,
  wargear list `wg`, split flag `sp`, battle-ready `br`, open-play `op`, warlord `wl`.

## Mapping (`WarmindRosterMapper.Map`)

- **Faction and datasheet.** Each unit is looked up by id in `af` (allied faction) or the list's
  faction. Unknown ids fail with a hint to refresh the snapshot; a `legends` datasheet fails by name.
- **Datasheet.** `WarmindDatasheetFactory.Create` builds one per unit: keywords plus faction
  keywords, abilities (Army Rule origin when the name is one of the faction's army rules), statlines
  and every weapon profile. Abilities that any option grants are withheld from the datasheet; they
  come back only on the model lines that took the option.
- **Model lines.** Each model type with a non-zero count gets per-model option lists:
  - `inst` entries are used as recorded; models past them take group defaults;
  - otherwise each recorded option in `weapons` goes to models in order within its own group. A
    model takes one pick per group, or up to `max` picks in a `multi` group. In-order pairing across
    two partly-filled groups is arbitrary; Warmind records `inst` when pairings vary;
  - a `one` group's models without a pick take `options[0]`.
  A model's weapons are its fixed weapons plus each chosen option's weapons, repeated `count` times
  (Mortifier "heavy bolter", count 2). Models of one type with the same weapons and wargear
  abilities share a `ModelLine`, whose `DisplayName` is the model type and `StatlineName` the
  snapshot's resolved statline.
- **Squad leaders.** Warmind's model types are the picks you make (Champion, basic marines, each
  weapon swap), usually all on one profile. A squad leader is the one type fixed at exactly one
  (min 1, max 1) on a profile shared with other types, unless its name is the profile plus " with "
  or " w/ " (a one-off weapon swap). The unit's `Datasheet` gets a copy of the profile named after
  it, just before the original, and its model lines use that name, so it lists apart from the
  models it leads ("Plague Champion" vs "Plague Marine"). Two or more fixed-at-one types on a
  profile (Deathwatch Veterans) mean no leader. About 130 types qualify across the snapshot; Gun
  Servitors is not a leader but is a distinct model, so its own line is still right.
- **Option names** match case-insensitively. A `#N` suffix (`chainsword#1`) picks group N when
  several groups offer the name. A name that is not a current option goes through
  `optionMigrations`:
  - same-length `from`/`to` lists pair by position;
  - other lengths (merge or split) apply the migration once;
  - an empty `to` drops the option;
  - a `fromModel` migration moves the option to its `model` (Reiver and Subductor squads).
  An option still unknown fails, naming unit, model type and option.
- **Wargear abilities** (OptionalGrant origin, on the model line): each `grantsAbility` name, with
  the datasheet ability's text when it has one, else the option's text. A weaponless option with
  only text (Rampart Crest) becomes an ability named after the option in title case. Options with
  weapons and text but no grants carry loadout instructions only and add nothing.
- **Attachments.** `at` is an index into `u`. Every unit attached to index i joins i's
  `AttachedUnit` as a Leader. An index outside the list, a self-attachment or an attachment to an
  attached unit fails.
- **Enhancements and upgrades.** `en` (looked up in `ed` when recorded) or `ug`, among the selected
  Detachments' `enhancements` and `upgrades`. The bearer gets an Enhancement-origin ability with its
  text plus one per `grants` entry; `grantsWeapon` profiles join the datasheet and the first model
  line's weapons.
- **Detachments.** Each name in `d` must be one of the faction's Detachments; its `rules` become the
  `ResolvedDetachment`'s rules.
- **Army metadata.** Faction is `[faction.name]` ("Black Templars", no parent codex). Points limit
  is `l`; battle size ≤1000 Incursion, ≤2000 Strike Force, else Onslaught. Force disposition is
  `di`. Points spent is Σ(`pricing[t].points` + `w` + `ep` + `up`): 1550 for the December Templars
  list.

## Invulnerable save

A statline's `InvSv` is used as is. Otherwise the "Invulnerable Save" ability's text decides, and
the ability never appears in the general list:

| Text (anchored, value captured) | Result |
|---|---|
| `4+`, `This model has a 4+ invulnerable save.`, `Every model in this unit has a 4+ invulnerable save.` | 4+ melee and ranged |
| `Against ranged attacks[ only], this model has a 5+ invulnerable save.`, `Models in this unit have a 5+ invulnerable save, but only against ranged attacks.` | 5+ ranged only |
| anything else with a value | caveated, first value, carrying the ability |

## Rule glossary

`WarmindRuleGlossaryBuilder.Build(faction, selectedDetachments, weaponKeywords)` adds, first
definition per name winning: the faction's army rules and the selected Detachments' rules, then
the weapon-keyword glossary (`Name` is the title without placeholders, "Anti-{KW} {Y}" → "Anti";
the glossary key is an alias), then every datasheet ability of the faction. `RuleGlossary`'s
normalization does the rest (`SUSTAINED HITS 1`, `ANTI-VEHICLE 3+`).
