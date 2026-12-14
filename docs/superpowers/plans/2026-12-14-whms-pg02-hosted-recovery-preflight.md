# PG-02 Task 8/9 read-only preflight — 2026-12-14

> Coordinator preservation note — 2026-12-14: durable read-only preparation, not implementation or runtime evidence. Preserve the reading identities and historical coordination status stated below. Task5 is now independently Approved, final documentary checkpoint `747b50a888dc739dd72d14f7284c754265915b11`; Task4 is active. Task8 and Task9 remain held for their respective approved predecessors and final source interfaces. No Browser/Full/hosted/SQL result, Task7/PG02 completion or Owner acceptance is implied.

Prepared against `5cdcca39833ef5600ae700c90c84be660fa8e355` in `/workspace/scratch/792eb3f6bb98/MyWHMS`. This is a source and filesystem assessment, not execution evidence. No build, test, SQL connection, application, browser, workflow mutation, dependency installation or tracked-source edit was performed. Task 3 is the sole active implementer. Re-read the final Task 7 interfaces after its review and the coordinator's Task 8 release; this report does not qualify a moving future implementation.

Authority: `AGENTS.md`; PG-02 engineering/acceptance; Tasks 8/9 and Global Constraints in `docs/superpowers/plans/2026-12-13-whms-pg02-catalogs.md`; the recovery checkpoint and reimplementation record. The checkpoint supersedes historical d667 paths with the recovery entry's actual separately rebuilt exact `65cc659bf12c3a7572edf8b119c77ca340890e1e` baseline. Task 7 and PG-02 remain incomplete. Source review, local execution, hosted execution, Owner acceptance, merge and production activation remain separate.

## 1. Fixed contracts and handoff from Task 7

The required future counts are Schema170, Scope47, Names134, Uom53, Catalog71, Http128, Browser26 and Full591. At this observed source, Http is still 124 and Full587; Task 7 owns the four approved added HTTP parents. Browser26 is already declared as 17 `PG02-11` rows plus nine common harness rows. External `HostedRequired` remains 23 rows: PG02-12 has six, PG02-13 has nine and composite PG02-14 has eight. These external rows are never satisfied merely by a fixture's successful status.

Task 8 must consume, not duplicate, the final reviewed Task 7:

- Assertion-free native authentication setup in `PostgresDatabase`, with PG02's 32-character lowercase GUID synthetic admin password and unchanged PG01 behavior.
- `CatalogHttpCases.Run(IServiceProvider, PostgresDatabase, Receipt, ApplicationArtifact, string report, CancellationToken)` and its frozen, obligation-complete child ledger. The lost historical 345-child vector is not an expected new count.
- Raw HTTP response entity bytes and file hashes, with parsed JSON/text as projections; credentials, cookies and antiforgery values must remain out of retained evidence.
- One independent `CatalogWorkbookOracle.Read(byte[])` reader shared by Task 7 HTTP exports and Task 8 browser downloads. Task 7's preflight justifies pulling this helper forward; creating another XLSX parser in Task 8 would duplicate an approved boundary.
- Capability-only provider entry point, actual permission/lifecycle/concurrency cases and final harness/dispatch interfaces. Calling broad `ProviderCases.BeforeDatabase` or `PostgresDatabase.Seed` again in later phases would duplicate or add off-scope foundation rows.

The Task 7 preflight is `/workspace/scratch/792eb3f6bb98/pg02-task7-preflight.md`. Its preparation is not an implementation or runtime result.

## 2. Task 8 concrete file/interface map

