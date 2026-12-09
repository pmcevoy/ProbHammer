# army-list-import Specification

## Purpose

Provides the page and per-session storage that let a user submit a Warmind share link or share
code, have it built against the Warmind catalogue snapshot, and have the result served to
`/LivePlay` for that user's session — reporting failures back to the user rather than crashing.

## Requirements

### Requirement: Import Failure Reporting
When resolving, decoding or building a submitted share link or code fails, the system SHALL report
the failure back to the user on the import page, including the diagnostic produced by the failing
stage, rather than allowing an unhandled exception to reach the user or discarding the session's
existing import (if any).

#### Scenario: Unparseable text is reported without crashing
- **WHEN** a user submits text containing neither a Warmind share link nor a share code, or a share
  code that cannot be decoded
- **THEN** the import page shows the diagnostic, and no unhandled exception reaches the user

#### Scenario: An unresolvable unit or weapon name is reported without crashing
- **WHEN** a user submits a share link or code that decodes but names a datasheet, option,
  Enhancement or Detachment the catalogue snapshot does not have
- **THEN** the import page shows that diagnostic, and no unhandled exception reaches the user

#### Scenario: A failed import leaves a previously-successful session import untouched
- **WHEN** a user with an already-successful session import submits a share link or code that
  fails to import
- **THEN** the session's existing imported army list is left unchanged, and `/LivePlay` continues
  to render it

#### Scenario: An unreachable Warmind is reported without crashing
- **WHEN** a user submits a share link and Warmind's list-link service cannot be reached
- **THEN** the import page says so and suggests pasting the share code instead, and no unhandled
  exception reaches the user

### Requirement: Per-Session Roster Storage
The system SHALL store a successfully-submitted army list in the submitting user's session, keyed
independently per session, so that concurrent users each see only their own imported army list. On
each subsequent request needing the roster — including `/LivePlay` page renders and casualty
adjustments — the system SHALL rebuild the `ArmyRoster` fresh from the session's stored share code
rather than caching the built roster itself, and SHALL NOT contact Warmind again to do so.

#### Scenario: Two concurrent sessions each see their own imported army list
- **WHEN** two different users each submit a different army list in their own session
- **THEN** each user's `/LivePlay` renders only the army list they themselves imported

#### Scenario: A roster is rebuilt fresh from the stored parsed list on every request
- **WHEN** a session's stored army list is used to render `/LivePlay` more than once (e.g. across a
  page reload or a casualty adjustment)
- **THEN** each render rebuilds the `ArmyRoster` from that same stored share code rather than
  reusing a previously-built `ArmyRoster` instance, without a request to Warmind

### Requirement: Site Root Opens The Current List
A request for the site root `/` SHALL redirect to `/LivePlay`, so a session with a current list
sees it, and a session without one reaches the import page through `live-play-view`'s "Live Play
Redirects Without An Active Import" requirement.

#### Scenario: The root shows the current list
- **WHEN** a user whose session has a successfully imported list opens `/`
- **THEN** they are redirected to `/LivePlay`, which renders that list

#### Scenario: The root reaches the import page when there is no list
- **WHEN** a user whose session has no imported list opens `/`
- **THEN** they end up on the import page

### Requirement: Expired Import Form Is Reported
When an import submission fails its request-forgery check (e.g. the page was restored from a
browser's tab cache after the cookie it pairs with was discarded), the system SHALL re-render the
import page with the submitted text still in place and a message asking the user to submit again,
rather than returning an empty error response. The submission SHALL NOT be imported, and the
session's existing list SHALL be left unchanged.

#### Scenario: A stale form shows a message and keeps the pasted text
- **WHEN** a user submits the import form after its request-forgery cookie has been discarded
- **THEN** the import page is shown with a message to submit again, the pasted text is still in
  the text box, and the session's existing list is unchanged

#### Scenario: Submitting again from the re-rendered page succeeds
- **WHEN** the user submits the re-rendered page from the previous scenario with valid export text
- **THEN** the import succeeds and redirects to `/LivePlay`

### Requirement: Import Page Links Back To The Current List
When the session has a successfully imported list, the import page SHALL show a link to
`/LivePlay`. Opening the import page SHALL NOT change the session's list or any game state.

#### Scenario: A user who opened Import by mistake can go back
- **WHEN** a user with a current list opens the import page and follows its link to `/LivePlay`
- **THEN** `/LivePlay` renders the same list with the same casualties, unit status, condition
  activations and phase/turn as before

#### Scenario: No back link without a current list
- **WHEN** a user whose session has no imported list opens the import page
- **THEN** no link to `/LivePlay` is shown

### Requirement: A Successful Import Starts A Fresh Game
A successful import SHALL reset the session's phase/turn selection to its default, and the first
`/LivePlay` render of the new import SHALL clear the browser's recorded casualties, half-strength
overrides, Battle-shocked flags and condition activations. A failed import SHALL reset none of
these. A session saved before imports were distinguishable SHALL keep its browser state.

#### Scenario: A new list starts with no casualties
- **WHEN** a player who has marked casualties on their current list successfully imports a list
- **THEN** `/LivePlay` shows every unit of the new list at its initial counts, with no unit
  half-strength or Battle-shocked and no condition activated

#### Scenario: A new list starts at the default phase/turn
- **WHEN** a player who has selected Their Turn / Charge successfully imports a list
- **THEN** `/LivePlay` shows the default phase/turn selection

#### Scenario: A failed import keeps the game state
- **WHEN** a player with marked casualties submits export text that fails to import
- **THEN** `/LivePlay` still shows the previous list with the same casualties and phase/turn

#### Scenario: Reloading after a new import keeps the new game's state
- **WHEN** a player imports a list, marks casualties on it, and reloads `/LivePlay`
- **THEN** the marked casualties are still shown

### Requirement: Warmind Share Submission
The system SHALL provide a page where a user can paste a Warmind share link or share code and submit
it. On submission, the system SHALL resolve and build it per `warmind-roster-import`. On success, it
SHALL store the list's share code in that user's session and redirect the user to `/LivePlay`.

#### Scenario: A successful share-link import redirects to /LivePlay
- **WHEN** a user submits a Warmind share link that resolves and builds successfully
- **THEN** the user is redirected to `/LivePlay`, which renders the imported army

#### Scenario: A successful share-code import redirects to /LivePlay
- **WHEN** a user submits a Warmind share code that decodes and builds successfully
- **THEN** the user is redirected to `/LivePlay`, which renders the imported army

### Requirement: A List Stored By A Removed Format Is Treated As No List
A session whose stored list was saved by a format the system no longer imports SHALL be treated as
having no imported list.

#### Scenario: A session from before the Warmind import opens LivePlay
- **WHEN** a user whose session holds a GW-app text import saved before this change opens
  `/LivePlay`
- **THEN** they end up on the import page, with no error shown
