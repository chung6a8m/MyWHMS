# PG-01 final-review correction — FR-I1

**Current correction:** IMPLEMENTED_CANDIDATE / LOCAL_VERIFIED / CI_VERIFIED. Final local application/fixture `d66789deb81e1d671e3b895647534d3ed2bb09b4` and actual hosted `65cc659bf12c3a7572edf8b119c77ca340890e1e` each pass **140/140**, including all 44 lifecycle additions. Both existing hosted SQL Server runtimes pass **84/84**, all five jobs succeed, and independent reconciliation passes **89/89**. **FR-I1 ADDRESSED; scoped review Approved** for `cdc01ce..befccda`, with no new Critical/Important/Minor findings. Owner implementation acceptance remains **NOT_RECORDED**; no main merge or production activation is implied.

## Original impact plan (recorded before execution)

Reviewed source/FIX_BASE: `cdc01ce5cb6b12f4c304abf967953ef7300268b3`. Work starts from the clean plan amendment `c3db544f643a4b438f9e5a18f56360938527ca60` on `v2`. This is the single final-review fix wave for completed-unit-of-work ownership. The integrated review's FR-I1 is now resolved by the single Approved scoped fix review; actual fixed-source hosted obligations are complete. Owner implementation acceptance remains NOT_RECORDED.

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

Regression commit: `4009d0f25782b4801481623b85202fbb32bcf539`. The actual old-application run is **RED** at `runtime/pg-final-fix/red-4009d0f-app6295ce3/receipt`: compilation succeeded with zero warnings/errors; the process exited 1 at `PG01-07/permission-lifecycle/user/native/commit/empty/rejected`. It had 47 observed assertions (46 PASS, one FAIL) against 136 required; the incomplete remainder is explicitly recorded. The completed native predecessor's first permission update raised no rejection (`error=null`) while `HasStartedTransaction=true`, successor `active=true`, and `sameConnection=true`. Its empty request removed the original `Administration:Security` row inside the successor, while the independent observer still saw the original committed row. This directly reproduces FR-I1 before any application fix. Main database removal, process cleanup and guarded scratch removal succeeded; no cleanup failure. Original receipt SHA-256: `91d650e9192caa3b998ec4d114fe370b6da44cb63b2be9544afb87ab808cd08b`.

The first correction at `41e085f0beabe5e6de3aede06c7fd8380ba92cd3` changed the PG ownership guard and the two endpoint base classes, with common adapters and repository algorithms unchanged. Its qualified artifact is retained as a failed intermediate candidate, not as fixed-source proof. Existing valid direct PostgreSQL concurrency callers now use `BusinessUnitOfWork.Begin`; their original ledger and native unsupported-isolation/missing-parent/completed rejection assertions remain intact.

## Ruling14 amendment: native completion lifetime (before final publication)

Root approved and committed the bounded amendment in plan `5319f6f89cf8f0ad294fbc562dd640c54f3d33f9` after actual Npgsql transaction-object reuse was reproduced. `BusinessUnitOfWork` must subscribe its own nonthrowing completion marker to native OnCommit/OnRollback in its creation-time constructor, before consumers can add callbacks, and short-circuit completed owners before accessing provider transaction properties. Native endpoint completion can bypass the adapter's Commit/Dispose methods. Those wrapper methods, the native callback forwarding, `BusinessServiceEndpoint`, vendor and repository algorithms remain unchanged; failed/cancelled commit semantics are not redefined.

The amended required PG vector is **140**, including **71** PG01-07 and **44** new lifecycle assertions. Four additional independent endpoint completion-callback checks verify the native owner's marker runs before a consumer callback creates a successor. This final vector subsequently passed 140/140 locally and on the actual hosted source; earlier 136-entry trials retain their original failed/incomplete ledgers.

The shared guard additionally receives five bounded current-only SQL Server runtime checks: four sync/async commit/dispose combinations plus a completeness check. They exercise the real public DocumentNumberAllocator business guard, synthetic isolated NumberSequence rows in the existing owned fresh database, exact pending/persisted sequence values, stale-predecessor rejection, active successor work and native event counts. Public application reflection is resolved strictly within `!historical`, with expected ownership errors alone caught and unexpected target exceptions unwrapped. No private framework reflection, package/reference/csproj/runner change, target-guard relaxation or historical/business-suite replay is selected. Actual SQL execution now passes 84/84 on both retained hosted OS entries, including these five additions; local compile/provider-only proof remains separate.