| File | Required integration and existing limit |
|---|---|
| `tests/postgres/CatalogBrowserCases.cs` | New `Run(PostgresDatabase, Receipt, ApplicationArtifact, string report, CancellationToken): Task`; own real published app/browser processes, seed PG-owned fixture data, import exact browser child observations, independently read persisted values and downloaded workbooks. |
| `tests/postgres/Browser/catalog-scope.mjs` | New bounded native browser lookup/scope journey; preserve existing controls and real same-session behavior. No substitute scope endpoint or new browser framework. |
| `tests/postgres/CatalogWorkbookOracle.cs` | Reuse the reviewed Task 7 helper. ZIP/XML parsing, shared/inline strings, coordinates and numeric text must be independent of the SUT export implementation; reject formulas/external links and ambiguous/missing cells. |
| `tests/masterdata/Browser/exact-decimal.mjs` | Reuse its actual Chrome-channel, stdin credential and `MYWHMS_BROWSER_REPORT` / `MYWHMS_BROWSER_PLAYWRIGHT` contract. It already captures page and console errors and writes screenshots. |
| `tests/masterdata/Browser/master-grid-excel.mjs` | Reuse its `{ address, password, fixture: grids }` input and toolbar/download behavior. Add console-error capture without changing the SQL Server input contract. Browser launch currently occurs before its try/finally, so startup-failure evidence/cleanup also needs an explicit disposition. |
| `tests/masterdata/Browser/package.json`, `package-lock.json` | Retain the single existing exact Playwright 1.65.1 lock. Install into one owned dependency directory; no second lock and no dependency/version change. |
| `tests/postgres/Program.cs`, `CatalogContract.cs`, `PostgresDatabase.cs` | Browser dispatch, Full composition, the exact finite ordered purpose vector, real phase cleanup and PG02-only credentials. Current database constructor accepts only `fresh` or `upgrade`. |
| `tests/postgres/FocusedHarnessCases.cs`, `FixtureRegressionCases.cs` | Add Browser's closed finalization and affected pure coverage; implement Full's actual finalization/residual checks without repeating focused harness rows. Preserve existing focused vectors and old receipts. |
| `scripts/build/Invoke-PostgresSmoke.ps1` | Hash/admit/copy browser JS plus package/lock inputs, record dependency/browser versions and owned process/download artifacts. Current `fixtureInputs` covers only top-level `.cs`/`.csproj`; blindly adding JS to it breaks the current C# finalizer's exact count/comparison. A separate bounded browser-input vector avoids conflating them. |

The coordinator's scratch `runtime/run-focused.ps1` currently checks committed files under `tests/postgres` and the PG adapter, but not reused `tests/masterdata/Browser` scripts/package/lock. Its admission must also cover the actual reused browser inputs before a source-bound Browser/Full claim. Record source/copy/executed hashes, not only the current checkout SHA.

### Browser26: exact required rows and useful proof

Every row below has prefix `PG02-11/`.

| Exact ID | Required observed proof |
|---|---|
| `vi-product-decimal` | Actual vi-VN Product create/edit/reopen, exact posted `UnitPriceText`, native client rejection and separate stored decimal observation. |
| `en-product-decimal` | Same in en-US, including create and minimum/maximum/exact round trips. |
| `vi-factor-decimal` | Actual vi-VN ProductUnitConversion flow and nine-place exact Factor storage. |
| `en-factor-decimal` | Corresponding en-US flow and boundaries. |
| `vi-tax-decimal` | Actual vi-VN Tax create/edit/reopen and six-place exact Percentage storage. |
| `en-tax-decimal` | Corresponding en-US flow and boundaries. |
| `lookup-accent-distinct-selection` | Both independently seeded accent-distinct IDs remain present and selectable in real native lookup controls; retain selected submitted/stored IDs. |
| `lookup-preserved-spelling` | The selected item/dialog/list displays the corresponding stored name, including self-edit display spelling; never substitute the other accent pair's label. |
| `scope-bootstrap` | Actual restricted bootstrap and current readable-warehouse scope for the logged-in browser identity; permissions alone do not supply grants. |
| `scope-existing-cookie-revalidation` | Real native grant/permission/account transitions observed by the same existing browser session on the next request/refresh, without relogin as a replacement assertion. |
| `scope-navigation` | Permitted catalog navigation and scoped warehouse UI; future capabilities remain unavailable and no superadmin bypass is introduced. |
| `workbook-independent-rows` | Downloaded workbooks have independently expected row/column membership, filters and parent filters, reconciled with a separate typed database read. |
| `workbook-exact-decimals` | Exact Product/Factor/Tax values and cell types from XML; do not pass through JS Number/double or use the returned API as the sole oracle. |
| `workbook-warehouse-scope` | Real toolbar export for permitted scope and native View+Export denial/empty-scope cases; no ungranted warehouse leaks. |
| `workbook-name-spelling` | Stored Name spelling and formula-looking strings remain literal data, with correct localized headers. |
| `zero-page-errors` | All invoked browser receipts explicitly include and require an empty page-error vector. |
| `zero-console-errors` | All invoked browser receipts explicitly include and require an empty console-error vector; current master-grid script lacks it. |

The nine `PG02-14` rows are exactly `artifact-source-profile`, `exact-toolchain-locks`, `fixture-input-hashes`, `closed-required-ledger`, `checked-vector`, `focused-ineligible`, `all-owned-databases`, `all-owned-processes`, and `scratch-ownership`. Browser requires no baseline arguments/copy. Its successful status remains `FOCUSED_PASS`, with both qualification flags false and outstanding Full obligations retained.

