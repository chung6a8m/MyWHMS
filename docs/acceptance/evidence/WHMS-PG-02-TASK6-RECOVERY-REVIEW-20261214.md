# Task 6 independent specification and quality review

Date: 2026-12-14. Repository: `/workspace/scratch/792eb3f6bb98/MyWHMS`.

**SpecCompliance: Approved. TaskQuality: Approved.** No Critical or Important findings. One previously disclosed, nonblocking Minor build warning remains below.

This decision covers Task 6 source and its retained focused evidence. It is not Owner acceptance, merge authorization, Full/hosted qualification, or PG-02 closeout. **Task 7 and PG-02 remain incomplete.**

## Fixed review scope

- Base: `a0e10d884a47261790ba295ebe21eca89af402d8`.
- Head: `8fcd43c3427c60cc97890202b2b13645d07292f0`.
- Prepared diff: `.superpowers/sdd/2026-12-13-whms-pg02-catalogs/review-a0e10d8..8fcd43c.diff`, 111,020 bytes / 1,609 lines, spanning the three Task 6 commits.
- Inputs: `task-6-brief.md` and `task-6-report.md` in that directory. The report's evidence claims were compared with the retained files, rather than accepted as the result of this review.
- R8 permits Task 6 before Task 3. R9 authorizes the narrow `FocusedHarnessCases` extraction and a covering Schema run. These are binding scope decisions, not deviations requiring another approval.
- Task 2 was already independently approved and was not re-reviewed. The later documentation-only checkpoint at `34a673c52eabed9e3d8d8b294a101b7ca6731b74` does not change this source range.

## SpecCompliance

| Requirement | Assessment and evidence |
|---|---|
| PostgreSQL read SQL and native scoped reads | Satisfied. `src/MyWHMS.Web/Modules/WarehouseSecurity/Services/WarehouseScope.cs:44` dispatches the readable query by dialect, and `:60` applies the PostgreSQL scope predicate through native criteria. The PostgreSQL branches quote the PascalCase `dbo` identifiers, treat `AllWarehouses` as a boolean and `IsActive` as `1`, and bind the actor ID. SQL interpolation is limited to trusted field metadata. The original SQL Server constant and branches remain present. The native Scope read cases passed. |
| Session readable-query dispatch | Satisfied at the explicitly authorized source/build level. `src/MyWHMS.Web/Modules/Common/Authentication/SessionContext.cs:39` uses the connection dialect and dialect-appropriate ordering while retaining the existing permission and actor binding. **Scope47 does not directly execute this session query.** Real refresh, account binding, cookies, and HTTP admission remain Task 7 obligations. |
| Active owner and actual ReadCommitted | Satisfied. Scope write entries retain `BusinessUnitOfWork.RequireActiveConnection` before authorization work; `WarehouseScope.cs:130` checks both the provider transaction property and server `SHOW transaction_isolation`. The fixture covers default/explicit ReadCommitted and rejects RepeatableRead/Serializable, including server-altered isolation with a cached ReadCommitted property. The unsupported-isolation observations record zero business lock modes, an unchanged warehouse, and a still-usable caller. |
| Deterministic transaction-bound locks | Satisfied. `WarehouseScope.cs:93` retains distinct ascending target IDs and acquires the warehouse lock before the active-user and matching-grant checks. The PostgreSQL branch uses Warehouse SHARE for a reference or UPDATE for a warehouse change, then User SHARE, then a matching Grant SHARE selected by ascending grant ID (`:178`). The unchanged native save/delete handlers pass their caller's UnitOfWork. The fixture proves sorted target acquisition, retention until caller completion, deterministic grant selection, and independent server blocking. |
| No scope bypass or authorization of an absent warehouse | Satisfied. The warehouse existence/locking check precedes the grant decision. An all-warehouse grant cannot authorize an absent warehouse. Admin/ordinary actors without grants remain denied; functional permissions remain independently necessary. There is no new superadmin shortcut or seeded production grant. |
| Existing native handlers, lookup permissions, and grant patch behavior | Satisfied. The fixture constructs native request handlers with the application's `Serenity.Services.DefaultBehaviorProvider`, actual scoped criteria, and explicit service-fixture permissions. Operational lookup selection remains scoped. Administrative scripts use the existing native registration and permission check, including a warmed-cache denial after permission removal. Native grant patches preserve unassigned values and reject invalid partial combinations; the unchanged grant save handler confirms the existing assignment/old-value merge. |
| Closed Scope47 and shared harness | Satisfied. The retained Scope run contains exactly 14 read, 24 write/race, and 9 harness assertions, all unique and passed. `tests/postgres/FocusedHarnessCases.cs:10` admits only Schema170/Scope47; it preserves Schema's baseline checks and clones retained JSON elements. `tests/postgres/Program.cs:209` performs the shared finalization only after the owned cleanup checks, while `:261` dispatches the Scope fixture after the real migration process. The covering Schema run passes exactly 170 unique checks. |
| Protected source and qualification boundaries | Satisfied within this range. Only the two production files, the new Scope fixture, and the three authorized harness/extraction files change. There is no diff to native completion tracking, historical DefaultDB migrations, dependencies or locks, vendor code, capability admissions, or a new lookup endpoint. Both focused receipts retain `qualificationEligible=false` and `compositeQualificationEligible=false`. |

