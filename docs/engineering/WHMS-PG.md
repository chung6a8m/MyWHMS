# WHMS-PG — PostgreSQL engineering contract

**Authority:** [OWN-WHMS-PG-01](../decisions/PG-01-POSTGRESQL-CI-FIRST.md), approved 2026-12-13 (UTC+07).

**Branch:** `v2`; PG-00 documentation/static review LOCAL_VERIFIED. PG-01 is IMPLEMENTED_CANDIDATE / LOCAL_VERIFIED / CI_VERIFIED: local `d66789d` and hosted `65cc659` each pass 140/140, both SQL Server runtimes pass 84/84, and all five hosted jobs succeed. Integrated FR-I1 review is resolved by the Approved scoped fix at `befccda`; original Task 1–4 approvals remain retained. [Implementation evidence](../acceptance/evidence/WHMS-PG-01-IMPLEMENTATION.md). Owner implementation acceptance of PG-00/01 is NOT_RECORDED; [PG-02](../acceptance/evidence/WHMS-PG-02-IMPLEMENTATION.md) is [CLOSED / OWNER_ACCEPTED](../acceptance/evidence/WHMS-PG-02-CLOSEOUT.md) (CI_VERIFIED at `40d41f9d`). PG-03A IN_PROGRESS / runtime NOT_VERIFIED; [Task 1 CLOSED / OWNER_ACCEPTED](../acceptance/evidence/WHMS-PG-03A-TASK1-CLOSEOUT.md) on v2, Task 2 next. PG-03B/C and PG-04–PG-06 remain PLANNED.

**Scope:** additional PostgreSQL support with continued SQL Server support, one Serenity application and unchanged business policy. [Roadmap](../roadmap/WHMS-PG-ROADMAP.md) · [Audited source map](WHMS-PG-SOURCE-MAP.md).

**Final-review correction FR-I1:** the original 96-assertion results are historical. The [scoped correction record](../acceptance/evidence/WHMS-PG-01-FINAL-FIX.md) preserves actual old-application RED, provider-reuse diagnostics, final **140/140 local and hosted** execution, both actual **84/84 SQL Server** paths, **89/89** independent hosted reconciliation and the Approved scoped review. Creation-time identity plus constructor-first native completion tracking rejects a completed owner before provider access/mutation, including same-connection successor reuse and native endpoint callbacks. The separate [PG02-STRING-01 decision](../decisions/PG02-STRING-01-CATALOG-NAMES.md) governs catalog equality. PG-02 verifies distinct native matches under the existing search semantics and retains all observations under [PG02-11-B](../decisions/PG02-11-B-NATIVE-CONSOLE.md).

## Operating boundaries

Use fresh, disposable PostgreSQL databases and synthetic data. CI is the primary reproducible qualification route; a laptop PostgreSQL installation is optional. Do not run destructive fixture operations against an Owner database. Preserve failures and diagnostics before fixture cleanup. A missing environment leaves a case NOT_VERIFIED or BLOCKED, never silently skipped or converted to PASS.

Use the [development workflow](DEVELOPMENT_WORKFLOW.md), [testing policy](TESTING_CI_POLICY.md) and [incremental requalification contract](INCREMENTAL_REQUALIFICATION.md). Prepare the complete impact plan before expensive verification. Shared dependency, initialization, security, migration selection and harness changes can affect SQL Server even when its business source is untouched. Existing acceptance retains its original SHA/provider/environment; PostgreSQL needs its own evidence.

| Component | Workstream contract |
|---|---|
| .NET SDK | Exactly 10.0.405; approved roll-forward policy unchanged |
| Shared frameworks | Microsoft.NETCore.App and Microsoft.AspNetCore.App exactly 10.0.16 |
| Framework/migration libraries | Serenity 10.12.1; FluentMigrator 8.0.1 |
| PostgreSQL application driver | Npgsql 10.0.3; register `Npgsql.NpgsqlFactory` under `Npgsql` |
| PostgreSQL test server | 18.7; fixed CI image tag and observed immutable image identity/digest in evidence |
| Node | Exactly 24.23.0 |
| Build profile | Default for CI; LaptopWinX64 only when explicitly selected for Windows laptop publication |
| Dependencies | Regenerate both application lockfiles through restore; source/profile-specific locked restore; no unrelated updates |

## Provider and migration selection

`Npgsql` must select the Postgres dialect and PostgreSQL migration stream. Check the provider/dialect pair before database creation, factory access or migration work. Reject unknown, mismatched and retired providers with an observable error; keep retained SQL Server and SQLite registration behavior within its existing scope. A registered runner does not establish database or business support.

