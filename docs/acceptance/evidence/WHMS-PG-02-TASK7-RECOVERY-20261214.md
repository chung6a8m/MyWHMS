# WHMS-PG-02 Task7 recovery work — 2026-12-14

## Entry and explicit status

**IMPLEMENTATION_IN_PROGRESS / NOT_VERIFIED / TASK7_NOT_COMPLETE. PG02_NOT_COMPLETE.** The Owner explicitly required new implementation and affected evidence after the original checkout/bundle could not be recovered, and prohibited marking Task7 or PG02 complete. This record preserves that boundary throughout the work.

The fixed Task7 BASE is `66c2a96377ac9893a6124f8f19e7eb83986713c9`, tree `84850ddef802bf78f822ae820b4a453922133a40`. Tasks2/6/3/5/4 have independent approval in the [reimplementation record](WHMS-PG-02-REIMPLEMENTATION-20261214.md). The original `1dcff9f` source and `d6a5090` publication remain unrecovered; historical HTTP128/345 totals cannot qualify this source.

Task4's original tested application/fixture is `a12ef49ea401abf01e59094a66262899202c2307`. Its later one-line concurrency-description correction at `a0750d2` has an explicit reviewed reuse disposition; no execution is relabeled. The [Task4 record](WHMS-PG-02-TASK4-RECOVERY-20261214.md) preserves both results and the exact review/retirement chain.

## Preceding application and first behavioral RED

| Input | Exact identity |
|---|---|
| Application source | `a12ef49ea401abf01e59094a66262899202c2307` |
| Qualified publication | Task4 build1, Default/Release, original slot `q77313db90739` |
| Application DLL SHA-256 | `53f41da66df83085cc1e9efa6b3344cdb5330d9b8e29813463d526f93ee17a12` |
| Provenance manifest SHA-256 | `4a2c47e16f4ea87b9f93a225763b1ef1e8a334d2e376be2e557bf72eecd044ec` |

The Task7 fixture must compile against this actual preceding publication. Its assertion-free PG02 authentication setup precedes a valid authenticated native `POST Services/MasterData/UnitMeasure/List`. The current capability boundary should reject the request; the exact actual status/body/header and unchanged persistence must be recorded. A compilation, setup or selector error is a prerequisite failure, not the intended behavioral RED.

The first fixture-only source is published at `f877499d23ebe639ab1a9ca47c2300026b297f19`, tree `c63e0220d7d510b8ddcd71bce62db06df0ff13ff`; local authored commit `9c7cb3867d0364f29a94ee5551b42ae115ba2b05` has exactly the same tree. All 21 changed files are under `tests/postgres`; no production capability or role-cache change is included.

### Original attempt 1: compilation prerequisite failure

`task7-http-capability-red1` used that exact fixture and the unchanged qualified Task4 publication. Compilation failed with CS4007 at `CatalogHttpStageCases.cs(91,67)`: a `ReadOnlySpan<string>` selected by `SequenceEqual` could not cross an awaited argument. Compilation took 6.36s, with 0 warnings and 1 error. The adapter recorded phase `fixture compilation`, compileExit 1, no fixture exit, an empty created-database vector and scratch cleanup `REMOVED`. No migration, application process, HTTP request, child ledger or business observation executed. **This is not capability RED.**

| Retained original | SHA-256 |
|---|---|
| Adapter `postgres-smoke.json` | `89aa17c00a141c67f2b48059b490725564f1146d5006234d6f6b00afd4ae1eb7` |
| Compiler stdout | `db5561e01e456ec04df49577fde13274c2f34e280513693b10b8786e89d043f2` |
| Coordinator result | `3beec8eb12c8e8987e609e54cb7913649c621be72102c12e0fe10f8dd8eae913` |

The adapter retained all 34 committed/copied fixture input hashes. No original `fixture.json` exists for this attempt, so no raw/adapter reconciliation or substitute receipt is claimed. Both eligibility flags remain false. The minimal source correction must be committed and separately identified before another attempt; this result remains unchanged.

The correction is published at `b35a407bf2f1db0574488e3adc6d1fdfe4f6a840`, tree `d437f5e894450e56f5a30fa102b90651292173da`, matching local `ee43960e2259655d4473f358f88a7089b3aef2cb`. It awaits the relation inventory before the unchanged `SequenceEqual` predicate. A separate independent source audit finding `F7-PRE-01` established that the new optional-safe-auth session default had dropped PG01's existing `Accept-Language: en-US` header. The one-line preservation correction is published at `11325bb7ebc4e32f615a6540affaad129d48cfff`, tree `fdfafebbcc0803011327254f3c9355293aa63414`, matching local `50c1e869644e4069d2bfd3d4bb60696a5a6dfed0`. Explicit culture overrides and clone behavior are unchanged. This was a source-proven compatibility drift, not an observed PG01 runtime failure. No child or predicate changed in either correction.

### Original attempt 2: actual capability RED

