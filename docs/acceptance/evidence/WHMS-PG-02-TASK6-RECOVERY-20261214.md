# WHMS-PG-02 Task 6 — recreated warehouse scope evidence, 2026-12-14

## Result and boundary

**Scope: FOCUSED_PASS 47/47. Covering Schema: FOCUSED_PASS 170/170. Both executions use application and fixture source `8fcd43c3427c60cc97890202b2b13645d07292f0`. Independent Task 6 source review is APPROVED, with no Critical or Important findings. Task 7 and PG-02 remain incomplete.**

This is new implementation and execution after the unsuccessful [original-source recovery](WHMS-PG-02-REIMPLEMENTATION-20261214.md). The historical Scope result and unavailable `1dcff9f` source do not qualify this code. The two focused runs remain separate; their counts are not combined into Full qualification.

## Change and impact

`WarehouseScope` now chooses PostgreSQL read predicates using the native field/connection dialect, preserving quoted `dbo` identifiers, boolean grants and the existing active-account rule. It retains the actual caller's bound `BusinessUnitOfWork`. PostgreSQL writes require both the provider's isolation property and the server's `SHOW transaction_isolation` result to be ReadCommitted before scope locks. Authorization locks the existing Warehouse with SHARE or UPDATE as appropriate, the active User with SHARE, and one deterministically selected matching grant with SHARE on the same connection. Multiple targets remain distinct and ascending. An all-warehouses grant cannot authorize an absent warehouse.

`SessionContext` uses the provider-specific readable-warehouse query and ordering. SQL Server's existing query/lock branches remain in place. The transaction-completion marker, capability restrictions, session parameter binding, permissions, native handlers and administrative lookup definitions are unchanged. The session query dispatch is source/build checked here; actual session refresh through HTTP belongs to Task 7 and is not claimed by Scope47.

The new fixture invokes native Warehouse List/Retrieve/Summary/Save/Delete and grant handlers with the actual `Serenity.Services.DefaultBehaviorProvider`. Its explicit service-level principals/permissions are the approved persistence-test boundary before Task 7. It does not prove HTTP authentication or capability admission. Administrative lookup authorization uses native script registration and permission-enforcing content access.

The narrow `FocusedHarnessCases` extraction shares the existing source/profile/toolchain/input/closed-ledger predicates between implemented Schema and Scope sets. Schema retains its additional baseline admission and baseline-lock comparison; Program retains the two actual database/process cleanup predicates. Because that shared finalization changed, the impact plan required one complete Schema covering run in addition to Scope47. No unrelated full suite was substituted for those affected checks.

## Source and artifact identities

| Input | Actual identity |
|---|---|
| Task 6 review base | `a0e10d884a47261790ba295ebe21eca89af402d8` |
| Initial frozen Scope fixture | `386dc580fc20b8cb110b3a07dc09d5c011a2ed1f` |
| Fixture compiler correction / meaningful RED | `c4c866fcd5869e875456fd0a8c46f76031755f0e` |
| Corrected application and executed fixture | `8fcd43c3427c60cc97890202b2b13645d07292f0` |
| Current DLL SHA-256 | `f0b3d75cc298c72d3af80a9d224b52f8d416fb52b566c50b938503797db8c776` |
| Current publication manifest SHA-256 | `9ea25b8fa16d59a9a577bcfc16fcaff0bb9a37156150f686506b0d0eb32c71bd` |
| Prior application used for RED | `7ea73dd2405c45b43afd5ab1bcbbd647d99b1f19`, qualified Task 2 build 3 |
| Separately rebuilt Schema baseline | Exact published PG01 source `65cc659bf12c3a7572edf8b119c77ca340890e1e` |

The prior application and baseline retain the DLL/manifest identities in the [Task 2 evidence](WHMS-PG-02-TASK2-RECOVERY-20261214.md). Neither was modified for these tests. The current publication used the existing qualified Default/Release flow, SDK 10.0.405, runtime 10.0.16, Node 24.23.0 and npm 11.21.3. Its build completed in 25.27 seconds with zero compiler warnings/errors, clean generated-source/lock parity and empty stderr. The build stdout retains the known nonfatal npm install-script warning for esbuild 0.28.2; this remains a disclosed Minor under the recovery checkpoint, with no dependency, lock or script-approval change. The coordinator independently rehashed its DLL and manifest before admitting it.

