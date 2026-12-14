# WHMS-PG-02 Task 5 recovery evidence — 2026-12-14

## Status and approved scope

**FOCUSED_IMPLEMENTATION_VERIFIED / INDEPENDENT_REVIEW_APPROVED. Original Uom53 execution passed at `377d88b9`; the adapter nested fixture has 12 explicitly enumerated non-equivalent numeric projections. Original SHA-bound fixture bytes remain authoritative. Independent review is Approved for this bounded task. Task7 and PG02 remain incomplete.**

Task5 starts from the final Task3 approval/documentary checkpoint `42a88ebfeeb75a6a24d8315b6801536ef8d10f54`, after independent review of Task3 source `5cdcca3..07bd6e3` returned Approved. The unavailable original Task5 implementation and historical Uom result do not qualify this new source. The [recovery record](WHMS-PG-02-REIMPLEMENTATION-20261214.md), [specification](../../engineering/WHMS-PG-02.md) and [plan](../../superpowers/plans/2026-12-13-whms-pg02-catalogs.md) govern this recreation.

The closed focused contract is **Uom53: 26 UOM observations, 18 active-history observations and nine harness observations**. It retains public Preview/Capture APIs, exact decimal arithmetic, native conversion/Product/Company mutation handlers, caller-owned transactions and the reviewed native completion marker. No future inventory capability, history table, number counter or PostgreSQL capability is admitted by this task.

R8/R10 allow Task5 before Task4: direct SQL prepares Products with explicit numbers; the required real existing-Product/conversion/Company mutations select table fields. Product-create allocation and Product/Conversion decimal List/Retrieve projections remain Task4. Tax's projection already exists in Task3. For malformed-stage probes, use an actual unrelated current leaf table such as Tax, so the guard is exercised instead of an incidental missing Product/Company old-row failure.

## Preceding qualified application for meaningful RED

| Input | Exact identity |
|---|---|
| Task5 BASE | `42a88ebfeeb75a6a24d8315b6801536ef8d10f54` |
| Unchanged application source | `07bd6e35e613257b51b6579c6f467803e7fdb77c` |
| Qualified publication | Task3 build3, Default/Release, original slot `q88ab87ad2648` |
| Application DLL SHA-256 | `16f62fbf5927068b069881450888d5b8cf5dfbc53e5ddeaa1b8b3d17d31d49bc` |
| Provenance manifest SHA-256 | `907b619aa4fa77a048bf63df0ffbe131c2a2478f3b2a6720946fe8e67119e5aa` |

The new fixture will be committed and published before its first execution. It consumes this immutable qualified application without rebuilding it or relabeling it as the later fixture/documentary SHA. Production changes remain held until a meaningful native PostgreSQL RED. Compilation, unsupported-selector, permission-setup or incidental fixture failures do not substitute for that behavioral observation.

## Frozen fixture source

Local fixture commit `8ae8e69dacdb2226ecaef3367c6be871e263ee34` maps to published `143a59385f9b578619e1a9dc5c6be44c822c8ca2`, equal tree `c119b02e4a0eccfb81f97f6d7754476d084587ad`. Exactly three files change: CatalogUnitCases, Program's explicit Uom migration/dispatch/finalization admission, and the Uom53 count in FocusedHarnessCases. No application or required-vector file changes. The coordinator fetched and aligned the identical tree before granting the first run.

The complete fixture declares all 53 required parents, including the 12 observed races, eight public/native owner entries, exact internal SHARE signatures, eight committed stage shapes and all four native meaning fields for 32 rejection children. The six-version probe uses the reviewed seventh-stage UserWarehouseGrant boundary, its owned objects and original version row, and independently checks the admitted migration prefix. Static encoding/diff checks are clean; these are source observations, not runtime results.

## Required execution and ownership