`task7-http-capability-red2` used fixture `11325bb7` and the unchanged Task4 application. It compiled in 7.25s with 0 warnings/errors, migrated the real disposable database and reached the first authenticated business request. `POST /Services/MasterData/UnitMeasure/List` returned HTTP 503, native `CapabilityUnavailable`, capability header `PostgresFoundation`, JSON content type and `Cache-Control: no-store`. The request used the original authenticated cookie; that cookie remained unchanged. The 118-byte original body contains the foundation-stage unavailability message and is retained at `http-business/000001.json`.

The fixture failed exactly `PG02-03/http-native-crud`, child `C/crud/UnitMeasure::admission`, before any later business child. Three of 128 parents were recorded: this failed parent plus the two successful owned-database/process cleanup parents. The ledger declares 301 children / 1,546 observations, with exactly 1 actual observation. The initial read admission response is the demonstrated boundary; later CRUD/nonmutation observations were not executed and are not inferred from this failure.

| Retained original or audit | SHA-256 |
|---|---|
| Original `fixture.json` | `ba2d84d5b7ed31403310f1c80766aa799ea866fc12eb806cababf165a6566977` |
| Adapter `postgres-smoke.json` | `e5881dc708a72d33b04c973b282aa0500d85a6c53d88f98726eb84eeb07ca98f` |
| Original 118-byte response | `51ba75dfcc6939601172a8122b244ee3dcd80febcc8362db3210783413c1ef55` |
| Compiled fixture | `4faa254da27b58f7671921408959bfb02cb9072201623127020c5fcc424d0b1b` |
| Frozen child ledger | `6b1baeb0956369fc3d7cfc961508129adc28632885d544aa2dea5b4c6b1c7c60` |
| Original observation JSONL | `1508c531e4f38f00612f2a74ec4baf808b508bb6bd48224731675e8af49be8db` |
| Exact raw/adapter reconciliation | `0f3f935205384c58eb584c5e90e0df0e2e37e5100a208a7483ad75fba6452b80` |
| Independent source/ledger/body audit | `ad9de1c922daa8bcdde9452b892cd5e059c0807a36a811a048c1794609f6127d` |

The root independently matched all 34 committed fixture-input hashes. The main reconciliation compared 60 numeric leaves exactly, found 0 numeric mismatches and reconciled 2 timestamp projections to the same precise instants. The separate HTTP audit compared the ledger to immutable committed literals, validated JSONL membership/prefix references and the original response index/hash/byte count, with 0 integrity errors. It correctly reports incomplete and failing business coverage; neither audit grants qualification.

The owned database was removed. Migration PID 14577 exited 0; server PID 14608 was intentionally stopped during fixture disposal and exited 137. Both output streams were drained; there were no cleanup failures or undrained logs. Scratch cleanup was `REMOVED`. The adapter completed at 2026-12-14T10:12:53.2208928Z. Both eligibility flags remain false.

The [immutable capability-RED archive](raw/WHMS-PG-02-TASK7-RECOVERY-CAPABILITY-RED-20261214.zip) retains both attempts, the actual Task4 build documents and the original audit files. It contains 42 entries (41 payloads plus the per-entry index), 222,615 archive bytes and 2,311,356 uncompressed bytes; archive SHA-256 is `0734342684a9ce0fbe473cf706f2f8d3c0075712c68ef8bf1a2e53f0029b2cb9`. Root independently verified exact archive membership, all payload byte counts/hashes and absence of authentication HTML. This archive is a failed-attempt checkpoint, not Task7 completion.

The actual capability RED releases only the approved capability, restricted-admin envelope and bounded landing changes. The missing RoleSaveHandler UserRoleRow cache invalidation remains held until a separate fresh native warmed-role rename RED after capability admission. Preserve every failed attempt and its actual input source/publication; do not rewrite earlier outputs after fixing source.

### Capability source candidate

The seven-file application/resource change is published at `844a19dbb6aa6a02a544bb45190eaa31afea9f4d`, tree `64164a349e9a6dee1975816e914149bfd354a4db`, matching local authored commit `0cf2d211bb7fa0e6db0c58f20337782f87b7a2a8`. It adds exactly ten permission keys beyond the two foundation administration keys, 17 native pages, 97 POST service actions, 34 explicit Form/Columns names and 13 lookup names. The provider flag is now `IsRestrictedPostgres`; the capability header is `PostgresCatalogs`. The query gate permits absent scope refresh or exactly one true/false value and retains rejection of empty, malformed and duplicate values. UserData remains restricted with `IsAdmin=false` and capability-filtered authorized permissions; C#/Razor/Vietnamese/generated TypeScript share the `Site.DatabaseCapability.Catalogs` identity.

Root inspected the complete seven-file delta. SQL Server's permissive provider branches are preserved. The closed fixture vector is unchanged; RoleSaveHandler and its SQL companion are unchanged. Compilation, generator parity and actual behavior of this source are **NOT_VERIFIED at this checkpoint**. The next authorized heavy operation is a distinct qualified Default publication, followed by the unchanged complete Http fixture. The separate warmed-role failure must be observed before releasing its production fix.

## Required ledger and native contracts

