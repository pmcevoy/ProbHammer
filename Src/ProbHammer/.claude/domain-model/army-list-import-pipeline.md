# Army List Import Pipeline

Connects a Warmind share link or code to `/LivePlay`: `text → WarmindShareInput → (link:
WarmindListLinkClient) → share code → WarmindShareCode.Decode → WarmindRosterMapper.Map (against the
WarmindCatalogue snapshot) → ArmyRoster → /LivePlay`. The session holds only the share code; every
request decodes and rebuilds fresh, without contacting Warmind again. Decoding and mapping rules are
in `warmind-roster-import.md`; the snapshot in `warmind-catalogue-snapshot.md`.

### Detachment Rule Keyword Target Resolution (`apply-detachment-rule-keyword-targets`)

Full requirements: `openspec/changes/apply-detachment-rule-keyword-targets/`. Once every unit and
Detachment rule text is resolved, matches each Detachment rule's own text against
the resolved roster's units, so a rule like Marshal's Household's "Faith-Fuelled Resolve" ("Friendly
SWORD BRETHREN SQUAD units have +1 OC.") - previously reference-only text printed in the Army Header
- is actually applied to the matching unit(s).

```
DetachmentRuleInboundAbilityResolver.Apply(units: IReadOnlyList<ICombatUnit>,
    detachments: IReadOnlyList<ResolvedDetachment>, classifications: AbilityClassificationCatalogue)
                                       // Domain.Roster, independent of the import source. For each
                                       // DetachmentRule across every ResolvedDetachment, looks up its
                                       // Text in the ability-classification catalogue. When a
                                       // classification exists and its Target is a KeywordRuleTarget,
                                       // appends one synthesized Ability (Name/Text verbatim from the
                                       // DetachmentRule, Scope Unit, Origin DetachmentRule - see
                                       // AbilityOrigin's own doc comment) to InboundAbilities for
                                       // every unit whose KeywordResolution.EffectiveKeywords
                                       // contains every one of the target's keywords (case-
                                       // insensitive). A rule with no classification, or whose
                                       // Target is not KeywordRuleTarget, attaches nothing.
```

