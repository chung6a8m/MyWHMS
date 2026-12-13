# WHMS-PG-01 — PostgreSQL foundation acceptance

**Authority:** [OWN-WHMS-PG-01](../decisions/PG-01-POSTGRESQL-CI-FIRST.md), 2026-12-13 (UTC+07).

**Implementation:** IMPLEMENTED_CANDIDATE / LOCAL_VERIFIED / CI_VERIFIED on `v2`; Task 1–3 independent reviews Approved after fixes.

**Runtime/CI:** **LOCAL_VERIFIED / CI_VERIFIED**. Final local application/fixture `d66789deb81e1d671e3b895647534d3ed2bb09b4` and actual hosted source `65cc659bf12c3a7572edf8b119c77ca340890e1e` each pass **140/140** required assertions; both hosted SQL Server runtimes pass **84/84** and all **five** required jobs succeed. PG01-01–PG01-12 current technical evidence is PASS with independent **89/89** hosted reconciliation. The integrated review's FR-I1 is ADDRESSED by the Approved scoped fix at `befccda`; Task 1–4 approvals remain retained. [Implementation evidence](evidence/WHMS-PG-01-IMPLEMENTATION.md) · [Composite receipt](evidence/WHMS-PG-01-COMPOSITE.json).

**Owner implementation acceptance:** NOT_RECORDED. These execution/review results do not mark PG-01 OWNER_ACCEPTED or CLOSED.

**Scope:** real PostgreSQL foundation capability, separate from business parity, PostgreSQL upgrades, production qualification, merge authorization and Owner implementation acceptance.

**FR-I1 correction:** original 96/96 local and hosted executions remain historical at their original sources. Actual RED and provider-object reuse showed the need for creation-bound ownership plus permanent native completion. Current local and hosted vectors pass **140/140**, including **71/71 PG01-07**; both SQL Server jobs add four real business-UOW outcomes plus completeness to their retained 79 assertions. The scoped review and fixed-source hosted/composite gates are complete in the [final-fix evidence](evidence/WHMS-PG-01-FINAL-FIX.md). Local 21/21 provider-only checks remain separate and do not claim local SQL Server execution.

## Inputs and execution

Use the [engineering contract](../engineering/WHMS-PG.md), [source map](../engineering/WHMS-PG-SOURCE-MAP.md) and a reviewed [impact plan](../engineering/INCREMENTAL_REQUALIFICATION.md). The candidate uses the approved exact toolchain, Npgsql 10.0.3, PostgreSQL 18.7 and a Default-profile publication in CI. Regenerate and verify both application lockfiles; optional LaptopWinX64 publication is not a required PostgreSQL CI path.

The fixture creates uniquely named databases on an explicitly disposable server, owns all probe objects/data and rejects non-fixture targets before destructive operations. It invokes the real published application's `migrate` command and starts that publication for HTTP checks. An in-process registration probe or a standalone database client cannot substitute for those process executions. The expected case/version/schema vectors are committed independently from observed results.

## Required cases