The coordinator owns one heavy-operation slot and the existing disposable PostgreSQL target. The implementer edits and statically checks source/fixture only. The fixture must use actual application behavior/cache/localizer services, native row-field initialization, wrapped native connections and explicit fixture permissions that deny SpecialPermissionKeys.Deny. Program owns actual database/process cleanup; the focused helper contributes its seven common predicates exactly once.

The required race vector has six orderings, each with holder commit and rollback: base change before conversion, conversion before base change, capture before factor edit, factor edit before capture, capture before delete, and delete before capture. Distinct real connections/PIDs and observed pg_blocking_pids establish blocking; timing or an incomplete Task alone is insufficient. Every failure path must release the holder and join the waiter before resource disposal.

The same initialized fixture host must first perform valid meaning changes and then reject actual Product BaseUnitMeasureId/Physical and Company BaseCurrency/BusinessTimeZone changes after committed incompatible stage mutations. Each PostgreSQL false-history answer must recheck the full current stage on the supplied connection. Preserve targeted durable entity/counter snapshots and restore malformed metadata in finally. This fixture-host proof is distinct from Task7's later separately started published HTTP-process obligation.

### Bounded fixture access to existing internal capture helpers

InventoryMasterData's Product/Company SHARE helpers are internal and currently have no public PG02 capture consumer. The coordinator permits fixture-only reflection over those exact existing signatures to execute their real SQL on the supplied active owner/connection. Resolve and record the exact declaring type/method/signature and admitted application identity; preserve the original inner exception when unwrapping reflection invocation. Independent PostgreSQL lock/blocking observations and actual native mutation outcomes remain the oracle. Do not introduce a general invocation framework, a public production test seam, a closed inventory operation or additional parent IDs.

Native handlers remain the authority for active-history and mutation behavior. Empty forbidden later relations are controlled rejected-schema probes only, with no synthetic history rows or history-freeze claim. A six-version-prefix rejection must establish the actual intended prefix metadata instead of relying on an unrelated mismatched seventh-stage object; preserve its restoration evidence. These are fixture access/precision decisions within the approved scope, not new business policy. If a fixture reaches the wrong method or incidental failure, the affected observation is invalid and must be corrected before qualification.

## Concrete impact plan

Expected production changes are limited to ProductUnitSnapshots, ProductSaveHandler and InventoryMasterData; CompanySettingsSaveHandler changes only if its existing route requires one. Keep native conversion save/delete parent-lock composition, SQL Server branches, exact BigInteger arithmetic, field-assignment/change detection, migrations, pins, vendor and capability boundaries unchanged.

Execute the complete Uom53 set against the newly qualified changed publication. It directly covers the changed public conversion and native meaning-change/locking paths. Catalog71 in Task4 and native HTTP in Task7 later cover their own broader consumers; affected SQL Server UOM/history freeze obligations remain mandatory in Task9.

If the actual delta only adds Uom admission to the unchanged shared finalizer/dispatcher and the three bounded application paths, Schema170 at `8fcd43c3`, Scope47 at `f2040437` and Names134 at `07bd6e35` may retain their original tested identities with this delta analysis. Do not automatically rerun or relabel them. Any actual wider change requires a revised impact decision before verification. No focused result or sum of focused results qualifies Full or hosted/composite acceptance.

## Meaningful initial RED — task5-uom-red1

Actual execution uses fixture `143a59385f9b578619e1a9dc5c6be44c822c8ca2` with unchanged qualified application `07bd6e35e613257b51b6579c6f467803e7fdb77c`. Compilation exited 0 in 7.11 seconds, with one CS8602 nullable warning and zero errors. The current migration process exited 0 and selected all seven expected versions; the real native service/row/permission context initialized successfully.

The first public Preview call, during `PG02-05/preview-no-lock`, fails with `Npgsql.PostgresException` / SQLSTATE `42P01`: relation `dbo.product` does not exist, position 151. The stack reaches ProductUnitSnapshots.Preview line35 through native SqlHelper. This is a meaningful provider-SQL failure, not an unsupported selector, compilation or fixture-context failure.