The actual disposable target is the replacement PostgreSQL 18.7 cluster on loopback port 55433 recorded in Task 2's I1 evidence. These executions do not reuse or relabel the earlier unavailable process session. Credentials remain outside the evidence.

Local pre-publication commit identities `7b58e599`, `b708f319` and `6deec67f` were respectively published as `386dc580`, `c4c866fc` and `8fcd43c3` through the authorized connector. Each resulting Git tree was compared before the branch update, then fetched and compared again before local identity alignment. Executions use the actual published identities above, not the preliminary commit metadata.

## Preserved failing attempts

| Attempt | Actual result |
|---|---|
| `task6-scope-red1`, fixture `386dc580`, unchanged app `7ea73dd2` | Prerequisite FAIL: fixture compilation reported CS0136 for a conflicting local name and CS8602 for a nullable entity access. No fixture/database/application process ran. Adapter scratch was removed. This is not the intended RED. |
| Fixture correction `c4c866fc` | Renamed the local while preserving its receipt property name, and required a nonnull entity before the same Id/Name/Description predicates. No expected assertion or application source changed. |
| `task6-scope-red2`, fixture `c4c866fc`, unchanged app `7ea73dd2` | Meaningful runtime RED: compilation was clean and the real migration exited 0. Native Warehouse List reached `Serenity.Services.ListRequestHandlerAsync` and failed with PostgreSQL `42P01`, relation `dbo.userwarehousegrant` does not exist, because the old provider SQL did not quote the PascalCase table. Fixture exit 1, FAIL; only its two actual cleanup rows were checked. |

The meaningful RED created and removed its original fresh database, drained its migration process and removed adapter scratch. No cleanup failure was reported. Its incomplete 2/47 ledger is retained as a failure, not interpreted as successful business coverage.

| Failed evidence | SHA-256 |
|---|---|
| First adapter receipt | `a30908b6dffa2e6724adb5bc21dbe7601152bde041850a33ca6516ab3cbf710d` |
| Meaningful RED raw fixture | `94d158ab23cb9e5a38a98861a07627f00dcc1a50c8bf357eae19539c7f1a5817` |
| Meaningful RED adapter | `86ddae6dc14251b9c7c9bf1dbb01f12cac988ecdff838495f0211f1c900e09e2` |

Only after observing that runtime RED was the production change implemented.

## New focused executions

| Observation | Scope | Covering Schema |
|---|---|---|
| Actual label | `task6-scope-green1` | `task6-schema-green1` |
| Application / fixture source | `8fcd43c3` / `8fcd43c3` | `8fcd43c3` / `8fcd43c3` |
| Required / checked | 47 / 47, exact membership | 170 / 170, exact membership |
| Final raw / adapter status | FOCUSED_PASS / FOCUSED_PASS | FOCUSED_PASS / FOCUSED_PASS |
| Compile / fixture exit | 0 / 0 | 0 / 0 |
| Primary, completeness, cleanup, adapter errors | None | None |
| Owned databases | One fresh, created and removed | Fresh then upgrade, both created and removed |
| Owned application processes | One migration, exited and drained | Seven, all exited and drained |
| Original-token adapter scratch | REMOVED | REMOVED |
| Full / composite eligibility | false / false | false / false |
| Outstanding Full rows at this fixture contract | 540 | 417 |

Scope's closed vector is 14 read, 24 write/race and nine harness parents. The retained observations include ordinary/admin accounts without grants; specific/all/both grants; independent functional permission checks; native operational selection; authorized administrative lookups; native grant patching and actual FK behavior; mixed/invalid target rejection; inactive-account denial; sorted distinct targets and deterministic matching-grant selection.

Both requested and server-altered RepeatableRead/Serializable cases reject before scope row locks or mutation across the three scope write entry paths. The altered cases retain a cached ReadCommitted property alongside the different server level, demonstrating why the server check matters. Native endpoint completion callbacks retain a live successor while rejecting the completed predecessor; the original completion-tracking code is unchanged.

The nine race parents include specific/all grant variants, account deactivation and warehouse deletion, with revocation-first and write-first commit/rollback outcomes. Eight write-first children retain observer/holder/waiter PIDs and actual `pg_blocking_pids` evidence. These are server blocking observations, not conclusions drawn only from delays. Native writes and independent durable-state reads establish the permitted or denied outcomes.