The existing decimal script uses exact strings `9999999999999.123456`, `9999999999.123456789`, and `7.125001`, vi/en grouping and decimal separators, invalid-input/no-save-request checks, min/max/exact saves and reopen, and display-precision preservation. Traversing the present source yields 39 named child checks; this is a source-derived expectation, not an execution result. Freeze their exact labels/mapping before use, and retain independent post-browser typed SQL observations for the reported row IDs rather than accepting only `status: passed`.

The seven UOM/classification editor slots explicitly retained by the specification are `Product.BaseUnitMeasureId`, `Product.ProductGroupId`, `ProductUnitConversion.UnitMeasureId`, `Customer.CustomerGroupId`, `Customer.CustomerCategoryId`, `Vendor.VendorGroupId`, and `Vendor.VendorCategoryId`. The new native selection vector should name the covered slots and both expected IDs/spellings. Native accent-tolerant matching is acceptable; it is not exact Name-key equality.

`MasterGridExcelMatrix.cs` supplies the existing independent fixture intent for all 16 native ListExcel modules. Its descriptor fields are `Path`, `Id`, `Column`, `SqlField`, `English`, `Vietnamese`, optional `Search`, and optional `ParentField`/`ParentId`/`ParentName`. The JS actually uses `Path`, `Column`, `Search` and the parent fields. With the full 16-descriptor vector, it downloads 32 culture/module workbooks. Product includes literal `=1+1`; contact fixtures include excluded parents. PG must prepare its own equivalent data/expected values and grant the synthetic browser admin explicit scope. These are test fixture grants, never production migration seeds.

### Browser ownership and local execution disposition

Current source has no PG browser launcher. `ApplicationProcess` launches the current dotnet executable and tracks app/fixture process drains; SQL's `ExactDecimalBrowser.Run` uses node/stdin but is not compiled into the PG fixture and does not supply the PG process ledger. A small bounded PG launcher can follow that existing pattern, with actual node/Chrome versions, redirected/drained output, stdin-only secret input, try/finally browser close, bounded failure cleanup and original error preservation. Account for the browser process tree and downloads in the owned resource facts; an app-process-only check must not silently stand in for browser cleanup.

Read-only filesystem observation in this environment: Linux; `/usr/bin/chromium` exists, `/usr/lib/chromium/chromium` and `/opt/google/chrome/chrome` are absent, and `tests/masterdata/Browser/node_modules/playwright/index.mjs` is absent. No browser launch/version command was executed in this preflight. The checkpoint's earlier broken-launcher observation is historical; file existence does not establish a working `channel: "chrome"` browser. The coordinator may install the locked dependency/required Chrome in its single heavy slot, or preserve local Browser/Full `NOT_EXECUTED/NOT_VERIFIED` and use mandatory actual hosted execution. A missing binary/script must fail, never pass as an optional skip.

## 3. Full591: one real run, exact phase and row ownership

Full must use one invocation, one receipt, one current fixture and one current application copy. Its exact ordered parent database purposes are:

`fresh`, `upgrade`, `scope`, `names`, `uom`, `catalog`, `http`, `browser`.

| Phase ownership | Required execution and boundary | Source-declared top-level rows, excluding common harness |
|---|---|---:|
| `fresh` + `upgrade` | Existing `CatalogSchemaCases.Run`; retain its real nested upgrade owner, separately verified exact65 baseline process, fresh schema and populated repeat/start/restart. Dispose/clean its owners before Scope. | 160 |
| `scope` | Fresh current schema; execute the six actual `PostgresDatabase.TypedValues` checks first, then `WarehouseScopeCases.Run`. | 6 + 38 |
| `names` | Fresh schema, actual closed Name implementation. | 125 |
| `uom` | Fresh schema, actual UOM/active-history implementation. | 44 |
| `catalog` | Fresh schema, native Catalog/numbering implementation. | 62 |
| `http` | Fresh schema, actual final Task 7 native HTTP/current-foundation cases including the four approved parents. | 119 |
| `browser` | Fresh schema, actual Browser cases above. | 17 |

This is source accounting for **571 phase-owned rows**, plus **8 residual PG01-09 rows**, plus **12 PG02-14 rows = 591**. It is not a sum of historical focused passes. The current pre-Task7 contract is four rows lower. No focused run's harness finalizer is called inside Full.

