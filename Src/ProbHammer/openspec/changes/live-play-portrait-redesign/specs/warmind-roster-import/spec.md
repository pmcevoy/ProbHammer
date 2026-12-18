## MODIFIED Requirements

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