The fixture is **FAIL, 2/53 checked**. Those two passing rows are the actual database/process cleanup observations; the first business assertion was interrupted and the other 51 required rows are missing. No business or complete focused pass is inferred. The fresh owned database was removed; migration PID10682 exited 0 and drained both streams; cleanup failures and undrained logs are empty; adapter scratch is REMOVED. Fixture exit is 1.

The original fixture SHA-256 is `5b0040943903ef2595a3e28687e414f476cbfbac30c2cf397551d020d5bcaeb5`; adapter SHA-256 is `32edd17d6c35ab40ea4bb0221ab6e1bac57cdf2624aced9905e3fa4b973d5681`. Independent reconciliation compared **31 numeric leaves exactly**, found zero mismatches, and recorded three timestamp projections representing the exact same precise instants. The raw FAIL is preserved.

After this observation, the coordinator released only the planned PostgreSQL production adaptation and an explicit missing-return guard for the fixture's nullable reflection result at line531. The warning must be fixed by failing a missing observation, not by suppression or weakening expectations. A new qualified publication and complete Uom53 execution are still required. SQL Server and all original required parents/expected outcomes remain preserved.

## First recreated production candidate

Local `48e95ba00699c7530556dee763413a2cfd858437` maps to published `377d88b92fece18ffeced84fc877f881f01f3e93`, equal tree `10c12773b18b977e87bb9f2dac32622fe538dafe`. The coordinator inspected the complete four-file delta and aligned the identical tree before build qualification.

ProductUnitSnapshots adds quoted, nonlocking PostgreSQL Preview and Product-then-conversion SHARE capture. Existing ProductUnitConfiguration provides the internal PostgreSQL actual-isolation guard: both the provider transaction property and SHOW transaction_isolation must indicate ReadCommitted. It returns immediately for other providers. Product/conversion configuration changes use Product UPDATE locking; InventoryMasterData uses SHARE for capture and UPDATE for Product/Company changes. ProductSaveHandler uses a quoted LIMIT existence query under the same parent lock. Every PostgreSQL false-history branch calls the full current-stage validator on its supplied connection before returning false.

The existing SQL Server SQL, public APIs, BigInteger arithmetic, native owner-completion marker, conversion hooks, field-change detection, projections, allocator, capabilities, migrations and pins are unchanged. No public test seam or new common infrastructure file was added. The only fixture change explicitly fails a missing reflection-return identity before dereferencing it; expected outcomes and parent IDs are unchanged.

Qualified build1 and complete current Uom53 execution are recorded below; their actual source identity remains this published candidate. The exact65 baseline and preceding Task3 build3 remain retained for their genuine baseline/before-and-after consumers.

## Qualified publication and complete original Uom53 execution

`pg02-task5-build1` qualifies Default/Release source `377d88b92fece18ffeced84fc877f881f01f3e93`, original slot `q9d36ed4f1d1d`. Compilation took 28.78 seconds with zero compiler/MSBuild warnings and errors; generated-code/dependency-lock parity passed; stderr was empty. The separate known nonfatal npm esbuild@0.28.2 install-script notice remains. The DLL SHA-256 is `5c10bd8983dd83e655bdeb9779d1a799b2bc366e629e773dd2002aee6f184290`; the provenance manifest SHA-256 is `09b9da1f6110c38dfc2d77f13627bc56cdd04f9a549dde7460e55188591a7ff6`. The coordinator independently rehashed both before execution.

`task5-uom-green1` uses matching application and fixture `377d88b9` (full SHA above). The original fixture is **FOCUSED_PASS 53/53**, with all required assertions present exactly once and passing, no unexpected/missing/duplicate rows, and no primary, completeness or cleanup errors. Compilation exited 0 in 5.23 seconds with zero warnings/errors; fixture exit is 0. The fresh owned database was actually removed; migration PID11725 exited 0 and drained both streams; scratch is REMOVED and no log remains undrained. Both qualification flags remain false. Its actual outstanding Full vector has 534 IDs at the then-current Full587 declaration; it is not relabeled as Full591.

