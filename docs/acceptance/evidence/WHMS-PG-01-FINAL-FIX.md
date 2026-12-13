# PG-01 final-review correction — FR-I1

## Impact plan (recorded before execution)

Reviewed source/FIX_BASE: `cdc01ce5cb6b12f4c304abf967953ef7300268b3`. Work starts from the clean plan amendment `c3db544f643a4b438f9e5a18f56360938527ca60` on `v2`. This is the single final-review fix wave for completed-unit-of-work ownership. Whole-branch re-review, fixed-source hosted obligations and Owner implementation acceptance remain pending.

The correction will reuse the existing, unchanged `BusinessUnitOfWork` and `BusinessServiceEndpoint`: bind each permission endpoint's freshly created native unit of work, and require that creation-bound transaction identity before the PostgreSQL parent lock. SQL Server retains the guard's early return and the native endpoint owns commit/rollback. No repository mutation algorithm, identity/collation policy, migrations, vendor, package, toolchain, workflow or business capability changes are selected.

| Affected obligation | Planned evidence | Boundary |
|---|---|---|
| Completed predecessor/successor correctness | Commit the regression first; execute it against the retained immutable `6295ce33b178da3fe64b42c21d5ae888020140a1` qualified application. First failing assertion must be the native committed predecessor's first permission use with an active successor on the same connection. | Actual defect RED, not a fresh-unbound caller-policy failure. Preserve original failing receipt/logs. |
| Creation-bound lifetime and native cache ownership | Add 40 independent normal-run PG01-07 assertions: 16 stale cases plus 16 corresponding successor/cache outcomes, four fresh-unbound rejections, four native endpoint/filter commit/rollback outcomes. | Both user and role; native and bound predecessors; commit/dispose; empty/replacement. Native permission services and real relevant cache generations, separate observer and transaction row reads. |
| Existing PostgreSQL foundation | One new qualified Default publication at a clean application/fixture commit; execute the full expanded fixture once against it. | All original 96 assertions retained; planned total 136, including 67 PG01-07. No optional lifecycle selector. Existing fixture-only I1/I2 mode remains explicitly partial. |
| Shared endpoint integration on SQL Server | Root executes the retained hosted jobs against the new candidate. Existing current-only real HTTP user/role replacement assertions exercise both changed endpoints. | Pending; no local SQL Server installation. Native async endpoint success/failure ownership additionally executes on PostgreSQL. No generalized SQL Server concurrency claim. |
| Earlier unaffected source/history evidence | Retain original archives, receipts and identities. Do not rebuild historical inputs. | Neither old local nor hosted PASS qualifies the corrected ownership condition. |

### Complete inherited deltas

The old application's source `6295ce33b178da3fe64b42c21d5ae888020140a1` to FIX_BASE has no application, configuration, migration, dependency/lock, generated-asset, vendor or toolchain delta. Its complete changed paths comprise documentation/metadata and the already-reviewed fixture/adapter corrections: `scripts/build/Invoke-PostgresSmoke.ps1`; `tests/postgres/ApplicationProcess.cs`, `FixtureRegressionCases.cs`, `FoundationContract.cs`, `PostgresDatabase.cs`, `Program.cs`, `README.md`, `Receipt.cs`; and `AGENTS.md`, `docs/INDEX.md`, the PG acceptance/decision/engineering/roadmap/plan/evidence records. Those original process/index/case corrections remain in the new full fixture. Old local application DLL SHA-256 is `1196320fa67b0cdc0ba088b66414eacff156bbd4271b1ba3a59b9944b06af8f3`; its provenance manifest SHA-256 is `a2acc430dc81b356367e98b032f46dd7092acf4ed3794f8b369561de2dc2725a` and its original 563-file inventory remains immutable.

The original hosted `93b46aec2478f480b28567d1da62a8d4fc71cd73` to FIX_BASE delta is documentation/metadata only (15 files, listed in the retained final-review package). FIX_BASE to the starting HEAD changes only the foundation plan. This wave adds the three permission integration source files, focused lifecycle fixture/case wiring, creation-bound adaptation of the existing concurrency fixture, and scoped engineering/acceptance/README/evidence updates. The post-execution record will enumerate exact final paths and source hashes. Original local and hosted schema/provider/auth/storage/history evidence remains historical, with its original limits; affected permissions require new executions.

### Execution and resource plan

Use the sole heavy slot, exact SDK 10.0.405, shared frameworks 10.0.16, Serenity 10.12.1, FluentMigrator 8.0.1, Npgsql 10.0.3, Node 24.23.0, PowerShell 7.7.1 and the owned native PostgreSQL 18.7 loopback cluster. Both telemetry opt-outs must precede process start. `runtime/run-with-postgres.sh` supplies only the protected synthetic environment and owns server start/stop in the same process lifecycle. Never print credentials. Local UTF8/C.UTF-8 evidence remains distinct from hosted en_US.utf8.

Retain RED and GREEN beneath `/workspace/scratch/10409cdfdd6e/runtime/pg-final-fix` in source-qualified directories; keep the original `runtime/pg-task3/build-6295ce3` publication untouched. `Invoke-BuildSmoke.ps1 -Qualification -BuildProfile Default` owns the sole new publication and input/inventory checks. `Invoke-PostgresSmoke.ps1` owns each application copy, fixture compilation, database/process receipts and guarded cleanup. Record actual source/profile/manifest/DLL/fixture hashes, commands, counts, errors and resource cleanup. Initial free space: workspace about 8.0 GiB; `/tmp` about 3.1 GiB. Preserve useful caches and all original evidence; no blanket cleanup.

## Execution status

Regression and correction: **PENDING**. Fixed-source local qualification, hosted PG/SQL Server, composite reconciliation and scoped re-review: **PENDING**. Owner implementation acceptance: **NOT_RECORDED**.