The six typed rows are `PG01-08/probe-schema`, `numeric`, `date-time`, `bigint-uuid-boolean`, `timezone`, and `numeric-overflow`. The inherited-timestamp row is already emitted by the Schema-owned native seed. TypeProbe lives in `whms_fixture`, outside the application schema. Its schema creation must occur on the newly created Scope database before any later fixture setup might reuse that namespace.

The eight remaining `PG01-09` rows are exactly:

- `cleanup-guard`: run the existing guard on an actually created, still-owned database; refused targets cause zero mutation calls.
- `command-failure`: actual current migration process with mismatched Npgsql/SQL Server dialect, no selected versions, original failure, and unchanged snapshot. Schema's different `preflight-before-migrate` case does not emit this row.
- `deliberate-failure`: real failure child, actual SQLSTATE42703, original stream/error, matching parent run identity and its successfully created/removed database.
- `receipt-completeness`: actual validator rejects missing/duplicate/extra/failed entries, distinct from business execution.
- `cleanup-main` and `processes-stopped`: reconcile actual parent owners and all original process exits/drains at finalization.
- `primary-process-cleanup` and `stalled-drain-bound`: reuse the real `FixtureRegressionCases.ProcessCleanup` child and its failed/stalled stream observations. Keep partial/undrained hashes separate and retain the original primary SQL failure.

Full's 12 `PG02-14` rows are `artifact-source-profile`, `exact-toolchain-locks`, `fixture-input-hashes`, `baseline-source-artifact`, `closed-required-ledger`, `checked-vector`, `focused-ineligible`, `all-owned-databases`, `all-owned-processes`, `scratch-ownership`, `original-primary-error`, and `bounded-process-drain`.

Concrete Full integration gaps at observed source:

1. `Program.RunCatalogStage` implements only Schema/Scope. `CatalogContract.DatabasePurposes` returns only fresh/upgrade for Full; `PostgresDatabase` constructor admits only those two. Extend to the exact finite eight names without weakening generated-name, successful-CREATE ownership, loopback, token or cleanup guards.
2. Program currently compares sorted purpose sets. Full needs actual ordered creation/phase evidence and verified host/process/database cleanup before advancing, in addition to final exact membership. Keep the existing Schema nested upgrade owner/finally. Do not invent all-created/all-removed facts from a local list.
3. Program final cleanup currently emits PG01-09 for Full but never the additional PG02-14 owner rows. Each required row must be emitted once with a real predicate. Real child databases remain in their original child receipts and are reconciled through the parent failure cases; do not add them to or pad the eight parent purposes.
4. `FocusedHarnessCases.Complete` only admits the implemented focused selectors and assumes `receipt.Focused`. Full needs a separate bounded path. Its `focused-ineligible` row should exercise the focused receipt contract as a pure assertion, not assert that the Full receipt is focused or manufacture a successful Full business receipt. `Receipt.Complete` owns actual final eligibility after all observations.
5. Link Full's `original-primary-error` / `bounded-process-drain` to the actual retained failure-child observations and distinct predicates, alongside their foundation assertions. Do not turn the historical contract-probe result into current process evidence.
6. `Program` currently has an eight-minute whole-fixture deadline; workflow jobs have 35 minutes. Assess these against actual complete workload before qualification. Retain bounded cancellation/cleanup and explicit failures; no unexplained new performance limit or subset fallback.

Add affected pure assertions for finite purpose admission, exact order, immutable Full591/Browser26 vectors, unchanged other focused vectors, missing/extra/duplicate/failed browser child or phase rejection, browser input hash mismatch and real harness selector distinctions. Pure probes establish these contract properties only. If local browser execution is deferred, Task8's report must say which implementation/pure checks were performed and carry actual Browser/Full to Task9.

## 4. Task 9 PostgreSQL hosted route

The current `.github/workflows/whms-postgres.yml` still has one default-depth checkout, no baseline build, no browser setup, and an adapter invocation that defaults to PG01/Full. Its upload selection omits XLSX/PNG/raw response files. Its existing `postgres-foundation` job identity, Ubuntu24.04, PostgreSQL18.7 image digest, health checks, loopback port and v2 triggers must be preserved.

Use the already pinned checkout action twice: current candidate at `current` and exact `65cc659bf12c3a7572edf8b119c77ca340890e1e` at sibling `pg01-source`, baseline `fetch-depth: 1`, both `persist-credentials: false`. Set run working-directory to current; setup-dotnet/node read `current/global.json` and `current/.node-version`. Source/manifest observations must name their own checkout. Evidence is absolute under RUNNER_TEMP, outside both sources. This does not authorize an unbounded fetch or repository-discovery override.