Schema repeats the complete closed schema/upgrade/Name/compatibility/startup vector through the extracted finalizer. Its incompatible migration exits 1 as expected. The startup/restart processes have exit 137 with `StoppedByFixture=true` after their observations; they are not represented as successful migration commands.

| Successful evidence | SHA-256 |
|---|---|
| Scope raw fixture | `d868b25510463adfba1f79d363c12cc249f596a6e408ae9d25b85e8ea6d3b8e2` |
| Scope adapter | `9a5b1c49b66ece965e804dc2ff317fc30c80d12cf181dfdf6524cc4b6b9a97dd` |
| Covering Schema raw fixture | `c8427b15782b31046eb888b4684ffd40d99a7f727294269c511c018564d2b3ca` |
| Covering Schema adapter | `fdbc3a1d7f0ce6df65b1eda09d84ffb0284857fa75e7b914cf695200df5567cc` |

The coordinator independently checked original receipts, exact membership, errors, ownership cleanup and hashes. Decimal-preserving raw/adapter reconciliation matches all 220 Scope numeric leaves and all 1,417 Schema numeric leaves exactly, with zero structural/value mismatches. Each pair has two timestamp spellings individually verified as the same precise instant. The raw fixture remains authoritative; no numeric tolerance or historical projection allowance was applied.

## Commands and retained archive

The coordinator's `runtime/run-focused.ps1` checked committed fixture/adapter inputs and invoked the existing `scripts/build/Invoke-PostgresSmoke.ps1` with `-Stage PG02 -CheckSet Scope` or `Schema`, `-DisposableServer`, exact publication source and DLL hash. Scope has no baseline argument. Schema additionally uses the same five independently verified baseline arguments documented in Task 2: baseline directory, authentic repository, exact baseline source, baseline DLL hash and baseline toolchain ref. The existing adapter records its exact resolved inputs and execution commands.

The qualified build used `runtime/build-publication.ps1 -SourceRef 8fcd43c3427c60cc97890202b2b13645d07292f0 -Label pg02-task6-build1`, which invokes the existing qualification build flow with Default/Release and exact source/toolchain identity. The two successful runner invocations used that build label, the same exact fixture SHA, their named check sets and the labels in the execution table.

The [original documentary archive](raw/WHMS-PG-02-TASK6-RECOVERY-20261214.zip) preserves build reports, manifests/input hashes, both failing attempts, both successful focused runs, raw logs, coordinator results and exact numerical reconciliations. It contains 68 entries, 407,380 compressed bytes and 8,823,073 uncompressed bytes, with SHA-256 `1d3d6f35a3d54db294801d1aeb06f0edb13d0b2277f7b06f9b5f7bba94744b65`. Its index records each original file's size and hash; every indexed entry was verified after creation. Application binaries, credentials and unrelated workspace inventories are excluded.

The [independent Task 6 review](WHMS-PG-02-TASK6-RECOVERY-REVIEW-20261214.md) approves specification compliance and source quality for `a0e10d8..8fcd43c`. It independently reconciles both focused results and records no Critical or Important finding; the known npm warning remains a nonblocking Minor. This is source-review approval, not Owner acceptance or PG02 qualification. Names, UOM/history, catalog numbering/CRUD and native HTTP require their own recreated implementation and evidence. Browser, complete Full591, hosted qualification and affected SQL Server execution remain separate required gates. The current 587-row Full declaration has not yet received Task 7's four explicit HTTP additions; the source-specific outstanding counts above are not relabeled to the future declaration. Owner acceptance, main merge and production activation are not performed.


After Task 6 review approval and completion of the comparison consumers, the previous Task 2 build-3 publication was retired using its original ownership object. Its 17 documentary reports (1,658,192 bytes) were copied and rehashed before removing 838,334,051 publication bytes / 563 files. The exact65 baseline and current Task 6 publication remain. The [original retirement receipt](raw/WHMS-PG-02-TASK2-BUILD3-RETIREMENT-20261214.json) has SHA-256 `1d3215d55614bd059d5ac52c11f1d8a4bf2f1e5a00925bee7d905865fe1d8c4a`; the coordinator independently checked the original slot's absence, each retained document hash and the two protected publications. Neither PostgreSQL target was changed. Earlier raw runs and artifact identities remain in their original archives.
