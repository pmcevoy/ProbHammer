# Spec Delta

## MODIFIED Requirements

### Requirement: Vocabulary resolution at collect
When collecting results, the classifier SHALL resolve every name drawn from the catalogue snapshot's
vocabulary - weapon keywords (granted and replaced), granted ability names, named-weapon selector
names, and target keywords - against the extracted corpus, storing the canonical form alongside the
verbatim text. A name that doesn't resolve SHALL demote the record's effective coverage from
`complete` to `partial` and be listed with the record, while the model's own classification stays
unchanged.

#### Scenario: A weapon keyword in rules-text form
- **WHEN** a classification grants the weapon keyword `"[ANTI-VEHICLE 4+]"`
- **THEN** the record keeps that verbatim text and also stores the catalogue snapshot's own spelling
  of the keyword, including its value

#### Scenario: An unrecognized weapon keyword
- **WHEN** a granted weapon keyword matches no weapon keyword in the corpus
- **THEN** the record's effective coverage status is `partial` and the keyword is listed as unresolved

#### Scenario: A granted ability outside any fixed list
- **WHEN** a classification grants an ability such as `"Scouts 9\""` that resolves against the rules
  glossary or the catalogue snapshot's ability names
- **THEN** the grant is kept, with no allowlist restriction

#### Scenario: An unresolvable granted ability
- **WHEN** a granted ability name resolves against neither the rules glossary nor the catalogue
  snapshot's ability names
- **THEN** the record's effective coverage status is `partial` and the ability is listed as unresolved

#### Scenario: A plural weapon name
- **WHEN** a named-weapon selector records `"heavy bolters"`
- **THEN** it resolves to the corpus weapon name `Heavy Bolter`

#### Scenario: A fused target keyword
- **WHEN** a target keyword such as `"LEAGUES OF VOTANN INFANTRY"` matches no unit keyword in the
  catalogue snapshot
- **THEN** the record's effective coverage status is `partial`