SQL Server uses its existing historical stream and migration IDs. **Do not edit, retag, rename or renumber any file under `Migrations/DefaultDB/`.** New PostgreSQL schema work belongs to an explicit PostgreSQL stream. Discovery must exclude SQL Server business migrations before the runner executes; wrapping failing T-SQL in exception handlers is not a selection strategy.

The five candidate shared identity/foundation migrations are:

| Migration ID | Existing source suffix | Required PostgreSQL qualification |
|---|---|---|
| `20141103140000` | `20141103_1400_Initial` | Users/languages schema, seed and identity allocation |
| `20141111113000` | `20141111_1130_Permissions` | Role/user permissions, keys, references and boolean representation |
| `20160515072600` | `20160515_0726_UserPreferences` | Preference storage and unique composite key |
| `20161029130000` | `20161029_1300_ExceptionLog` | Exception schema, GUID/boolean/timestamp and indexes |
| `20261105120000` | `20261105_1200_NormalizedUsernameAndEmail` | Dialect-aware normalization, required/nullable columns, uniqueness and login lookup |

Their reuse is conditional on real PostgreSQL execution. PG-01's initial expected applied vector is those five IDs in that order. If implementation needs an additional PostgreSQL foundation migration, amend the reviewed expected vector in [PG-01 acceptance](../acceptance/WHMS-PG-01.md#expected-foundation-schema) and its fixture before executing it. Never derive expectations from discovered migration types or `VersionInfo`. No business migration `20261207_0100`–`20261207_2300` belongs to foundation. Preserve SQL Server's explicit 28-version expectation and its separate four-version historical baseline.

Create/resolve schema `dbo` before accessing the migration version table. Migration conventions and runtime schema resolution must agree, including provider-aware user-table metadata and unqualified Serenity Row names. Record the selected migration types/IDs before execution and the actual applied IDs afterward. A fresh and repeated real application `migrate` command must agree with the independent vector and schema oracle. Repeated initialization preserves descriptions, applied timestamps, seeded users and sentinel data.

## Identifiers and data types

Use `dbo` with quoted PascalCase table/column identifiers, for example `dbo."Users"` and `"UserId"`. PostgreSQL's effective search path/default schema must resolve the same objects as migrations and metadata. Do not create a shadow identity schema in `public` or let a session silently resolve a different table. Explicit SQL must follow the same naming policy; do not globally replace strings in historical SQL Server source.

| Domain value | Required PostgreSQL representation and checks |
|---|---|
| Quantity, unit price, unit cost | `numeric(19,6)`; retain exact decimal boundaries, zero, signs and overflow behavior |
| UOM conversion factor | `numeric(19,9)`; preserve frozen exact conversion and supported bounds |
| Inventory/monetary value | `numeric(28,6)`; midpoint-to-even at the approved persistence boundary; full depletion removes exact remaining value |
| Tax rate | `numeric(9,6)`; maintain the existing tax-exclusive PO/SO policy |
| UTC instant | `timestamp with time zone` for new business UTC instants, written/read with an explicit UTC CLR representation; verify expected precision and exact instant |
| Business/document date | `date`, with explicit `DateOnly` or reviewed typed conversion; no implicit timezone conversion or locale-dependent parsing |
| Inherited foundation timestamp | Inspect the actual FluentMigrator result; `timestamp without time zone` and its CLR `DateTime.Kind` must be handled explicitly rather than assumed to be a UTC instant |
| Identity / command revision | Match each contract's `integer` or `bigint`; use typed CLR reads and exact browser-facing strings for bigint values beyond JavaScript's safe integer range |
| Boolean / state / GUID | Preserve the Row/domain contract; test PostgreSQL boolean, smallint/state and UUID mappings instead of assuming SQL Server scalar CLR types |

The foundation fixture must round-trip representative numeric values, a UTC instant, a business date and a bigint value using typed reads and independent expected values. It may use fixture-owned probe tables inside its disposable database for types not yet in the foundation schema. This verifies driver/type behavior only; it does not qualify future quantity, costing, rounding or workflow policies. Dynamic scalar casts and string-formatted SQL must not conceal provider type differences.

## Foundation capability boundary

PG-01 contains identity schema, migration execution, login/session basics and a narrowly tested authenticated foundation read. Implement an explicit allowlist or equivalent bounded policy. Its receipt must identify exact allowed methods/routes and any parameter restrictions. Login GET and POST, its static/dynamic dependencies, an authenticated identity read and signout must work through the real published process with cookies and antiforgery. Revalidate permissions and account identity as the existing application requires.