## Strengths

1. **Authorization follows the real transaction lifetime.** The implementation preserves the existing completed-owner marker instead of relying solely on provider transaction identity. The new native completion fixture (`tests/postgres/WarehouseScopeCases.cs:659`) calls the actual endpoint action filter, starts a same-connection successor inside commit/rollback callbacks, rejects the completed wrapper, and proves the successor remains usable. The retained observations show actual provider transaction reuse in both native callback cases.

2. **Concurrency observations establish a server ordering.** `WarehouseScopeCases.cs:726` and `:746` cover grant revocation, account deactivation, and warehouse deletion under writer commit, writer rollback, and revocation-first outcomes. All eight write-first children have an observed `pg_blocking_pids` relation and three distinct observer/holder/waiter backend IDs. Warehouse deletion uses an all grant so a specific-grant foreign key cannot substitute for the intended warehouse lock. The assertions compare pending and durable values and verify later denial.

3. **Denial does not silently complete the caller.** `WarehouseScopeCases.cs:829` proves that mixed-target denial leaves prior native changes pending until the caller rolls back; it then checks the original durable values, released Warehouse/User/Grant locks, and a new usable owner. This is materially stronger than checking an exception type alone.

4. **The evidence distinguishes prerequisite failure from behavioral RED.** The initial fixture compile failure is retained as a failed attempt. The subsequent RED reaches the native Warehouse list query against the unchanged application and fails on the expected unquoted PostgreSQL relation. Neither attempt is counted as business success. The successful run is tied to the new source, assembly, and manifest.

## Findings

### Critical

None found in the fixed Task 6 range.

### Important

None found in the fixed Task 6 range.

### Minor

**M1 — Previously disclosed npm install-script warning remains in the qualified build log.**

- Location: `/workspace/scratch/792eb3f6bb98/runtime/pg02-publications/qa3fcc57881b7/build/build.stdout.log:17` (the warning continues through line 20).
- Observation: npm reports that `esbuild@0.28.2` has a postinstall script not covered by `allowScripts`. The build succeeds; its compiler summary at lines 330–334 reports zero compiler warnings and zero errors. The successful fixture compiles also report zero warnings/errors, and build/fixture compiler stderr files are empty.
- Classification: existing, checkpoint-disclosed, nonblocking Minor; not a new Task 6 source defect. Keep it disclosed and avoid calling the entire build warning-free. This review does not request package, lock, or script-approval changes.

No additional source-quality finding requires a fix before the Task 6 handoff.

## Retained evidence independently checked

All paths in this section are under `/workspace/scratch/792eb3f6bb98/runtime`.

| Evidence | Observed result |
|---|---|
| `pg02-focused/task6-scope-red1` | Application `7ea73dd2405c45b43afd5ab1bcbbd647d99b1f19`, fixture `386dc580fc20b8cb110b3a07dc09d5c011a2ed1f`. Compile exit 1, CS0136 local-name conflict and CS8602 nullable warning. No fixture receipt/execution or database creation. Scratch removed. This is a compile prerequisite failure. |
| `pg02-focused/task6-scope-red2` | Same unchanged application; fixture `c4c866fcd5869e875456fd0a8c46f76031755f0e`. Compile exit 0 with zero warnings/errors; real `migrate-scope` exit 0. Fixture exit 1 with PostgreSQL 42P01, relation `dbo.userwarehousegrant` absent, through native Serenity ListRequestHandlerAsync. Only the two cleanup rows are checked; 45/47 rows are missing. Database removed, process streams drained, scratch removed, no cleanup failure. |
| `pg02-task6-build1-result.json` and publication `pg02-publications/qa3fcc57881b7/build` | PASS for source `8fcd43c3427c60cc97890202b2b13645d07292f0`; retained Default/Release publication. Independently hashed the actual DLL and provenance file, matching the report and both green receipts. Build succeeded in 25.27 seconds with zero compiler warnings/errors, subject to M1. |
| `pg02-focused/task6-scope-green1` | Raw and adapter `FOCUSED_PASS`, application and fixture both at the reviewed head. Compile/fixture exit 0; exactly 47 unique required and checked IDs, exactly 47 passed assertions; no primary, completeness, cleanup, adapter, or undrained-log error. One fresh database created/removed, one `migrate-scope` process exited 0 and drained, scratch removed. Outstanding Full: 540. |
| `pg02-focused/task6-schema-green1` | Raw and adapter `FOCUSED_PASS`, candidate application/fixture at the reviewed head and genuine baseline `65cc659bf12c3a7572edf8b119c77ca340890e1e`. Compile/fixture exit 0; exactly 170 unique required/checked IDs, all assertions passed; no primary, completeness, cleanup, adapter, or undrained-log error. Fresh and upgrade databases removed. Seven processes drained; the preflight rejection exits 1 as expected, and startup/restart exit 137 after fixture stop. Scratch removed. Outstanding Full: 417. |