Build baseline once through its own `scripts/build/Invoke-BuildSmoke.ps1 -Qualification -BuildProfile Default -BaselineRef <exact65> -ToolchainSourceRef <exact65>` and candidate once through current's qualified Default route. Verify exact resolved baseline commit, SDK/runtime/node pins, locked dependencies, provenance/DLL/inventory hashes, and retain the distinct rebuilt-baseline identity. Pass all five baseline arguments to current `Invoke-PostgresSmoke.ps1 -Stage PG02 -CheckSet Full`. A candidate stage switch never substitutes for the old publication.

Install the existing locked Playwright dependency and actual required Chrome channel, record versions, and execute the exact Full591/browser obligations. Keep the original dependency lock and known nonfatal esbuild install-script warning; no unrelated script approval or dependency change is authorized. Always-upload must include current/baseline build receipts and logs, service/image identity, adapter/fixture/artifact plan, raw response entities/metadata, browser receipts/screenshots/XLSX, process/cleanup failure artifacts and their hash inventories. Preserve the actual source/run/attempt/job of child failures; a green job heading or aggregate count is insufficient.

## 5. Task 9 SQL Server obligations and the missing invocation

### Existing two-OS runtime gate is real migration proof

`.github/workflows/whms-00b-smoke.yml` retains `build-publish` on Ubuntu24.04 and Windows2025. Windows invokes `scripts/build/runtime/Invoke-RuntimeSmoke.ps1`; Linux invokes `Invoke-SqlContainerSmoke.ps1`, which supplies its actual disposable SQL Server container. `RuntimeFixture.cs` performs current UOW lifecycle, fresh/repeat current migration, exact 28-version observations, and an actual four-version migration baseline followed by current published CLI upgrade and preserved/backfilled legacy user/VersionInfo checks.

That four-version baseline is created by the current fixture's migration runner up to the fourth ID. It is **not an old application publication**. Preserve that distinction. Candidate-only selected current-business suites do not provide historical replay and must not be relabeled as it. Separately compare every historical DefaultDB path and byte/hash at the reviewed baseline and candidate (the root retained the exact 28-file recovery-entry inventory); neither a green migration nor a source-byte comparison replaces the other.

### Existing Windows adapters supply the affected native proof

| Registered suite / actual invocation | Required covered inputs and outputs |
|---|---|
| `selected-masterdata-current-browser` through `tests/qualification/Invoke-Requalification.ps1` | Calls `tests/masterdata/Invoke-MasterDataAcceptance.ps1 -Scope current-business -WarehouseSecurity -Browser -Purchasing -Sales -Transfers -Adjustments -Counts -Returns -Reports -Attachments -Todo -ParityCompletion -AdditionalMigration <0300..2300>`. Executes actual native number/UOM contract helpers, Warehouse scope contract helpers, native HTTP (including role/membership/grant/account lifecycle) and the existing Chrome scripts/workbook oracles. The fixed current-business contract requires all those flags; disclose this runner granularity rather than weakening it. |
| `selected-inventory-current` through the same selected runner | Calls `tests/inventory-core/Invoke-InventoryAcceptance.ps1 -Scope current-business -Increment WHMS-06A`. Its actual Contracts/Program invokes `HistoricalInventoryContracts.Run`, including `VerifyCurrencyHistory` and both `VerifyProductHistory` variants, with independent master/poster SQL sessions and retained business logs. No historical binary is needed for this current-business selection. |

Both registry entries require only the `candidate` artifact. Requalification shares a publication by effective build key across the two suites. Preserve Default/Release in CI and pass a v2 impact plan with explicit Default profile. Do not add `warehouse-sql-baseline`, `runtime-baseline`, `historical-runtime-baseline` or another old publication unless another actually selected suite requires it; their presence is not implied by these two current selections.

`HistoricalInventoryContracts` supplies the exact external freeze obligations: Company currency and timezone, Product Physical and BaseUnitMeasureId; both lock orders, commit/rollback/retry, stale posting rejection and zero-balance history; `InventoryCurrencyLocked`, `InventoryTimeZoneLocked`, `InventoryPhysicalLocked`, `InventoryBaseUnitLocked`, direct SQL547 and timezone51051, original ledger/operation facts and allowed unchanged/unrelated edits. Require the source/artifact-bound raw logs and exact relevant observations. PG02's valid no-history answers cannot qualify these SQL Server history rules.