Existing source surfaces suitable for that proof are `Account/Login`, `Account/Signout`, bounded `Account/SessionStatus` and an identity read such as `Services/Administration/User/List`. They are candidates to test, not a blanket approval of all Account, Administration or DynamicData actions. `SessionStatus?refreshWarehouseScope=true` can read unported warehouse tables: reject that capability before its database work until PG-02, even though basic session status is a foundation concern. Review dynamic lookup/script endpoints, navigation and redirects for similar indirect business reads. An unavailable dashboard must not turn successful login into an unhandled database error.

Until their milestone is verified, master data, warehouse scope, inventory, purchasing, sales, transfers, adjustments, counts, returns, reports, exports/print data, attachments, Todo, profile and Mobile API remain unavailable on PostgreSQL. Test direct requests as well as UI/navigation. Rejection must be an explicit unsupported-capability response before the denied feature opens/queries its database; a missing table exception is not acceptable evidence. The policy must preserve SQL Server's existing routes and authentication/authorization behavior. Extend PostgreSQL capability registration only with the corresponding migration and acceptance evidence.

### Implemented foundation policy

`DatabaseCapabilities` is the single code-owned policy for request admission,
permission keys, native navigation and the client permission envelope. It activates
only for a validated `Npgsql`/Postgres Default connection. Actual initialization
requires `Search Path=dbo` alone, with no `search_path` override in `Options`, and
rejects invalid settings before database creation. Registration-only migration
probes do not parse a connection string or contact a database. PostgreSQL uses
FluentMigrator's `dbo` default-schema convention; retained providers keep their
existing default conventions. The native migration predicate is composed with the
five shared types and explicit `PostgresMigration` subclasses, retaining dimensioned
tag matching. No additional foundation stamping version is introduced.

Requests use resolved controller/action metadata and the method below, rather than
trusting a route prefix or a configuration switch. An additional action on an
existing controller is unavailable until deliberately added. Native permission,
session-account and antiforgery checks continue to apply to admitted requests.

| Surface | Admitted methods and actions |
|---|---|
| `Account/Login` | GET page; POST credentials |
| `Account/AccessDenied` | GET |
| `Account/Signout`, `Account/KeepAlive` | GET and POST |
| `Account/SessionStatus` | GET; all three refresh flags bind explicitly from query. `refreshToken` and `refreshAuthorization` retain native same-account semantics. `refreshWarehouseScope` must be absent or a single explicit `false` (case insensitive); true, duplicate, empty or malformed query values are unavailable. Form, body and route values cannot select or override these flags. |
| `/` (`DashboardPage.Index`) | GET; localized foundation status, no warehouse dashboard queries |
| `Administration/User`, `Administration/Role`, `Administration/Language` | GET Index pages |
| `Services/Administration/User`, `Role`, `Language` | POST Create, Update, Delete, Retrieve and List |
| `Services/Administration/UserPermission`, `RolePermission`, `UserRole` | POST List and Update; UserPermission additionally admits POST ListRolePermissions and ListPermissionKeys |
| `Services/Extensions/UserPreference` | POST Retrieve and Update |
| `DynamicData/{name}` | GET only for the individually named data-capable foundation scripts below, whose native types implement `IGetScriptData`; native permission checks still apply |
| `DynJS.axd/{name}.js` / `.css` | GET for the data-capable names and script-only bundles/local-text packages below; native script permission checks still apply |

The names admitted through both transports are `RemoteData.UserData`,
`RemoteData.Administration.PermissionKeys`, `RemoteData.Administration.ImplicitPermissions`,
`Lookup.Administration.Language`, `Lookup.Administration.Role`,
`Lookup.Administration.User`, `Form.Membership.Login`, the `Form.Administration`
and `Columns.Administration` names for User, Role and Language, and `RegisteredScripts`.
Their native DataScript, LookupScript, PropertyItemsScript and RegisteredScripts
types implement `IGetScriptData`. Script-only `ColumnAndFormBundle`, `Bundle.Base`,
`CssBundle.Base`, `CssBundle.Base.rtl`, `Bundle.LayoutScriptFiles`,
`CssBundle.LayoutCssFiles` and `LocalText.Site.{language}.Public` metadata packages
are admitted only through DynJS. Their native bundle and LocalTextScript types do
not implement `IGetScriptData`; a DynamicData request is rejected before native
script execution with the capability response. Native static
assets remain available; metadata bundles do not grant access to business data.
No general lookup, form, Account or Administration prefix is admitted. Translation
editing, password recovery/change, signup and activation are outside this initial
policy, as are all unported business/profile/Todo/mobile/file/export actions.

