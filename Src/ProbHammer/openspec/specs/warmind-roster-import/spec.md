# warmind-roster-import Specification

## Purpose
Turns a Warmind share link or share code into a live `ArmyRoster`: resolving and decoding the shared
list, then building every unit, model line, loadout, attachment, Enhancement and Detachment from the
decoded choices and the Warmind catalogue snapshot.

## Requirements

### Requirement: Share Input Recognition
The system SHALL recognize, anywhere in submitted text, a Warmind share link
(`warmind.online/l/<CODE>` or `#/pretty?l=<CODE>`, where `<CODE>` is 10 characters from
`ABCDEFGHJKLMNPQRSTUVWXYZ23456789`, case-insensitive) or a share code (text starting `WMR1`, bare or
as `#/pretty?c=<code>`). Text with neither SHALL be rejected with a message saying what to paste.

#### Scenario: A pasted share link is recognized
- **WHEN** a user submits `https://warmind.online/l/YV99UC46Y2`
- **THEN** it is recognized as a share link with code `YV99UC46Y2`

#### Scenario: A share code is recognized without a link
- **WHEN** a user submits text beginning `WMR1` followed by the encoded list
- **THEN** it is recognized as a share code and needs no network call

#### Scenario: A GW-app text export is rejected with guidance
- **WHEN** a user submits a GW-app text export
- **THEN** the import fails with a message asking for a Warmind share link or share code

### Requirement: Share Link Resolution
For a share link, the system SHALL fetch the list's share code from Warmind's public list-link
service in one request, with a bounded timeout. An unknown code, a failed or timed-out request, or
an unexpected response SHALL fail the import with a message saying which of these happened.

#### Scenario: A valid link resolves
- **WHEN** a user submits a share link whose code Warmind knows
- **THEN** the system obtains that list's share code and continues as if the code had been pasted

#### Scenario: An unknown code is reported
- **WHEN** a user submits a well-formed share link whose code Warmind does not know
- **THEN** the import fails saying the link was not found, and nothing is saved

#### Scenario: Warmind is unreachable
- **WHEN** the list-link request fails or times out
- **THEN** the import fails saying Warmind could not be reached, suggesting pasting the share code
  instead, and nothing is saved

### Requirement: Share Code Decoding
The system SHALL decode a share code as `WMR1` followed by base64 of raw-deflate compressed JSON.
A code that fails to decode or decompress, or whose JSON lacks the list's faction or units, SHALL
fail the import. A list whose edition is not 11th SHALL fail the import, naming its edition.

#### Scenario: A corrupted code is reported
- **WHEN** a user submits a share code that is truncated part-way through
- **THEN** the import fails saying the share code could not be read

#### Scenario: A 10th edition list is reported
- **WHEN** a decoded list's edition is 10th
- **THEN** the import fails saying only 11th edition lists are supported

### Requirement: Only Standard Matched-Play Lists
A decoded list marked as Combat Patrol or as another special game type SHALL fail the import, saying
that only standard army lists are supported.

#### Scenario: A Combat Patrol list is reported
- **WHEN** a decoded list is marked as a Combat Patrol list
- **THEN** the import fails saying only standard army lists are supported, and nothing is saved

### Requirement: Datasheet Resolution
Each decoded unit SHALL resolve, by its datasheet id, to a datasheet in the snapshot of the unit's
allied faction when it records one, or of the list's faction otherwise. An id with no match SHALL
fail the import, naming the id and suggesting that the catalogue snapshot may need a refresh. A unit
whose datasheet Warmind marks as Legends SHALL fail the import, naming the unit and saying that
Legends units are not supported.

#### Scenario: An allied unit resolves in its own faction
- **WHEN** a decoded Black Templars list includes a unit recorded with allied faction
  `imperial-agents`
- **THEN** that unit resolves against the Imperial Agents datasheets

#### Scenario: Every unit of a real list resolves
- **WHEN** the decoded December Templars list (`/l/YV99UC46Y2`) is imported
- **THEN** all 11 units resolve to their Black Templars datasheets

#### Scenario: A unit newer than the snapshot is reported
- **WHEN** a decoded unit's datasheet id is not in the snapshot
- **THEN** the import fails naming that id and suggesting a catalogue refresh

#### Scenario: A Legends unit is reported
- **WHEN** a decoded Orks list includes Big Gunz, which Warmind marks as Legends
- **THEN** the import fails naming Big Gunz and saying Legends units are not supported, and nothing
  is saved

### Requirement: Model Lines From Model-Type Counts
Each model type with a non-zero count SHALL contribute model lines to its unit, using the statline
the snapshot resolves that model type to. Models of one type with identical loadouts SHALL share one
model line, and models with different loadouts SHALL get separate model lines.