| Case | Required assertions and observations | Current fixed-source evidence status |
|---|---|---|
| **PG01-01 — Provider registration and rejection** | Registered Npgsql 10.0.3 opens a real PostgreSQL connection with Postgres dialect. Retained SQL Server registration remains valid. Unknown, retired and mismatched provider/dialect pairs fail before database creation/factory access; include Npgsql with SQL Server dialect and SQL Server provider with Postgres dialect. Record expected exception/error and prove forbidden database work did not occur. | PASS — 5/5 local and hosted assertions |
| **PG01-02 — Exact migration selection** | Observe the selected types/ordered IDs before execution; they equal the independent five-ID foundation vector below. No historical `20261207_*` business migration is selected. SQL Server still selects its original 28 IDs. A mismatched selection/provider fails before execution. | PASS — 3/3 local and hosted assertions |
| **PG01-03 — Schema and metadata resolution** | `dbo` exists before version-table use. Observe `dbo."VersionInfo"` and all eight foundation tables with quoted PascalCase names; migrations, connection search path/schema resolution, user metadata and runtime refer to those same objects. No foundation table is created in `public`. | PASS — 3/3 local and hosted assertions |
| **PG01-04 — Fresh migration, constraints, seed and identity** | Real application `migrate` exits successfully on a fresh fixture. Exact applied versions/count, reviewed columns/types/nullability, primary/foreign/unique keys and named indexes match the schema contract. Admin seed and language seed exist; normalized username/email lookup agrees with expected values; an additional synthetic identity insert allocates a distinct valid ID. Exercise representative unique/FK failures without losing the original database error. | PASS — 26/26 local and hosted assertions |
| **PG01-05 — Repeat initialization** | Repeat the real `migrate` command and application startup. Exact version IDs, descriptions/applied timestamps, seed identities and fixture sentinel data remain unchanged; no duplicate seed, extra version or destructive reinitialization. | PASS — 5/5 local and hosted assertions |
| **PG01-06 — Real authentication and foundation read** | Login page/dependencies load; actual credential login handles antiforgery and session cookies. A protected identity read succeeds and returns expected data for the signed-in fixture account; unauthenticated/invalid credentials do not grant access. Signout removes authenticated access and bounded session status reports the expected account state. | PASS — 12/12 local and hosted assertions |
| **PG01-07 — Capability boundary and shared route regression** | Record exact allowed methods/routes/parameters. Authenticated requests to unported business/page/service/dynamic-data surfaces receive an explicit unsupported-capability result before the denied feature accesses its database. Include warehouse-refresh session parameters and direct requests bypassing navigation. Allowed foundation routes remain usable, and SQL Server's existing capability/authorization paths are preserved. | PASS — 71/71 local and hosted assertions, including all 44 lifecycle additions |
| **PG01-08 — Typed scalar and date round-trips** | Round-trip exact `numeric(19,6)`, `numeric(19,9)` and `numeric(28,6)` representative values, a business `date`, a UTC instant and a `bigint` greater than JavaScript's safe integer limit. Assert exact values, relevant database type/precision and CLR representations, including UTC kind/offset versus date-only semantics. Use typed reads rather than unchecked dynamic casts. Fixture-owned probe tables do not imply business schema support. | PASS — 7/7 local and hosted assertions |
| **PG01-09 — Failures, fixture ownership and cleanup** | Migration/application/case failures yield a nonzero result; failed and incomplete required cases cannot pass. Reject a non-fixture cleanup target before mutation. Preserve stdout/stderr and original error details, stop fixture processes and attempt scoped cleanup on both success and failure; record cleanup failures separately without replacing the original failure. | PASS — 8/8 local and hosted assertions |
| **PG01-10 — PostgreSQL CI execution** | Actual Ubuntu CI uses a healthy pinned PostgreSQL 18.7 service, exact toolchain, locked restore and Default publish, runs the required local foundation cases and uploads receipts/logs even after failure. Record workflow/job/run URL, SHA, image identity, observed server version and actual result; no silent required-case skip. | PASS — actual PostgreSQL CI |
| **PG01-11 — Existing CI and SQL Server regression** | Both existing workflow matrices run on `v2` and retain their job names, two OS entries, assertions and Default-profile calls. At the candidate, observe all four existing job outcomes and SQL Server fresh/repeat/upgrade smoke, provider rejection and relevant authentication/route behavior. Add affected business coverage where the shared delta requires it; foundation smoke alone does not requalify the business suite. | PASS — all four retained jobs; both SQL Server 84/84 runtime paths |
| **PG01-12 — Evidence provenance and completeness** | Receipts tie source/candidate SHA, actual assembly/manifest hashes and profile to provider/server/driver versions, exact expected/actual schema and migration facts, individual required case IDs/assertions, process exits, logs and cleanup. Composite coverage rejects missing/duplicate/unexpected required cases and records tested/final/hosted SHAs separately. | PASS — current evidence and 89-check hosted reconciliation; integrated FR-I1 resolved by Approved scoped fix |

Every required case needs its stated subassertions; the presence of its ID alone is insufficient. A local runtime receipt records PG01-01–PG01-09 and its provenance assertions. PG01-10/PG01-11 require actual hosted evidence; the composite record keeps them pending until those runs exist. PG01-12 reconciles local and hosted artifacts. A green workflow or runner-registration check cannot substitute for the full vector.

