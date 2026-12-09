---
name: query-wh40k-json
description: Query the checked-in Warmind catalogue snapshot (faction files, weapon keywords, manifest) and the ability-classification JSON in this repo using jq instead of writing throwaway Python/.NET scripts. Use whenever you need to inspect a datasheet's statlines/weapons/abilities/wargear options, a Detachment's rules or Enhancements, or search across every faction for a name or rule text.
---

# Querying wh40k JSON with jq

`jq` is on PATH. Use it instead of a throwaway script whenever the task is "look something up in
a JSON file". Run these from `src/ProbHammer.Web/Warmind/`.

## Where the JSON lives

- `src/ProbHammer.Web/Warmind/factions/<faction-id>.json`: one file per faction (28), the
  catalogue the app reads. Layout and refresh procedure:
  `.claude/domain-model/warmind-catalogue-snapshot.md`.
- `src/ProbHammer.Web/Warmind/weapon-keywords.json`: the weapon-keyword glossary, keyed by
  lowercase keyword.
- `src/ProbHammer.Web/Warmind/manifest.json`: the bundle the snapshot came from and when.
- `src/ProbHammer.Web/Data/ability-classifications.json`: the exported ability classifications.
- `data/*.wmr1`: captured Warmind share codes (base64 of raw-deflate JSON; decode in C# with
  `WarmindShareCode.Decode`, not jq).

## Faction file shape

Top level: `id`, `name`, `armyRules[]`, `detachments[]` (`name`, `rules[]`, `enhancements[]`,
`upgrades[]`, `stratagems[]`), `units[]`. A unit has `id`, `name`, `legends?`, `role`,
`keywords[]`, `factionKeywords[]`, `statlines[]` (`label`, `M`, `T`, `Sv`, `W`, `Ld`, `OC`,
`InvSv?`), `weapons[]` (`name`, `kind` ranged/melee, `range`, `a`, `skill`, `s`, `ap`, `d`,
`keywords[]`), `abilities[]` (`name`, `description`), `pricing[]`, `attachTo[]`, and
`composition.models[]` (`name`, `statline`, `min`, `max`, `fixedWeapons[]`, `weaponGroups[]`
with `kind` one/optional/multi, `max`, `options[]`).

```bash
F=factions/black-templars.json

# Every datasheet id and name
jq -r '.units[] | "\(.id)\t\(.name)"' "$F"

# One datasheet's full JSON
jq '.units[] | select(.id == "impulsor")' "$F"

# Statlines only
jq -c '.units[] | select(.id == "impulsor") | .statlines[]' "$F"

# Abilities, name and text
jq -r '.units[] | select(.id == "impulsor") | .abilities[] | "\(.name): \(.description)"' "$F"

# Model types and their wargear groups, option names only
jq -c '.units[] | select(.id == "crusader-squad") | .composition.models[]
  | {name, statline, min, max, groups: [.weaponGroups[]? | {name, kind, max, options: [.options[].name]}]}' "$F"

# Army rules, and each Detachment's rules and Enhancements
jq -r '.armyRules[].name' "$F"
jq -c '.detachments[] | {name, rules: [.rules[].name], enhancements: [.enhancements[].name]}' "$F"
```

## Searching across every faction

```bash
# Which factions define a datasheet named "X"?
jq -r --arg n "Captain" '.units[] | select(.name == $n) | "\(input_filename)\t\(.id)"' factions/*.json

# Abilities whose text mentions a phrase
jq -r --arg p "Fights First" '.units[] as $u | $u.abilities[]
  | select(.description | contains($p)) | "\(input_filename)\t\($u.name)\t\(.name)"' factions/*.json

# Legends datasheets per faction
jq -r '[.units[] | select(.legends)] | "\(input_filename)\t\(length)"' factions/*.json

# A weapon keyword's glossary entry
jq '.["sustained hits"]' weapon-keywords.json
```

## Tips

- Double-quote file paths.
- Weapon names with firing modes start `➤ ` and end ` - <mode>`.
- `input_filename` names the file a match came from when querying several files.