The raw/adapter numeric values were compared using exact decimal parsing, with no numerical tolerance: RED2 has **28/28** numeric leaves equal, Scope has **220/220**, and Schema has **1,417/1,417**. Both successful receipts retain all four raw/adapter qualification flags as false. Their outstanding counts are the recorded counts against the current Full587 declaration; they have not been relabeled as a future Full591 run.

### Hash reconciliation

| File | Independently observed SHA-256 |
|---|---|
| Current publication `published/MyWHMS.Web.dll` | `f0b3d75cc298c72d3af80a9d224b52f8d416fb52b566c50b938503797db8c776` |
| Current `publish-provenance.json` | `9ea25b8fa16d59a9a577bcfc16fcaff0bb9a37156150f686506b0d0eb32c71bd` |
| Genuine baseline `q049105fd77c7/build/published/MyWHMS.Web.dll` | `a32b9d931f0a3b7e298e315a8991b9cd7bf488da29f731249f4864c499b11e0d` |
| Genuine baseline `publish-provenance.json` | `80b0d8e413e82fe9835bc47e083b7c530e2e8b701df6265a727d93e6d33b2ec1` |
| RED1 adapter `postgres-smoke.json` | `a30908b6dffa2e6724adb5bc21dbe7601152bde041850a33ca6516ab3cbf710d` |
| RED2 raw `fixture.json` | `94d158ab23cb9e5a38a98861a07627f00dcc1a50c8bf357eae19539c7f1a5817` |
| RED2 adapter `postgres-smoke.json` | `86ddae6dc14251b9c7c9bf1dbb01f12cac988ecdff838495f0211f1c900e09e2` |
| Scope raw `fixture.json` | `d868b25510463adfba1f79d363c12cc249f596a6e408ae9d25b85e8ea6d3b8e2` |
| Scope adapter `postgres-smoke.json` | `9a5b1c49b66ece965e804dc2ff317fc30c80d12cf181dfdf6524cc4b6b9a97dd` |
| Schema raw `fixture.json` | `c8427b15782b31046eb888b4684ffd40d99a7f727294269c511c018564d2b3ca` |
| Schema adapter `postgres-smoke.json` | `fdbc3a1d7f0ce6df65b1eda09d84ffb0284857fa75e7b914cf695200df5567cc` |

The provenance files' source heads match the candidate and genuine baseline heads above. The current and baseline assembly/manifest values also match the corresponding receipt artifact identities.

## Review method and bounded cross-cutting checks

The prepared full diff was read once in sequential sections. One unavailable/truncated final section was retrieved in smaller parts; no complete changed source file was separately reread. A mechanical diff-to-new-line index was used for citations. Evidence inspection only parsed/hashes retained files; it did not run a build, fixture, suite, database operation, application, or browser. No source, index, or HEAD mutation was performed; this review file is the only deliverable written.

Outside the diff, source reads were limited to these named risks:

1. **Native handler ownership or validation could bypass the changed scope code.** One focused read of `WarehouseSaveHandler.cs`, `WarehouseDeleteHandler.cs`, `WarehouseEndpoint.cs`, and `UserWarehouseGrantSaveHandler.cs` confirmed native permission attributes, pass-through caller UnitOfWork, scope checks before save/delete, and unchanged assignment/old-value merging. Relevant locations: `src/MyWHMS.Web/Modules/MasterData/Warehouse/RequestHandlers/WarehouseSaveHandler.cs:18`, sibling `WarehouseDeleteHandler.cs:18`, `src/MyWHMS.Web/Modules/MasterData/Warehouse/WarehouseEndpoint.cs:21`, and `src/MyWHMS.Web/Modules/WarehouseSecurity/UserWarehouseGrant/RequestHandlers/UserWarehouseGrantSaveHandler.cs:11`.

2. **Native completion callbacks could reuse an Npgsql transaction and revive a stale owner.** One focused read of `src/MyWHMS.Web/Modules/Common/BusinessUnitOfWork.cs:14` and `BusinessServiceEndpoint.cs:12` confirmed that the native owner is wrapped before handlers receive it, completion is recorded before consumer callbacks, and the active-owner check requires the unfinished bound owner. The new fixture calls that actual native completion path.

3. **The extraction could weaken the closed Scope ledger or admit HTTP claims.** Focused inspection of `tests/postgres/CatalogContract.cs:187`, `:190`, `:249`, and `:334` confirmed the separate persistence/HTTP lists, the fixed write/race parents, nine shared focused harness rows, and Scope-only selection. These definitions are unchanged in the reviewed diff.

## Remaining boundaries

This is sufficient for **Task 6 specification and source-quality approval**. Native HTTP capability admission, real session refresh and same-cookie changes, exports, browser behavior, the remaining task implementations, the selected SQL Server runtime gate, Full/hosted/composite qualification, Owner acceptance, merge, and production status remain separate obligations. This review neither fills those evidence gaps nor marks Task 7 or PG-02 complete.