The original fixture SHA-256 is `bc1b5d62112c902b98ce1c6166bb1c0096a9baefefb75359190504fee2e41b80`. The original adapter SHA-256 is `2c4662d8395a63c47d7aae7c0bbdc382c15afd2a1ca187dbab12c5ea02404e97`. The adapter reports FOCUSED_PASS and no adapter execution errors, but its embedded fixture numbers are not all equivalent to the original; that separate evidence limitation is detailed below.

The actual original receipt contains the twelve independently observed race outcomes, twenty supported ReadCommitted/lock observations, twenty observations for each unsupported-isolation parent, ten native owner-lifetime observations and all 32 committed-stage/native-field rejection children. The genuine six-version prefix is admitted by the reviewed migration-input validator while active meaning changes reject it. All eight metadata shapes restore exactly, including Tax data, and actual native Product/Company field/counter snapshots remain unchanged on rejection. These are current execution facts; authenticated HTTP and SQL Server history freezes remain separate.

## Exact numeric reconciliation and authoritative raw evidence

The coordinator and runner independently parsed both original files using arbitrary-precision Decimal values. Across **15,216 numeric leaves**, **15,204 are equal and 12 have different numeric values in the adapter's nested projection**. The full audit therefore retains `projectionEquivalent=false`. In addition, **411 timestamp projections** were checked as identical precise instants; their original/projected spellings and paths are explicitly retained in the audit. No raw or adapter receipt was rewritten.

The twelve non-equivalent projections below belong only to this new, SHA-bound receipt pair. They are not accepted by reusing the historical Task5 twelve-difference allowance, and they confer no general allowance for another execution.

| Exact JSON pointer within original fixture / adapter.fixture | Original numeric value | Adapter projected value |
|---|---:|---:|
| `/assertions/1/actual/maximum/baseQuantity` | `9999999999999.999999` | `10000000000000.0` |
| `/assertions/1/actual/maximum/inputQuantity` | `9999999999999.999999` | `10000000000000.0` |
| `/assertions/1/actual/previewMaximum/baseQuantity` | `9999999999999.999999` | `10000000000000.0` |
| `/assertions/1/actual/previewMaximum/inputQuantity` | `9999999999999.999999` | `10000000000000.0` |
| `/assertions/4/expected/baseQuantity` | `9999999999999.999999` | `10000000000000.0` |
| `/assertions/4/expected/factor` | `9999999999.999999999` | `10000000000.0` |
| `/assertions/4/actual/preview/baseQuantity` | `9999999999999.999999` | `10000000000000.0` |
| `/assertions/4/actual/preview/conversionFactor` | `9999999999.999999999` | `10000000000.0` |
| `/assertions/4/actual/factor` | `9999999999.999999999` | `10000000000.0` |
| `/assertions/4/actual/capture/baseQuantity` | `9999999999999.999999` | `10000000000000.0` |
| `/assertions/4/actual/capture/conversionFactor` | `9999999999.999999999` | `10000000000.0` |
| `/assertions/5/actual/1/input` | `9000000000000.000001` | `9000000000000.0` |

Independent raw checks confirm all four factor-one maximum quantity leaves equal the literal `9999999999999.999999`. For the maximum factor, the original expected value, typed factor, Preview and Capture all retain `9999999999.999999999`, and exact `1000 × factor = 9999999999999.999999`. The large-significand input remains `9000000000000.000001`; multiplying by `1.000000001` exactly gives `9000000009000.000001000000001`, which requires more than six decimal places. Both real Preview and Capture return the required native InexactBaseQuantity error. The corresponding original parents pass.