The request middleware runs after routing/authentication and existing dynamic
session binding, before MVC service filters and `UseDynamicScripts`. An unsupported
authenticated request receives HTTP **503**, JSON `ServiceResponse.Error.Code`
**`CapabilityUnavailable`**, localized English/Vietnamese `Error.Message`,
`Cache-Control: no-store` and `X-MyWHMS-Capability: PostgresFoundation`.
No denied controller or dynamic-script delegate is invoked. Protected anonymous
services retain the session **401 / NotLoggedIn** response, protected anonymous
pages retain the native authentication challenge, and unavailable anonymous
dynamic scripts retain **404** concealment. Account mismatch/inactive-session
responses retain the existing session contract for protected services and for
`PageAuthorize` pages/downloads carrying `whmsAccount`. Before capability rejection,
these account-bound requests return 409 / `AccountChanged`, or 401 with
`X-MyWHMS-Session-Error: AccountInactive` and native JSON code `NotLoggedIn`, or
401 / `NotLoggedIn` for an anonymous identity. A matching active account receives
the capability 503; an ordinary anonymous page without the account marker still
challenges. Unsupported anonymous account
actions receive the capability response; unmatched routes/methods retain native
404/405 behavior. This boundary does not change SQL Server's route policy.

Only `Administration:Security`, `Administration:Translation` and native public/
logged-in markers pass the PostgreSQL single-key permission boundary. Filtering is
in `HasPermissionKey` before the super-admin grant, so expression evaluation also
uses the boundary. `UserData.IsAdmin` is false for PostgreSQL, including admin;
effective supported permissions are enumerated explicitly. The application
authorization helper follows this native `IsAdmin` field instead of assuming a
username. The native permission key lister and navigation filter use the same
policy; bounded session authorization refresh includes unavailable service actions.
SQL Server retains its configured super-admin privileges. These implementation
details describe the implemented foundation policy. Its local and hosted
verification identities and remaining limits are recorded separately in the
[implementation evidence](../acceptance/evidence/WHMS-PG-01-IMPLEMENTATION.md).

### Permission-key mutation compatibility

Native user and role permission repositories identify keys with
`StringComparer.OrdinalIgnoreCase`. When a user's matched permission changes
`Granted`, the update must target the fetched `UserPermissionId` together with
the existing user scope. It preserves the stored key spelling and native
`ExpectedRows.One` validation. Matching by the differently cased incoming text
instead can affect zero rows on PostgreSQL and cause the native update to throw;
this is a failed mutation, not a silent success or an authorization bypass.
Case-only equal-grant requests remain no-ops; removals use the stored key.
Role-permission set comparison and mutation remain unchanged. PG01-07 exercises
the case transitions through real HTTP on PostgreSQL and the current SQL Server
candidate. This rule does not change collation, schema, historical migrations or
catalog-name equality policy.

On PostgreSQL, both full-set Update paths first acquire a transaction-held
`FOR UPDATE` lock on their existing Users or Roles parent, then run GetExisting
as a separate statement. The caller must carry the existing `BusinessUnitOfWork`
adapter's transaction identity, established when its native unit of work is
created. Both permission endpoints inherit `BusinessServiceEndpoint`, which
binds the fresh native owner before invoking the action; non-HTTP callers use
`BusinessUnitOfWork.Begin`. The adapter also records native OnCommit/OnRollback
completion through nonthrowing handlers subscribed before it is exposed. This
completed flag is checked before any provider transaction property: Npgsql can
recycle the same provider transaction object for a later unit of work, so reference
identity alone cannot establish lifetime. The actual captured transaction must remain active,
be the connection's current transaction, and use ReadCommitted. An unbound native
caller or a completed native/bound predecessor rejects before mutation, including
when a successor transaction is active on that same connection. Neither the
historical HasStartedTransaction flag nor a transaction first observed during
permission acquisition establishes ownership.
Unsupported isolation is explicitly rejected, since a waited lock does not
refresh a RepeatableRead snapshot. Empty and case-only no-op replacements acquire
the same lock. Native request commit/rollback and cache invalidation keep their
existing ownership; a missing parent retains native empty/no-op or FK-failure
behavior. SQL Server follows its existing path without this PostgreSQL lock or
isolation guard.