For the shared Task7 RoleSaveHandler cache fix, extend `tests/masterdata/Http/WarehouseSecurityMatrix.cs::RunNativeRoleLifecycle` / `01R-SEC-01`: warm role-derived scoped reads and durable writes, native RoleRename/RoleRetrieve, unchanged UserRole/RolePermission binding identities, then same-cookie scoped List and durable Update. Existing revocation/restoration/account cases and dependency-cleared cleanup remain required. Current source has the lifecycle but no rename/identity assertions. Task7 may carry this test source with the common fix; **Task9 owns actual selected SQL execution**.

### Workflow/access gap and needed root technical choice

`Invoke-Requalification.ps1` explicitly rejects non-Windows execution, as do the two underlying acceptance runners. The current Windows build/runtime job does not invoke either selected suite. Linux PG/SQL runtime cannot substitute for Windows/LocalDB business/browser/history proof.

Add a concrete Windows hosted invocation of the existing selected runner, either as serial steps in the preserved Windows job or a separately named bounded Windows job, with actual LocalDB/sqlcmd/Chrome admission, exact candidate Default artifact, the reviewed candidate-bound impact JSON and always-retained raw evidence. Preserve both current runtime OS job identities and both vendor jobs. The coordinator should choose the job placement/resource budget; this is implementation ownership, not a new business-policy question. Current source's 35-minute job limit has not been measured for the added workload.

The existing Windows build step does not pass `-Qualification`; the selected runner prepares/validates its own cache publication through `Get-VerifiedQualificationPublish` and shares that key across its selected suites. Do not label the existing unqualified build directory as a qualified selected input or bypass the cache/provenance API to reuse it. Account for any real extra publication in the chosen CI layout; both selected-current suites themselves need only one shared candidate preparation.

The selected plan validator requires real reviewed-base ancestry, exact full delta paths, and every reused receipt's actual tested-SHA delta. A depth-one checkout alone may lack that ancestry. Arrange bounded source history sufficient for the reviewed base in the selected runner's repository; a disjoint PG baseline checkout alone does not satisfy `git merge-base` inside current. Do not set reviewedBase=candidate merely to evade impact analysis, fabricate ancestor objects, or fetch all history by default. Current-only suite artifact selection still needs no older application build.

No Windows execution environment was observed in this preflight. GitHub current-run/job state and credentials were not probed. The parent coordinator already owns connected publication/CI access and the single heavy slot; this report does not assert a current CI outcome.

## 6. Root rulings/closure boundaries to retain

Before Task8 release, explicitly assign the finite-purpose constructor change, ordered Full phase integration, PG02-14 Full finalization and browser input/process ownership to Task8. Confirm that the workbook oracle/raw HTTP/auth prerequisites are inherited from reviewed Task7, not reimplemented. These are technical implementation/evidence choices within the approved scope.

Before Task9 release, choose the real Windows selected-run workflow placement and bounded ancestry materialization, freeze the candidate impact plan, and identify which original raw logs establish each of the 23 external rows. Preserve raw `fixture.json` bytes as authoritative for exact numbers, use arbitrary-precision/decimal reconciliation, and list each allowed representation difference explicitly. No historical numeric allowance is global to new runs.

Review Task8's complete scoped range and actual execution disposition, then Task9's actual hosted/SQL/composite closing delta and the single whole-branch SDD review. Documentation-only follow-ups retain their original tested SHAs and do not need a new app publication without an affected input. Do not turn these preflights, pure checks, focused successes, absent local browser execution or historical green jobs into Task7/PG02 completion, Owner acceptance, main merge, PG03–PG06 completion or production readiness.

## Principal source anchors

- `docs/acceptance/evidence/WHMS-PG-02-RECOVERY-CHECKPOINT-20261214.md`, Task8/9 corrections; current recovery plan header/reimplementation record.
- `docs/engineering/WHMS-PG-02.md` §§2.3–2.4 and §§5–6; `docs/acceptance/WHMS-PG-02.md` external history rows.
- `tests/postgres/CatalogContract.cs`, `Program.cs`, `FocusedHarnessCases.cs`, `PostgresDatabase.cs`, `CatalogSchemaCases.cs`, `Receipt.cs`, `ApplicationProcess.cs`, `FixtureRegressionCases.cs`.
- `scripts/build/Invoke-PostgresSmoke.ps1`; `tests/masterdata/Browser/{exact-decimal,master-grid-excel}.mjs` and package/lock; `tests/masterdata/Http/{ExactDecimalBrowser,MasterGridExcelMatrix,WarehouseSecurityMatrix}.cs`.
- `.github/workflows/{whms-postgres,whms-00b-smoke,g-vendor}.yml`; `tests/qualification/{suite-registry.json,Invoke-Requalification.ps1}`; `scripts/build/{RequalificationPlan,CurrentBusinessContract}.ps1`.
- `scripts/build/runtime/{Invoke-RuntimeSmoke.ps1,RuntimeFixture.cs}`; `tests/masterdata/Contracts/Program.cs`; `tests/warehouse-security/Contracts/Program.cs`; `tests/inventory-core/Contracts/{Program,HistoricalInventoryContracts}.cs`.