A squad leader SHALL instead get a statline of its own: a copy of its resolved statline, named after
the model type and placed just before it, which its model lines use. A squad leader is the one model
type, among two or more sharing a resolved statline, that the snapshot fixes at exactly one model
(min 1, max 1), unless its name is that statline's name followed by " with " or " w/ " (a one-off
weapon swap). A statline with two or more such types has no squad leader.

#### Scenario: A model type splits by loadout
- **WHEN** a Crusader Squad lists 3 Initiates, 2 with "heavy bolt pistol and Initiate chainsword" and
  1 with "bolt rifle"
- **THEN** the unit has an Initiate model line of 2 and an Initiate model line of 1, each on the
  "Initiate" statline with its own weapons

#### Scenario: A zero-count model type contributes nothing
- **WHEN** a Scout Squad lists 0 Scouts with Heavy Weapon
- **THEN** the unit has no model line for that model type

#### Scenario: A squad leader gets its own statline
- **WHEN** a Plague Marines unit lists a Plague Champion (fixed at 1), 4 Plague Marines and a Plague
  Marine with Blight Launcher, all resolved to the "Plague Marine" statline
- **THEN** the Plague Champion's model line is on a "Plague Champion" statline with the Plague
  Marine values, listed before "Plague Marine", and every other model line stays on "Plague Marine"

#### Scenario: A one-off weapon swap is not a squad leader
- **WHEN** a Hyperadapted Raveners unit lists Raveners and a Ravener with Venom Bolt (fixed at 1),
  both resolved to the "Ravener" statline
- **THEN** both stay on the "Ravener" statline

#### Scenario: Several fixed-at-one types share a statline
- **WHEN** an Aquila Kill Team lists three Deathwatch Veteran types, each fixed at 1, all resolved to
  the "Deathwatch Veteran" statline
- **THEN** all three stay on the "Deathwatch Veteran" statline

### Requirement: Loadouts From Fixed Weapons And Chosen Options
A model's weapons SHALL be its model type's fixed weapons plus every weapon of each option chosen for
it. Options SHALL match by name ignoring case, after mapping a retired option name to its current
one. For a "one" option group, models with no recorded choice SHALL take the group's first option.
An unrecognized option name SHALL fail the import.

#### Scenario: Fixed weapons are always present
- **WHEN** a Repulsor Executioner lists only "heavy laser destroyer" and "Multi-melta"
- **THEN** its weapons also include Armoured Hull, Defensive Array, Heavy Onslaught Gatling Cannon
  and Twin Heavy Bolter

#### Scenario: A combined option contributes all its weapons
- **WHEN** an Initiate with Special Weapon has "heavy bolt pistol and power fist"
- **THEN** its weapons are Bolt Pistol and Knives and Fists (fixed) plus Heavy Bolt Pistol and Power
  Fist

#### Scenario: A retired option name still resolves
- **WHEN** a list saved earlier gives Initiates "heavy bolt pistol and Astartes chainsword"
- **THEN** those Initiates get the weapons of "heavy bolt pistol and Initiate chainsword"

#### Scenario: An unknown option fails the import
- **WHEN** a decoded unit names an option its model type does not have, even after migration
- **THEN** the import fails naming the unit, model type and option

### Requirement: Wargear-Granted Abilities
A chosen option that grants abilities SHALL give the unit each granted ability as an optional-grant
ability: with the text of the datasheet ability of that name when the datasheet has one, otherwise
with the option's own text. A chosen option with no weapons, no granted abilities and its own text
SHALL give an ability named after the option, in title case, with that text. A datasheet ability
that some option of the unit grants SHALL appear only when one of the unit's models has that option.

#### Scenario: An unchosen wargear ability is hidden
- **WHEN** a Lieutenant takes no storm shield
- **THEN** the unit has no "Storm Shield" ability, though the datasheet lists one

#### Scenario: A chosen wargear ability uses the datasheet's text
- **WHEN** a Lieutenant takes the storm shield option, which grants "Storm Shield"
- **THEN** the unit has a "Storm Shield" ability with the datasheet's Storm Shield text

#### Scenario: Wargear with only its own text becomes an ability
- **WHEN** a Kâhl records no crest, so takes the first option of its "Crest" group, "rampart crest"
- **THEN** the unit has a "Rampart Crest" ability with that option's text

### Requirement: Per-Model Loadouts
When a decoded unit records individual loadouts for a model type, each listed model SHALL get
exactly the options listed for it, and identical individual loadouts SHALL share one model line.

#### Scenario: Sword Brethren with individual loadouts
- **WHEN** a Sword Brethren Squad lists four Sword Brothers individually, three with heavy bolt pistol
  and master-crafted power weapon and one with heavy bolt pistol and thunder hammer