This protocol serializes cooperating user/role permission replacement APIs from
a clean state, preserving first stored spelling and the final replacement's
grant. It does not normalize arbitrary keys, impose casefold uniqueness on
direct SQL, repair preexisting variants or detect stale browser edits. PG01-07
uses independent native connections to observe actual same-parent blocking,
unrelated-owner progress, committed replacement, rollback release and rejected
unsupported/completed units of work. The normal required vector also covers
native and bound committed/disposed predecessors before their first permission
use, empty/replacing requests with an active successor, preserved rows and usable
successors. Native permission-service reads and actual cache generations prove
successor commit invalidation and unchanged rollback caches; the role path must
invalidate both role and user permission generations. Direct execution of the
real endpoint's async filter proves native commit/rollback ownership in addition
to the full fixture's real HTTP mutations. A consumer completion callback starts
a same-connection successor before the native endpoint closes the connection,
then verifies stale-owner rejection and usable successor rollback; marking only
the wrapper's own Commit/Dispose calls cannot satisfy that check. The bounded
current SQL Server fixture separately uses the actual DocumentNumberAllocator
business guard for active and completed/successor lifetimes, with synchronous
and asynchronous commit/disposal. Future alternative writers must join this
protocol before a broader API guarantee is claimed.

## Transaction and business portability

[PG-03A entry](WHMS-PG-03A.md) owns the first provider-specific equivalents for transaction-scoped locks, deterministic lock ordering, first-row contention, savepoints, rollback after statement failure, constraint errors, deadlocks and serialization failures. Map SQL Server `sp_getapplock`, lock hints, `SAVE TRANSACTION` and `XACT_STATE()` to reviewed PostgreSQL behavior; lexical translation cannot establish equivalence. Keep one active Serenity `BusinessUnitOfWork` across scope validation and all command effects. Bound retries and reuse the original operation identity; do not retry only a fragment of an atomic business command.

Preserve database-enforced immutability, frozen facts, source bindings, lifecycle, reservation ownership, posting watermarks and compensation safeguards. Port each historical guard family into forward PostgreSQL migrations when its capability is introduced. Test multirow insert/update/delete behavior and direct-write rejection with independent database oracles, then exercise concurrency, rollback and process-restart replay. The [guard map](WHMS-PG-SOURCE-MAP.md#database-guards-and-owning-qualification) assigns these obligations to PG-02–PG-06. PostgreSQL trigger count need not equal 52; invariant coverage must equal the approved contract.

The first complete business milestone is PG-04 purchasing after PG-02 and PG-03: PO draft/confirm, partial receipt, Q-12 amount allocation, posting, close/cancel, newest-effective-first reversal, exact replay, scope/security and independent quantity/value reconciliation. Preserve all Q-04–Q-10/Q-12 policy decisions; no new rounding, negative-stock or reversal policy is implied by changing providers.

## CI and evidence

At baseline, [foundation smoke](../../.github/workflows/whms-00b-smoke.yml) has Ubuntu and Windows build/runtime jobs; [vendor verification](../../.github/workflows/g-vendor.yml) has Ubuntu and Windows jobs. These are four job instances across two matrices, with no aggregate `validate`. Add `v2` to their push filters while preserving job names, matrices, assertions and Default-profile calls. Add a PostgreSQL workflow with a health-checked real service, exact toolchain, bounded timeouts, locked restore, Default publish and failure-preserving artifact upload. The foundation is not complete merely because its new workflow is green while existing required checks fail or do not run.

The [PG01-01–PG01-12 cases](../acceptance/WHMS-PG-01.md#required-cases) form the required acceptance vector. A machine-readable receipt records individual executed assertions and statuses, expected/actual schema and versions, migration and application subprocess exits, provider/server/driver identities, fixture ownership, cleanup, source SHA, artifact hashes, build profile, logs and CI identity. Missing, duplicate, skipped, cancelled or failed required cases cannot yield an aggregate PASS. A local fixture may leave hosted-CI cases explicitly pending; the composite record closes them only with actual hosted runs.

Keep `IMPLEMENTED_CANDIDATE`, `LOCAL_VERIFIED`, `CI_VERIFIED`, `OWNER_ACCEPTED` and `CLOSED` distinct. If tested source precedes a documentation closeout commit, preserve both SHAs and the complete intervening delta. SQL Server fresh/repeat/upgrade behavior remains an affected regression obligation; business regressions are selected from actual impact, not waived by foundation smoke. PG-06 adds PostgreSQL-to-PostgreSQL upgrade evidence from supported earlier PG increments. SQL Server-to-PostgreSQL data conversion and WHMS-06B production qualification remain outside this workstream.