The [preserved HTTP ledger proposal](../../superpowers/plans/2026-12-14-whms-pg02-http-recovery-ledger-draft.md) and [source-binding addendum](../../superpowers/plans/2026-12-14-whms-pg02-http-native-binding-addendum.md) remain source preparation. The actual `CatalogHttpContract.cs` literals were frozen at `f877499d` before the first attempt: C96/597 observations, L11/33, S50/201 and N144/715, totaling 301 scenarios and 1,546 mandatory subobservations. The root independently counted the complete literal vector and distinct child identities. Four additional observations cover missing Product/conversion Updates and each immutable conversion-pair field without adding scenarios. No count is padded or reduced to reproduce the unavailable historical 345; source inventory is not executed business evidence.

Add only these four exact top-level parents, selected by Http/Full: PG02-03/http-native-crud, PG02-06/http-running-process-new-stage, PG02-08/http-native-scope-writes and PG02-09/http-exact-name. Their additions produce Http128/Full591. Child scenarios do not add parent rows. Missing, duplicate, unexpected, failed or skipped required observations cannot pass.

Preserve native partial-patch semantics, explicit null assignment, readonly business Number, required vs positive-invalid foreign keys, immutable conversion identity, Production exception conversion and exact dynamic transport outcomes. Independently read stored rows/counters rather than using returned API values as the sole expected result. HTTP admission is limited to the approved catalog/settings/grant actions, permissions, script names and refresh parameters; future feature capabilities stay closed.

The live-stage fixture marker `20261213030000` represents one later VersionInfo row, not a real migration or implemented later schema. Require the exact seven-version stage before addition, the exact additional committed row, the same running process/artifact/client for all four meaning-changing request rejections, unchanged persistence and exact restoration afterward. Startup failure, a new login/process or a capability rejection cannot replace the active-stage guard observation.

Role rename must preserve independently queried exact UserRoles(UserRoleId,UserId,RoleId) and RolePermissions(RolePermissionId,RoleId,PermissionKey) tuples. Warm same-cookie scoped List and a committed Update, perform native rename/Retrieve, then check immediate same-cookie operations and separate refresh. Direct permission changes or a cache reset cannot substitute for the missing invalidation. UserData exposes permissions rather than an invented Roles array. Native dependency-present deletion errors and dependency-cleared cleanup remain distinct; reactivation does not restore a signed-out cookie. The existing SQL WarehouseSecurityMatrix companion source accompanies the shared fix; its actual SQL execution remains Task9 work.

## Original HTTP bytes and resource ownership

Preserve exact secret-free business JSON/XLSX response entity bytes, byte counts, hashes and safe request/response identity before decoding. Parsed projections reference those original files. Never persist password, cookie, authorization, antiforgery or token values, their hashes, or token-bearing authentication/bootstrap HTML. PG02 must explicitly suppress the legacy login.html write; PG01 behavior remains unchanged. Safe auth/session projections are labeled as projections, not original bodies.

Use one shared independent CatalogWorkbookOracle reader for actual Task7 HTTP export bytes and later Task8 browser downloads. Expected values, captions, cell types, precision, row IDs and scope come from fixed expectations plus independent database reads. Download success alone is insufficient. No browser execution or second workbook parser is introduced here.

The coordinator owns publication identity, the one heavy slot and the disposable PostgreSQL target. Retain the exact65 baseline and selected Task4/current application publications only for real consumers; preserve reports/hashes before retiring an original owned slot. Process exit, stream drainage, database removal and scratch retirement must be observed on every outcome. Task7 fixture/source work does not authorize simultaneous builds or test runs.

## Impact and remaining gates

Task7 changes authenticated capability admission, the restricted admin envelope, native HTTP expectations and the shared RoleSave cache generation dependency. Complete Http128 with the frozen mandatory children is required against the qualified changed application. A separate fresh role-cache RED is required before its common production fix. Review the complete actual source delta and shared fixture effects before deciding whether earlier focused results remain reusable; keep original tested SHAs and their numerical/coverage limitations. No earlier result is automatically relabeled or discarded, and no sum of focused results constitutes Full.

Local Browser/Full remain NOT_EXECUTED/NOT_VERIFIED under the accepted CI-first route. Actual hosted Full591/browser, affected selected SQL Server current suites, both existing SQL runtime OS gates, vendor jobs, source/byte/log reconciliation and whole-branch review remain required. Owner result acceptance, main merge and production activation are separate and are not performed. This entry records preparation and implementation release only; Task7 and PG02 remain incomplete.

## Bounded fixture preflight

A read-only independent preflight inspected immutable `66c2a963..f877499d`, including the closed ledger, raw-business retention/authentication exclusions, first-admission order, shared workbook reader and native role causal/cleanup paths. Its one source finding, `F7-PRE-01`, was resolved by independent readback of `11325bb7`. It found no other high-impact defect within that bounded scope and independently counted all 301/1,546 declarations without duplicate child/step identities. This is source preflight only: it did not execute the fixture or approve Task7, and it does not replace the fresh complete-source/evidence review required after the production stages.