One superseding qualified Default publication is authorized because the first candidate's reusable adapter proved insufficient. Keep both the original application and intermediate app41e inventories and all failed diagnostics. The final artifact and fixture were qualified at clean `d66789d`, followed by the complete 140-entry fixture and actual hosted 140 at `65cc659`; no old execution is relabeled.

### Preserved first candidate and diagnostic attempts

| Attempt | Application / fixture source | Observed outcome |
|---|---|---|
| Original RED | `6295ce33b178da3fe64b42c21d5ae888020140a1` / `4009d0f25782b4801481623b85202fbb32bcf539` | Actual native predecessor accepted and rows deleted in successor; 46 PASS + one FAIL, 47/136 observed. |
| First candidate (`green-41e085f` directory name is not a result) | `41e085f0beabe5e6de3aede06c7fd8380ba92cd3` / same | Native owner correctly rejected, rows unchanged. Fixture assertion still failed because it incorrectly required the old provider object to stay detached/distinct after a successor starts; 47/136 observed. |
| Diagnostic `58839b5` | `41e085f0beabe5e6de3aede06c7fd8380ba92cd3` / `58839b5fb437b3fa491cf6d1da046db43e04fe4f` | Fixture accessed Connection on an already-disposed NpgsqlTransaction before Begin and preserved actual ObjectDisposedException; 46/136 observed, no lifecycle assertion completed. |
| Diagnostic `af4238e` | `41e085f0beabe5e6de3aede06c7fd8380ba92cd3` / `af4238e2006b3047908396e64979b8e340ebbbd5` | Corrected oracle records native completion events/no-current transaction before successor Begin. All eight native predecessor/successor-cache checks PASS, then actual bound predecessor accepted and deletes rows; 54 PASS + one FAIL, 55/136 observed. `completedBeforeSuccessor=true`, `providerTransactionReused=true`, `sameConnection=true`, `error=null`. |

The final diagnostic's receipt SHA-256 is `4903d35d1f41d62c89ee2ef301866850facff7fa3c790259e1ecde9cc7ace824`. All four attempts retained original error/receipt/logs, removed the owned main database and temporary application copy, and reported no cleanup failure. The full `runtime/pg-final-fix/lifetime-gap-diagnosis.json` joins their exact identities and outcomes. The oracle corrections preserve the required ownership behavior: completed supplied owner rejection, unchanged rows and usable successor; they remove an invalid assumption about provider object allocation.

## Final local execution

The superseding qualified Default/Release publication and both current fixtures use clean commit `d66789deb81e1d671e3b895647534d3ed2bb09b4`. Build source tree is `40e0fcd42c774d62b893162c7422faf1dd4ca289`; source inventory SHA-256 is `8049eca70714c0e22a71befb2c319990518a8cce6696ccc5d102d1228bc9e5cf`; effective source SHA-256 is `2ff744debb1f2f72c191926df169ddd888e7c91716b2957ade0bc6ec291d4ba9`. Qualification has an empty source overlay. The exact toolchain remains SDK 10.0.405, both shared frameworks 10.0.16, Serenity 10.12.1, FluentMigrator 8.0.1, Npgsql 10.0.3, Node 24.23.0 and PowerShell 7.7.1.

| Artifact or receipt | SHA-256 |
|---|---|
| Final `MyWHMS.Web.dll` | `87e9a0a6c31794fc6997e84e07fd8d154e768ad76ffc094d143e29adeba3c3fe` |
| Final `publish-provenance.json` | `4e7f3af9cc48576d7b43731db08961bb4d286ba6668ac707134ed5094f237e03` |
| Final PostgreSQL fixture DLL | `89517ac5e07730c3eb214055f7b36b2b2a2429d5e58071844191c715d3d65e77` |
| Final `fixture.json` | `eb8eeae58ef0f9af18377789cc59c8fc915305b38d9e44cb40573bf00958e559` |
| Final `postgres-smoke.json` | `716da63860fea8c44cf562838a52c30e079be942328d6f88d280a15c77f77546` |
| RuntimeFixture DLL (compile/provider-only) | `a47f321e612d52fc5bca97c2da77a3c9126178cba20da9f099ce99deed136af8` |
| Runtime compile/provider-only receipt | `0e4b50f059b6b1d4aa6a90511a35c169562557c795c19ea9c0e74bae692752dc` |

