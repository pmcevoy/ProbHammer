# Warmind Catalogue & Share-Link Format (investigation, 2026-12-08)

Findings from a read-only investigation of https://warmind.online, a fan-made 11e listbuilder that
is still online after BSData/New Recruit went offline. This investigation led to
`replace-bsdata-with-warmind-import`; what was adopted is in `domain-model/warmind-catalogue-snapshot.md`
and `domain-model/warmind-roster-import.md`.

ToS (https://warmind.online/terms): personal, non-commercial use. It forbids breaking, overloading
or unauthorized access, and says nothing explicit about scraping.

---

## Share links

- `https://warmind.online/l/<CODE>`: a 10-character code (`[A-HJ-NP-Z2-9]`). It redirects to
  `/builder/#/pretty?l=<CODE>`.
- Resolved by one call: `POST https://icbosqpjxqwlphurlwde.supabase.co/rest/v1/rpc/list_link`,
  body `{"p_code":"<CODE>"}`. The call sends the app's public anon key as both `apikey` and
  `Bearer`, and needs no user login.
- An unknown code returns `null` with HTTP 200.
- The response is a JSON string: `"WMR1"` + base64 of raw-deflate (`zlib` wbits `-15`) JSON.
- The QR code on the list page and the "share code" both carry the same `WMR1` payload (or the
  short link). Warmind's importer accepts a `WMR1…` code, an `/l/<CODE>` link, or
  `#/pretty?c=WMR1…`.
- The payload holds list choices only: no statlines, profiles or rule text.

### Decoded roster

| Field | Meaning |
|---|---|
| `n`, `f`, `e`, `l` | list name, faction id, edition (`"11e"`; Warmind treats a missing `e` as 11e), points limit |
| `g`, `p` | game type: absent for a standard list, `cp` (Combat Patrol, with patrol id `p`) or `kotc` |
| `d`, `di` | Detachment names, mission/objective choice |
| `u[]` | units, in list order |
| `u.i` | datasheet id (matches the catalogue's `units[].id`) |
| `u.c.counts` | model count per composition model type |
| `u.c.weapons` | per model type, `{optionName: count}` (only `weaponGroups` picks; fixed weapons omitted) |
| `u.c.inst` | per model type, a list of per-model `{optionName: 1}` loadouts (used where a model has several independent groups) |
| `u.at` | index in `u[]` of the unit this one is attached to |
| `u.wl` | warlord |
| `u.en`, `u.ep`, `u.ed` | Enhancement name, its points, and the Detachment it comes from |
| `u.ug`, `u.up` | upgrade name and its points |
| `u.af` | allied faction id, when the unit comes from another faction |
| `u.t`, `u.w` | index into the datasheet's `pricing` tiers; wargear points |
| `u.wg`, `u.kc`, `u.ch`, `u.nk`, `u.mn`, `u.sp`, `br`, `op` | wargear list, keyword choice, character upgrade, nickname, model names, split flag, battle-ready and open-play flags (not read by ProbHammer) |

Round-trip check: `data/gw-templars-multi-weapons-2026-12.txt` imported into Warmind
(`/l/YV99UC46Y2`). All 11 units, all attachments, the warlord and the Enhancement came back
matching. Warmind split ambiguous GW weapon counts into model types (`Initiate with Special
Weapon`, Scout variants). For free pairings (which Sword Brother has which pistol) it picks a valid
assignment. The text alone doesn't say which, so the player fixes it in Warmind if it matters.

### Yellowscribe `.ros` export

The list editor's "Yellowscribe (.ros)" export is a BattleScribe roster XML (`rosterSchema`,
`gameSystemId="sys-352e-adc2-7639-d610"`, "Warhammer 40,000 11th Edition"). The browser builds it
and hands it over as a `blob:` download. It is self-contained:
- Roster-level `<rules>`: Army rules, Detachment rules, the chosen Detachments' Stratagems and the
  core Stratagems (When/Target/Effect text).
- Per unit: `Unit` profiles named by model type (M/T/SV/W/LD/OC/INSV), `Abilities` profiles with
  text, weapon profiles per model selection with counts, keywords as categories, points, warlord,
  Enhancement, and Leader → Bodyguard as `Leading` associations.

**The values have effects already applied**, with no record of which ones. Checked against
`Templars November.ros` (the multi-weapons list):
- Helbrecht's Sword Brethren: melee A+1 and S+1 (Crusade of Wrath).
- Marshal's Crusader Squad: melee WS 3+ → 2+. Inspirational Exemplar is "+1 to hit rolls", so this
  turns a roll modifier into a characteristic change.
- The Furious Assault squad: `Sustained Hits 1: non-MONSTER/VEHICLE` added to its melee keywords.
- Army and Detachment rules are copied into every unit's abilities.
- Conditional effects (Faith-Fuelled Resolve, within range of an objective) are not applied.

So the `.ros` is unsuitable as an import source for ProbHammer, which applies effects itself and
shows provenance. It can still serve as a check on our own effect resolution.

---

## Catalogue

Everything ships inside the single ~20 MB bundle `/builder/assets/index-<hash>.js` (find the current
hash in `/builder/index.html`). There is no catalogue API. The data is JavaScript object literals, not
JSON. Extract them with a JS parser (acorn): walk `VariableDeclarator`s and convert static
literals. Minified variable names change on every deploy, so identify tables by shape, not name.

### Main 11e catalogue (array of 28 factions; `K9e` in bundle `BQduUyKO`)

Faction: `id, name, edition, version, generatedAt, unitCount, units[], armyRules[], detachments[]`.
`generatedAt` was 2026-11-19 for most factions and 2026-12-07 for the Space Marine family. About
2,237 datasheets in total.

Unit (datasheet): `id, name, role, keywords[], statlines[], weapons[], abilities[], composition,
pricing[], points, attachTo[], codexOf, cardFactionKeywords[]`, plus less common fields
(`attachProxy`, `leaderCap`, `support`, `legends`, `wargear`, `options`, `legacyIds`,
`legacyNames`…).
- `statlines[]`: `label, M, T, Sv, W, Ld, OC, base`, plus `InvSv` (211 of 2,487). Labels don't
  always match composition model-type names: statline `Initiate` vs. model types `Initiates` and
  `Initiate with Special Weapon`; `Primaris Sword Brethren` vs. `Sword Brothers`; one `Scout Squad`
  statline for four model types. Model type → statline needs a mapping rule.
- `weapons[]`: `name, kind (ranged|melee), range, a, skill, s, ap, d, keywords[]`. Characteristics
  are strings (`"-2"`, `"D6+2"`, `"N/A"`). Weapon modes are separate entries prefixed `➤ Name - Mode`.
- `abilities[]`: `{name, description}`. Core abilities (Deep Strike, Leader, Feel No Pain 5+,
  Scouts 6", Stealth, Deadly Demise…) carry their own text inline. Feel No Pain and Invulnerable
  Save also appear as ability names.
- `composition.models[]`: `name, min, max, sizeRules[], fill, fixedWeapons[], weaponGroups[]`.
  Each `weaponGroups[]` entry is `{name, kind:"one", options[]}`, and each option is
  `{name, weaponNames[], weapons[]}`, with full profiles. Share-link option names match
  `options[].name` (case-insensitive). `composition.optionMigrations[]` maps retired option names to
  current ones.
- `attachTo[]`: the bodyguard datasheet names a Leader can join.

Army rules: `{name, description, selfScoped?, musterOnly?, detail?}`.

Detachment: `{name, dp, objective, rules[], stratagems[], enhancements[], upgrades[], codexOf}`.
- `rules[]`: `{name, description, appliesTo?}`; `appliesTo` is e.g. `{units:[…]}` or
  `{keywords:[…]}`.
- `stratagems[]`: `{name, cost, turn (your|opponent|either), when, target, effect, category,
  appliesTo?}`.
- `enhancements[]` / `upgrades[]`: `{name, points, text, restrictedTo[], grants[]?,
  grantsWeapon[]?}`.

### Weapon-keyword glossary (`kO`)

`{key: {title, kind, text}}`: 23 `kind:"weapon"` entries (Anti-{KW} {Y}, Assault, Blast, Cleave {X},
Close-quarters, Devastating Wounds, Extra Attacks, Hazardous, Heavy, Ignores Cover, Indirect Fire,
Lance, Lethal Hits, Melta {X}, One Shot, Pistol, Precision, Psychic, Rapid Fire {X}, Sustained Hits
{X}, Torrent, Twin-linked, Hunter) and 6 `kind:"keyword"` entries (Fly, Aircraft, Towering, Frame,
Mobile, Markerlight). Shorter than 20 KB; not a top-level static table in the first extraction pass.

### Rule timing (`xCe`, keyed by faction)

`{armyRules[], detachments{name: […]}, units{lowercase name: […]}, enhancements{lowercase name:
[…]}}`. Each entry is `{id, name, text, phase, turn, timing?, source, unit?}`: Warmind's own
phase/turn tagging of every unit ability, Detachment rule and Enhancement. One ability can appear
several times, once per phase.

### Effect specs (`QMa` per unit, `uS` per Detachment, `zu` for Custodes; hand-authored, partial)

Per rule: `{label, ruleName, auto, ownerScoped?, exclusiveKey?, phases[], appliesTo?, specs[]}`.
Each spec is `{side (attack|defense), scopeKind?, hitMod?, defWoundMod?, rerollHit?, rerollWound?,
rerollOne?, addKeywords[]?, attacksConst?, damageReduce?, weaponIf?, assumes[]}`. `auto:false`
means the player switches it on, the same idea as ProbHammer's condition toggles. `assumes` holds
the conditions taken for granted. Coverage is selective (≈ 3–15 units per faction). `zu` and `uS`
hold non-static fragments, so extracting them needs more than the plain literal walk. The bundle
also contains a regex-based parser from ability text to simulator modifiers (`critHitOn`,
`ignoreDebuffs`…), which suggests Warmind has a damage calculator.

### Comparison with BSData (2026-12-09)

A throwaway comparison matched Warmind datasheets by name against the frozen BSData snapshot
(2026-10-26), across all 28 factions. Agreed with the user:

- **Faction keywords** live in `cardFactionKeywords`, not `keywords`. The snapshot keeps them as
  `factionKeywords` and the import merges them into the datasheet's keywords.
- **Mixed weapon profile generations: Warmind is taken as-is.** Within a faction, older or
  Legends-style datasheets keep pre-codex profiles, and current ones have the new 11e profiles.
  For example, in Space Marines 17 datasheets (Assault Squad, Bike Squad, Command Squad,
  Tactical Squad…) have Bolt pistol S4 AP0 Pistol, and 18 (Intercessors, Eliminators…) have
  S5 AP-1 Close-quarters. Storm bolter, Multi-melta, Heavy Flamer and Lascannon are split the same
  way, as are Chaos vehicles (Falchion, Kratos, Cerberus). BSData showed the new profile everywhere.
  Each datasheet uses its own profile. Errors are Warmind's to fix.
- **Expected differences:**
  - The Space Marine family's 2026-12-07 codex update (statlines, profiles, points).
  - A ranged-only invulnerable save given as ability text rather than a footnoted value.
  - "N/A"/"–" for torrent skill and aircraft M.
  - Ork keywords written as "Lethal Hits (non-Monster/Vehicle)".
  - Enhancement weapons kept on the Enhancement (`grantsWeapon`) rather than on every eligible
    datasheet.
  - "Leader"/"Support" are not keywords in Warmind (nothing in ProbHammer reads them). Warmind
    adds "Frame", "Imperium" and "Chaos".
  - 82 datasheets only in Warmind (Forge World Titans, other chapters' characters, Tyranids and
    Orks the BSData closures didn't reach).
- **Not checked:** 94 datasheets with Feel No Pain in Warmind and none in BSData. This is likely
  an artifact of the comparison (BSData often names the ability a bare "Feel No Pain").

### Other tables (not 11e army data)

Horus Heresy prompts (`YAe`), Kill Team (`Hsa`, `Fsa`), Combat Patrol (`b9e`), a game mode with
BSData-like constraint ids (`RWe`), terrain layouts (`sxa`), patch notes (`Xya`).