- **THEN** the unit has a model line of 3 and a model line of 1 with those weapons

### Requirement: Attachments From The Decoded List
A unit recorded as attached to another unit SHALL join that unit as a Leader, forming an Attached
Unit with it as Bodyguard; several units attached to one Bodyguard SHALL all join the same Attached
Unit. An attachment pointing at no unit in the list SHALL fail the import.

#### Scenario: Leaders join their Bodyguards
- **WHEN** the December Templars list attaches Grimaldus to the first Crusader Squad, the Marshal to
  the second and Helbrecht to a Sword Brethren Squad
- **THEN** the roster has three Attached Units with those Leaders and Bodyguards, and the other
  five units are standalone

### Requirement: Enhancements And Upgrades
A unit's recorded Enhancement (in its recorded Detachment, when one is recorded) or upgrade SHALL
resolve by name among the list's selected Detachments' Enhancements and upgrades and SHALL be given to that unit as an Enhancement ability with its text,
plus any ability or weapon profile it grants. A name found in none of them SHALL fail the import.

#### Scenario: An upgrade's text reaches the unit
- **WHEN** a Sword Brethren Squad records the upgrade "Furious Assault" and Assault Brethren is
  selected
- **THEN** the unit has a "Furious Assault" Enhancement ability with Assault Brethren's text for it

#### Scenario: A granted weapon is added to the bearer
- **WHEN** a Captain records the Enhancement "Imperium's Sword"
- **THEN** the Captain's model line includes the Imperium's Sword weapon profile

### Requirement: Detachments And Army Rules
Each decoded Detachment name SHALL resolve to the snapshot Detachment of that name, carrying its rule
text to the roster; an unknown name SHALL fail the import. A datasheet ability whose name matches one
of the faction's army rules SHALL be an Army Rule ability; other datasheet abilities SHALL be
Intrinsic.

#### Scenario: Three Detachments reach the army header
- **WHEN** the December Templars list selects Assault Brethren, Fist of the God-Emperor and Marshal's
  Household
- **THEN** the roster has those three Detachments, each with its own rule text

#### Scenario: An army rule on a datasheet is classified as such
- **WHEN** a Black Templars datasheet carries the ability "Combat Doctrines", one of the faction's
  army rules
- **THEN** that ability has Army Rule origin, not Intrinsic

### Requirement: Invulnerable Save From Statline And Ability
A model line's invulnerable save SHALL be its statline's value. With none, an "Invulnerable Save"
ability SHALL give: its value, when its text is a bare value or exactly an all-attacks phrasing; a
ranged-only value, for exactly a ranged-only phrasing; otherwise a caveated value carrying the
ability. "Invulnerable Save" abilities SHALL NOT appear in the general ability list.

#### Scenario: A statline value is used directly
- **WHEN** Chaplain Grimaldus's statline has InvSv 4+
- **THEN** his model line's invulnerable save is 4+, not caveated

#### Scenario: An all-attacks phrasing gives a plain value
- **WHEN** a datasheet's statline has no InvSv and its "Invulnerable Save" ability reads "This model
  has a 4+ invulnerable save." or "Every model in this unit has a 4+ invulnerable save."
- **THEN** its invulnerable save is 4+ against both melee and ranged attacks, not caveated, and the
  ability is not listed among the unit's general abilities

#### Scenario: A ranged-only phrasing gives a ranged-only value
- **WHEN** a datasheet's statline has no InvSv and its "Invulnerable Save" ability reads "Against
  ranged attacks, this model has a 5+ invulnerable save.", "Against ranged attacks only, this model
  has a 5+ invulnerable save." or "Models in this unit have a 5+ invulnerable save, but only against
  ranged attacks."
- **THEN** its invulnerable save is 5+ against ranged attacks and none against melee attacks, not
  caveated

#### Scenario: Any other phrasing is caveated
- **WHEN** a datasheet's statline has no InvSv and its "Invulnerable Save" ability reads "Models in
  this unit have a 5+ invulnerable save, improved to 4+ against melee attacks."
- **THEN** its invulnerable save is a caveated 5+ carrying that ability

### Requirement: Army Metadata
The roster SHALL carry the list's name, the faction's name, the Detachments, the points limit, the
battle size implied by the points limit, the force disposition and the points spent, where points
spent is the sum over units of the recorded pricing tier's points plus recorded wargear,
Enhancement and upgrade points.

#### Scenario: Points add up as Warmind shows them
- **WHEN** the December Templars list is imported
- **THEN** the roster reports 1550 points spent of a 2000-point limit, battle size Strike Force