Held after preparation. No implementation, execution or branch status promotion is authorized by this report.

## Task9 invocation preparation

Additional source-only inspection, while Task3 remains the sole implementer. HEAD was `f6b444c9149a281001990c603c1c0d8099556200` for the ancestry observation below; no plan was generated, validated or executed.

### Recommended Windows layout

Add one separate `windows-2025` job to the existing PostgreSQL workflow, for example job ID `pg02-sql-selected`, with a distinct display name. Preserve `postgres-foundation` and both existing build/runtime and vendor matrices without changing their names or removing any assertions. Give the new job `needs: postgres-foundation` so its expensive selected SQL work follows a successfully completed PG Full run. A dependency failure/skipped selected job remains unresolved coverage. The tradeoff is longer elapsed time for the complete workstream in exchange for avoiding business-suite cost on a known-failing PG candidate. The new job has its own disk and explicit deadline; set the eventual deadline from available workload evidence and retain cancellation as a failure of coverage.

Check out the exact event candidate with the same pinned checkout action and `persist-credentials: false`; install the existing exact .NET/Node toolchains and admit actual Windows LocalDB/sqlcmd/Chrome. Use one invocation of `tests/qualification/Invoke-Requalification.ps1` with precisely these two registered suites, in declared serial order:

| Suite ID | Arguments | Artifact IDs | Evidence shape |
|---|---|---|---|
| `selected-masterdata-current-browser` | Empty object | `candidate` only | One EXECUTE evidence item for the suite's complete fixed scope |
| `selected-inventory-current` | Empty object | `candidate` only | One different EXECUTE evidence item for its complete fixed scope |

The driver has one preparation loop over the single candidate artifact and a by-effective-key publication map; both suites use that same prepared qualified publication. This is also the intended route in the existing **synthetic** `current-both` orchestration example in `Test-SelectedQualification.ps1`; that example is not native business evidence. No independent `Invoke-BuildSmoke` step is needed in the new selected job, and no unqualified build from the other workflow is imported as a qualified publication. The separate existing runtime job's own build remains its own source/environment-bound artifact.

Supported driver parameters are exactly `-Plan`, `-ReportDirectory`, optional `-CacheRoot`, optional `-ScratchRoot`, and `-ValidateOnly`. It does not accept a publication directory, registry override, arbitrary case selector or suite argument override. Use distinct absolute sibling roots under RUNNER_TEMP for plan input, validate-only output, execution output, cache and scratch. Run optional `-ValidateOnly` into its own directory, then real execution into a fresh directory: validation creates a receipt, and actual execution rejects an already existing report directory. Preserve the original plan file, both normalized suite receipts, full raw directories/archives, provenance, `selected-run.json`, and `requalification.json` with always-upload. Keep only documentary artifacts, not credentials/cache binaries, in that upload selection.

### Candidate binding without a self-referential commit

Commit a **candidate-neutral reviewed impact template**, not a purported final execution plan with the SHA of its own commit. The template contains the fixed reviewed base, suite/evidence/profile definitions and an explicit reviewed path/disposition list. It contains no test result. The existing scripts do not supply a production plan-generator API: `maint01-plan.json` is a worked historical fixture, and the helper functions in `Test-RequalificationPlan.ps1` / `Test-SelectedQualification.ps1` create synthetic repositories/receipts. Do not invoke those test builders as qualification setup or copy their synthetic `reviewedBaseSha = candidateSha` shortcut.

In a short inline workflow PowerShell step, read the committed template as a structured hashtable, obtain the full actual checked-out `git rev-parse HEAD`, and require it to equal the requested `${{ github.event.pull_request.head.sha || github.sha }}` source. Substitute only the documented identity slots: top-level `candidateSha`, the sole candidate artifact's `sourceSha`, and each execution delta's `toSha`. Leave `reviewedBaseSha` and the matching `changes[].fromSha` at the fixed authentic recovery entry. Write this materialized JSON outside the checkout before expensive preparation; do not edit/commit the source tree to insert its SHA. A later documentation commit can retain that exact execution SHA and file instead of changing its identity.