PG01-07 also qualifies the existing native case-insensitive permission-key
identity. Through real HTTP, update a stored user grant true-to-false and
false-to-true with changed request casing, keeping its original row ID and stored
key spelling with one row. Cover a case-only equal-grant no-op, removal, retained
unrelated grants and another user's scope. Verify the unchanged role-permission
case-insensitive set behavior for a case-only no-op and a retained key alongside
add/removal. The current-only SQL Server fixture executes the bounded equivalent
while historical fixtures retain their original expectations. Keep native
affected-row validation; no collation or catalog-name equivalence change is part
of this correction. [Functional compatibility rule](../engineering/WHMS-PG.md#permission-key-mutation-compatibility).

The PostgreSQL portion also uses two real native-unit-of-work connections for
each user/role replacement path. Observe the second request blocked by the
parent lock, then prove a single case-insensitive API entry after commit or
rollback release, full-set replacement, empty and case-only no-op serialization,
and independent progress for another owner. Record actual ReadCommitted
isolation. RepeatableRead/Serializable and transactionless/completed units of
work must fail before mutation, including empty requests. Keep the inherited
missing-parent empty response and SQL Server path. These cases establish the
bounded API protocol, not direct-SQL casefold uniqueness or generalized SQL
Server concurrency qualification.

FR-I1 additionally requires creation-bound ownership established before repository
use. For both user and role, test native and bound predecessors completed by commit
or disposal before their first permission update, with a valid successor on the
same wrapped connection. Empty and replacing requests must reject without row
changes, and each successor must remain usable. Native permission-service reads
and the real cache generation keys must show no precommit invalidation, correct
successor commit invalidation, and unchanged rollback caches. Role updates expire
both RolePermissions and UserPermissions generations. Cover fresh-unbound caller
rejection plus both real endpoint async filters' native commit and rollback. Their
consumer completion callbacks must reject the completed adapter while a new
same-connection successor is active and remains usable. These
44 new checks are required in every full normal run; no optional selector can
omit them from a foundation PASS. The existing 96 checks remain required.

The shared completion flag also requires a bounded current-only SQL Server
business-guard matrix in the existing runtime fixture: actual DocumentNumberAllocator
allocates once for an active successor, rejects its committed/disposed predecessor,
and preserves exact sequence values and native callback ownership for synchronous
and asynchronous commit/rollback. That matrix uses the fixture-owned fresh database;
public application APIs are resolved only in current mode, preserving historical
compilation and execution without expanding the runner's references or target guards.

## Expected foundation schema

The initial ordered applied migration vector is exactly:

```text
20141103140000
20141111113000
20160515072600
20161029130000
20261105120000
```

The candidate reuses these historical identity sources only after the PostgreSQL executions above prove compatibility. Any necessary additional PostgreSQL foundation migration requires a reviewed amendment here and in the independent fixture oracle before execution. SQL Server's source files/IDs and its 28-version vector remain unchanged.

| Object in `dbo` | Foundation schema facts to assert |
|---|---|
| `VersionInfo` | Exactly the five ordered IDs; migration metadata preserved after repeat; no business versions |
| `Users` | Integer identity `UserId`; original seed; `NormalizedUsername` length 100 and NOT NULL; `NormalizedEmail` length 100 and nullable; unique username and normalized username; nonunique normalized-email index |
| `Languages` | Integer identity `Id`; unique `LanguageId`; seeded languages including `vi-VN` |
| `Roles` | Integer identity `RoleId`; required role name |
| `UserPermissions` | Bigint identity; FK to Users; required permission key; boolean Granted default; unique user/key pair |
| `RolePermissions` | Bigint identity; FK to Roles; unique role/key pair |
| `UserRoles` | Bigint identity; FKs to Users/Roles; unique user/role pair and role/user lookup index |
| `UserPreferences` | Integer identity; preference type/name/value; unique user/type/name pair |
| `Exceptions` | Bigint identity, UUID, booleans, timestamp/text/nullability and three declared lookup indexes |

The fixture's explicit schema oracle must expand these source-reviewed facts into concrete expected column/type/key/index assertions. Named indexes include `IX_Users_Username`, `IX_Users_NormalizedUsername`, `IX_Users_NormalizedEmail`, `IX_Languages_LanguageId`, `UQ_UserPerm_UserId_PermKey`, `UQ_RolePerm_RoleId_PermKey`, `UQ_UserRoles_UserId_RoleId`, `IX_UserRoles_RoleId_UserId`, `IX_UserPref_UID_PrefType_Name` and the three indexes declared in the [ExceptionLog migration](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20161029_1300_ExceptionLog.cs). PostgreSQL may realize a unique declaration as its backing index/constraint; verify uniqueness, columns and references rather than assuming SQL Server catalog representation.

Synthetic user/preferences/role data is deterministic. The historical admin email seed contains a generated component: capture its actual value, independently calculate the expected normalized value and prove repeat preservation rather than asserting a fabricated constant or modifying the historical migration.

## Regressions and acceptance limits

The [baseline RuntimeFixture](../../scripts/build/runtime/RuntimeFixture.cs) owns SQL Server's fresh/repeat/upgrade and migration-provider expectations. Preserve its four-version upgrade baseline, full 28-version expectation, timestamp/description checks and legacy-user normalization assertions. [CurrentBusinessContract](../../scripts/build/CurrentBusinessContract.ps1) remains the independent current SQL Server business contract. PostgreSQL support does not change earlier evidence identities or turn current-only execution into historical replay.

Shared provider and startup changes require real candidate SQL Server smoke plus relevant capability/HTTP checks. Shared dependency changes require both profile lock consistency and existing build jobs. Extend regression selection where the complete delta affects business/security/generated code; record omissions and original reused SHAs. No automatic full-suite claim follows from foundation CI.

At the original decision/contract entry, no PostgreSQL runtime/CI case had executed. The [current implementation receipt](evidence/WHMS-PG-01-IMPLEMENTATION.md) now records actual local and hosted results, original failures, reviewed source identities and terminal composite reconciliation. Independent Task 4 documentation review is Approved; integrated FR-I1 review is resolved by the Approved scoped fix, with actual fixed-source hosted evidence complete. PG-02–PG-06 stay PLANNED. Full business workflows, all session recovery behavior, ancillary modules and PostgreSQL upgrade replay are later obligations; cross-provider data conversion, production and Owner implementation acceptance remain outside this foundation result.