Full evidence root: `/workspace/scratch/10409cdfdd6e/runtime/pg-final-fix`. Final build is `build-d66789d`; full foundation receipt/logs are `green-d66789d/receipt`; bounded SQL fixture compilation/provider-only evidence is `sql-provider-d66789d`. `local-reconciliation-d66789d.json` independently joins complete tested-source deltas, every changed input hash, all publication inventories, both profile locks, every execution attempt and final required counts. Root owns archival/composite/hosted reconciliation; original evidence archives are unchanged.

| Local case | Required / observed / PASS |
|---|---|
| PG01-01 | 5 / 5 / 5 |
| PG01-02 | 3 / 3 / 3 |
| PG01-03 | 3 / 3 / 3 |
| PG01-04 | 26 / 26 / 26 |
| PG01-05 | 5 / 5 / 5 |
| PG01-06 | 12 / 12 / 12 |
| PG01-07 | 71 / 71 / 71 |
| PG01-08 | 7 / 7 / 7 |
| PG01-09 | 8 / 8 / 8 |
| **Total** | **140 / 140 / 140** |

The single full final candidate run exited 0; its body ran from `2026-12-13T12:43:07.3075921+00:00` to `2026-12-13T12:43:21.4154781+00:00`. No parent primary failure, cleanup failure or completeness error was recorded. All 44 new checks ran in the ordinary full vector, alongside the original 96. The four prior incomplete/failed attempts are not added to the PASS count. Native transaction-object reuse was observed in all 16 predecessor rejection cases and all four native completion callbacks. Completed-owner rows stayed unchanged; valid successors remained usable. Successor and native-endpoint commits expired the real UserPermissions group, and role changes also expired RolePermissions; rollback preserved both row/cache state and native event ownership. Actual HTTP user/role mutations and all original concurrency, stored-spelling, isolation and missing-parent cases passed.

`RuntimeFixture.cs` and its unchanged project compile with zero warnings/errors against the final artifact. Its normal `--providers` path passes exactly 21 registration/rejection assertions and exits 0. The new SQL business-lifecycle method is compiled but **not executed locally**; its required hosted outcomes now pass in both existing OS runtime jobs, within their 84-assertion vectors. Its body resolves only public application APIs after `!historical`, so historical compilation has no new static type or dependency requirement. No historical runtime run is claimed.

The final qualified build reports zero compiler warnings/errors, locked/generated source parity, 57 published ES modules and the 563-file inventory. Its raw npm output retains the existing esbuild install-script advisory; the whole log is not represented as warning-free. Build phase timing totals 44.387 seconds; this is the measured sum of phases, not a performance guarantee. Temporary source-build storage measured 912,925,694 logical bytes before guarded cleanup and zero afterward. The original, intermediate and final publication inventories were rehashed after execution: each has exactly 563 matching files with no missing/changed/unexpected file. Final publication size is 838,276,943 logical bytes; the intermediate is 838,276,919; the original is 838,273,847. Both profile locks, vendor tree, historical SQL Server migration tree, both repositories, BusinessServiceEndpoint, workflow definitions and RuntimeFixture.csproj remain unchanged from FIX_BASE.

Every attempt removed its owned main database and guarded application copy. The final two deliberately failing children retain their real SQLSTATE 42703 and their own removed-database records. Parent processes all have recorded exits and drained streams; application exits 137 are explicit fixture-initiated stops, not graceful-shutdown proof. Build/runtime/PG owned scratch roots are empty. The loopback cluster was stopped by the runner trap; final `pg_isready` returned 2/no response on 127.0.0.1:55432. About 6.5 GiB remained in the workspace and 3.1 GiB in `/tmp`. No blanket cleanup, credentials in commands/log summaries, provider/history/package broadening or automatic-approval retry occurred in this wave.

Technical gates are complete: actual hosted PostgreSQL 140, both SQL Server 84 paths (including four lifecycle observations plus completeness), both vendor jobs, independent 89-check reconciliation, additive portable evidence and the Approved scoped re-review. [Current source/run/archive details](WHMS-PG-01-IMPLEMENTATION.md#current-final-review-and-execution) and [composite](WHMS-PG-01-COMPOSITE.json) retain the exact identities. Original final-fix and review reports keep their earlier pending statements as historical snapshots. Owner implementation acceptance remains NOT_RECORDED. The common lifetime change does not qualify business parity, failed/unknown-outcome commit policy, direct provider-transaction manipulation, concurrent use of one unit of work, PG-02 capabilities, production readiness or Owner acceptance. Later documentation-only closeout commits retain the actual `d66789d` build/execution identity.