The actual v2 schema/validator requires:

- `schemaVersion: 2`; nonempty `increment`, `environment`, review `reviewer`/`rationale`; hashtable `workload`; arrays for `requiredCiJobs`, `evidence`, `suites`, `artifacts`, `changes`.
- The sole artifact has exactly the supported five fields: `id = candidate`, `role = candidate`, actual `sourceSha`, `configuration = Release`, and `buildProfile = Default`. Unsupported metadata fields inside a v2 artifact reject; put workflow/run/template identities in a separate documentary record.
- Each EXECUTE item has its own ID, gate IDs, rationale, registered `suiteId` and a new relative JSON `receiptPath`. It must not claim `status`, `result`, `testedSha` or `receiptSha256` before execution. The driver requires one evidence item per complete suite.
- One complete `changes` entry from the authentic reviewed base to actual candidate is sufficient when these two selected obligations are both newly executed and no prior evidence is reused in this plan. Each changed path has the actual A/D/M/T status, permitted category, reviewed rationale, and a disjoint affected/unaffected partition covering **both** evidence IDs. No unknown path may be silently auto-classified. Keep the template's path list explicit; the unchanged validator independently computes the full raw Git delta with `--no-renames` and rejects missing/extra/status-mismatched entries. Changes to an already listed file still require renewed impact review; an old rationale is not a permanent waiver.
- A JSON impact template or retained JSON/ZIP evidence file cannot use the validator's `documentation` category merely because it lives under docs: that category is restricted to Markdown documentation paths. Use the applicable existing category with a specific rationale, without weakening the validator.

The driver invokes the existing `Read-RequalificationPlan` / `Assert-RequalificationPlan`, then `Assert-QualificationHead` before preparation. There is no need for a new runtime helper or registry framework. Archive the exact materialized plan bytes and their SHA256, the template path/blob/hash, candidate SHA/tree and reviewed-base SHA/tree. `requalification.json` also embeds `planJson` and hashes that compressed UTF-8 string with `planHashFormat = utf8-embedded-plan-json`; its `planSha256` is **not** automatically the hash of the pretty-printed input file. Retain and distinguish both hashes.

Declare the actual required job names, including the new selected job, in `requiredCiJobs`; do not manufacture their outcomes inside the job. `Invoke-Requalification` does not accept `CiResults` and its normal call to `Write-RequalificationReceipt` leaves hosted reconciliation unverified even if selected execution passes. The root later joins actual source/run/attempt/job receipts in the external PG02-12/13/14 record. This preserves the fact that the two selected current suites do not establish the other OS runtime or historical migration-byte observations.

### Authentic base and bounded ancestry

Use `0b872b75e8d50dd764d50d8e6e594d0b9c97543a` as the reviewed base: it is the authenticated recovery entry before any recreated Task2–7 application implementation. Reviewing its complete delta to the eventual candidate covers the reimplementation and Task8/9 integration, instead of using a late Task8 parent that would omit earlier shared runtime changes. The existing recovery record separately establishes the unchanged application/toolchain/workflow inputs between genuine PG01 source65 and that entry. This proposal makes no reuse claim for missing historical Task2–7 results.

At the observed `f6b444c…` source, `git rev-list --count 0b872b75..HEAD` was **21**. This is a source-graph observation, not a test result. A depth-one selected checkout is therefore insufficient. Use a **bounded static checkout depth**, provisionally 128, and re-evaluate it against the actual final Task9 graph before freezing the workflow. Require that the exact base commit/tree exists and `git merge-base --is-ancestor <0b872b75> <actual candidate>` succeeds in the selected runner's own repository; preserve both identities. If the fixed bound cannot establish that ancestry, fail admission and revise the bounded depth explicitly. Do not replace the base, create synthetic ancestor objects, use `fetch-depth: 0`, or issue credential-bearing ad hoc fetches as a fallback.

Only ancestry/source objects are needed for this selected plan. Both suites remain candidate-only, so this check does not authorize preparing an older application. The PostgreSQL job's separate exact65 depth-one sibling checkout continues to serve its own baseline build; it cannot substitute for ancestry inside the selected Windows candidate repository. The runtime jobs' actual four-version migration baseline and the separate exact 28-file historical-byte comparison remain independently named obligations.

Held after this additional preparation. No qualifying plan or coverage result has been produced.