Downstream consumption: `AttachedUnitAggregator.BuildAbilities` reads `InboundAbilities` as a second
"reported once, belonging to no single component" source (see "Roster Context" in
roster-context.md's `Abilities` section); `AttachedUnitAggregator.TryGetStatlineClassification`/
`IsBearerOf` (the `statline-flag-rules` bearer-scope check) treat a `DetachmentRule`-origin ability
as WholeUnit-scoped regardless of its own classified `Target`, since its keyword target has already
been evaluated against the resolved roster by this resolver. `AttachedUnitAggregator.BuildWeapons`'
own bearer-scope check has no such exception - a keyword-targeted Detachment rule never reaches a
weapon (see ability-classification-catalogue.md).

### Session-Backed Import (`ProbHammer.Web`)

`ISessionArmyListStore`/`IArmyRosterProvider` accept/return `StoredArmyImport`
(`Domain.Import.StoredArmyImport`), a `[JsonPolymorphic]` wrapper whose live variant is
`WarmindArmyImport(ShareCode)` (discriminator `warmind`); a link is stored as the code it resolved
to. `SessionArmyListStore.Load` returns `null` when the stored discriminator is unknown (a list saved
by a removed format), so such a session simply has no list.

```
ISessionArmyListStore.Save(ISession, StoredArmyImport)
                     .Load(ISession) -> StoredArmyImport?
                                       // see interface's own doc comment; every request re-builds
                                       // fresh via IArmyRosterProvider, never re-reading a built
                                       // ArmyRoster from storage.
                     .GetOrAssignImportId(ISession) -> string
                                       // a GUID written by every Save (session key ArmyImportId);
                                       // a session saved before ids existed is assigned one here.

IArmyRosterProvider.Build(StoredArmyImport) -> ArmyRosterBuildResult
                                       // decodes the share code, runs WarmindRosterMapper.Map and
                                       // WarmindRuleGlossaryBuilder.Build, then
                                       // DetachmentRuleInboundAbilityResolver.Apply(roster.Units,
                                       // roster.Detachments, classifications), mutating each matched
                                       // unit's InboundAbilities in place (see roster-context.md).

ImportModel (/Import Razor Page)      // paste box + submit. WarmindShareInput.Recognize, then a
                                       // link goes through IWarmindListLinkClient.ResolveAsync;
                                       // validates via IArmyRosterProvider.Build BEFORE
                                       // ISessionArmyListStore.Save, so a failed re-import never
                                       // touches a previously-successful session. Catches
                                       // WarmindImportException/AmbiguousCharacteristicException and
                                       // reports the message on the page; any other exception type
                                       // is an unhandled bug. A credit line names Warmind.
                                       // [IgnoreAntiforgeryToken] + a manual IAntiforgery check
                                       // first: a stale form (Safari restoring the tab after the
                                       // browser-session antiforgery cookie is gone) re-renders with
                                       // its text and an "expired" message instead of a blank 400.
                                       // A successful Save also clears IPhaseTurnStore. Shows a
                                       // "Back to current list" link when the session has a list.

LivePlayModel.OnGet()                 // loads the session's StoredArmyImport; redirects to /Import
                                       // if absent, otherwise builds via IArmyRosterProvider and
                                       // renders unaware of which pipeline produced it. Renders the
                                       // import id as <main data-import-id>.
                                       // RebuildRoster (casualty rebuild) takes the roster's Units
                                       // as an explicit parameter rather than reading
                                       // Examples.View.MyArmyRoster() internally.
LivePlayCasualtyService.SyncAsync()   // loads the session's StoredArmyImport itself before calling
                                       // RebuildRoster; an empty batch OR no active session import
                                       // both short-circuit to an empty response.
```

`Program.cs` reintroduces `AddSession`/`UseSession` (removed by `archive-10e-pipeline`; brought
back for per-session `StoredArmyImport` storage, not the old `Enricher` cache). The
`IDistributedCache` backing `AddSession` is environment-dependent: `AddDistributedMemoryCache`
(in-process, gone on restart) unless configuration key `Gcs:BucketName` is set, in which case
`GoogleCloudStorageDistributedCache` (`Services/GoogleCloudStorageDistributedCache.cs`) backs it
instead - GCS objects under `sessions/{sessionId}` in the one bucket
`terraform/cloud-run-iap.tf`'s `google_storage_bucket.state` provisions, so a session survives
Cloud Run scaling an idle `min_instance_count = 0` service to zero. `Gcs__BucketName` is only set
by that Terraform (the Cloud Run service's own env var); local `docker compose up` never sets it,
so local dev is unaffected and needs no GCS credentials. The same bucket, under `dataprotection/`,
also takes over from the default (otherwise-ephemeral, per-instance) DataProtection key ring via
`PersistKeysToGoogleCloudStorage` - same conditional, same reasoning: without it, a fresh key on
every cold start silently invalidates every existing session cookie. `GoogleCloudStorageDistributedCache`
deliberately ignores `DistributedCacheEntryOptions`' own expiration (Set/Refresh only bump the
object's `CustomTime`) - a session should keep working across an arbitrarily long gap between
turns, so GCS's own lifecycle rule (delete unset for 14 days) is storage cleanup only, not
session-expiry enforcement. Because of that, `AddSession`'s own `IdleTimeout` option (set to 7 days,
alongside `Cookie.MaxAge`) is largely cosmetic - it feeds `DistributedCacheEntryOptions`, which this
cache ignores, so it doesn't gate whether a session's GCS-backed data is still readable. Both are set
only when `Gcs:BucketName` is configured (the same gate as the cache/DataProtection wiring above) -
local `docker compose up`'s in-memory cache dies with the process regardless of cookie lifetime, so
it keeps ASP.NET Core's own 20-minute default rather than promising a week it can't deliver. The
setting that actually matters for a returning player is `Cookie.MaxAge`: the session cookie is non-persistent
by default (gone once the browser fully closes), so without it a week-old GCS object would be
unreachable regardless of the bucket's own 14-day retention. `Program.cs` also registers
`WarmindCatalogue` as a singleton rooted at `Warmind:RootDirectory` (default `"Warmind"`, resolved
against `IWebHostEnvironment.ContentRootPath`), the checked-in snapshot at
`src/ProbHammer.Web/Warmind/`. `IWarmindListLinkClient` is a typed `HttpClient` (5 s timeout) that
POSTs `{"p_code": code}` to `Warmind:ListLinkUrl` with `Warmind:AnonKey` as `apikey` and `Bearer`
(Warmind's public browser key, so configuration, not a secret). A `null` or empty reply is "not
found"; a failed or timed-out request is "unreachable", suggesting the share code instead; anything
not starting `WMR1` is "unexpected reply". Only link resolution uses the network, so Cloud Run needs
outbound HTTPS to Warmind's Supabase host and nothing else.

The site root `/` is a minimal-API redirect to `/LivePlay` (`Program.cs`), which itself falls back
to `/Import` without a list - so `/Import` has exactly one route. A new list starts a fresh game:
`ImportModel` clears the session's phase/turn on a successful save, and `live-play.js`'s
`resetStateForNewImport` drops the browser's `probhammer.livePlay.*` casualty/status/activation
maps when the page's `data-import-id` differs from the stored `probhammer.livePlay.importId`.
State with no stored id (recorded before ids existed) is kept, so a deploy doesn't wipe a game in
progress. Visiting `/Import`, or a failed import, resets nothing.