The separate `task5-uom-green1-numeric-disposition.json` is a documentary reconciliation, not a new application execution or a waiver. Its SHA-256 is `6d66c71dd9fb9ca4681623eb1e73ce00d5d241856dd774b20f97dc7710ceb329`. It binds the exact source/raw/adapter hashes, enumerates all twelve differences and records the independent exact arithmetic checks. The original fixture bytes remain authoritative for numeric behavior. The adapter nested projection must not be used as equivalent precision evidence, and no lossy projection is silently normalized. Independent review must assess this explicit disposition and the retained original evidence.

## Original documentary archive

[WHMS-PG-02-TASK5-RECOVERY-20261214.zip](raw/WHMS-PG-02-TASK5-RECOVERY-20261214.zip) contains 60 entries, 866,742 compressed bytes and 13,710,486 original uncompressed bytes. Its SHA-256 is `6b46b64d16f8c05651e332ae7b6af434a543604cd533e6bf175916ce43f0bf43`. It preserves the consumed Task3/current Task5 publication documents, original RED and complete Uom runs, raw/adapter receipts, logs, input/artifact plans, the complete exact reconciliation and the source-bound numeric disposition. The archive manifest lists every original entry's size and hash, and all entries were independently rechecked after creation.

No receipt or failed status is rewritten, no binary or credential is included, and the archive supplies no new execution or eligibility. The later independent review is a separate gate.

## Results and remaining gates

The meaningful RED and complete original Uom53 result above are new source-bound executions. The original documentary archive is preserved above; independent review is Approved below. No additional unaffected suite was rerun. Schema170, Scope47 and Names134 retain their original identities under the independently reviewed bounded impact plan. Browser/Full local execution remains NOT_EXECUTED/NOT_VERIFIED under the accepted CI-first route; actual hosted Full/browser and selected SQL evidence remain required. Task7 and PG02 are not complete; Owner result acceptance, main merge and production activation are not performed.

## Final independent review and successor boundary

The [independent Task5 review](WHMS-PG-02-TASK5-RECOVERY-REVIEW-20261214.md) is copied verbatim from the reviewer report (19,245 bytes; SHA-256 `727b1aa3c03d890fb3ec00d175d5de2d83c9122d19e5f9032b65bd16cd7c87ab`). It assesses fixed source `42a88ebfeeb75a6a24d8315b6801536ef8d10f54..377d88b92fece18ffeced84fc877f881f01f3e93`: specification compliance and task quality are **Approved**, with no Critical or Important findings. It independently reconciles the exact parent/child evidence, real locks and native owner/stage outcomes, genuine six-version prefix, original artifact/archive identities and every numerical difference. The twelve non-equivalent adapter projections remain explicit; the original raw numeric observations qualify the scoped result. M1 retains the existing nonfatal npm install-script notice; dependency pins and script-approval policy are unchanged.

The review accepts the bounded original-SHA Schema170/Scope47/Names134 reuse and retains all later SQL Server, authenticated HTTP, browser, Full and hosted obligations. It recommends no additional heavy execution for this inspected delta. The initial evidence/archive checkpoint is published at `a02d883808ff56b40fd1d28965ea1adec90e9693`; its tested application/fixture remains `377d88b9`, not that documentary SHA.

After approval, the preceding Task3 build3 was retired with its original ownership token. The coordinator independently verified all 17 retained documentary files (1,662,619 bytes), the original slot's absence and the retained exact65 baseline/current Task5 build1 DLL and manifest identities. The removed publication contained 838,347,519 logical bytes in 563 files. The [original retirement receipt](raw/WHMS-PG-02-TASK3-BUILD3-RETIREMENT-20261214.json) has SHA-256 `2ea744b102ec75839aa040bf983acbb8d90c50bffcf4839e1572a4a236a74b98`; it remains separate from the earlier immutable Task5 archive. PostgreSQL targets were untouched.

Task4 starts after this final documentary checkpoint and uses the unchanged qualified Task5 build1/application `377d88b9` for fixture-first Catalog71 RED. Exact numbering and Product/Conversion native decimal projections remain its source and execution obligations. Task7 and PG02 remain incomplete; no Owner result acceptance, main merge or production activation occurred.
