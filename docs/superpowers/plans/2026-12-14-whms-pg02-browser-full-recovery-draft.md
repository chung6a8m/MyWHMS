# PG-02 Task 8 — browser and Full implementation preflight

> Coordinator preservation note — 2026-12-14: durable read-only preparation, not implementation or runtime evidence. Preserve the reading identities and historical coordination status stated below. Task5 is now independently Approved, final documentary checkpoint `747b50a888dc739dd72d14f7284c754265915b11`; Task4 is active. Task8 and Task9 remain held for their respective approved predecessors and final source interfaces. No Browser/Full/hosted/SQL result, Task7/PG02 completion or Owner acceptance is implied.

> The coordinator independently re-read the pinned Playwright processLauncher/client Browser sources and matched the recorded hashes. The minimal source-bound managed-browser lifetime approach is accepted for implementation design: actual launch/context/close observations plus natural unforced Node termination and complete drains, with no invented Chrome PID/exit-code or all-descendant census. Unexpected disconnect, external termination, missing observations or cleanup errors remain incomplete/failed evidence. Actual predicates and the final workload timeout still require the Task8 freeze and review.

**2026-12-14 · read-only source preparation · HELD · NOT IMPLEMENTED / NOT EXECUTED / NOT VERIFIED**

Reading base: **`a02d883808ff56b40fd1d28965ea1adec90e9693`**, repository `/workspace/scratch/792eb3f6bb98/MyWHMS`. Repository reads used `git show <base>:<path>`; another task's mutable worktree is not the authority for this note. At dispatch Tasks2/6/3 were Approved, Task5 was in independent review, and Task4/7 were unreleased. Their later outcomes are not inferred here. The coordinator must supply the final Approved Task7 BASE and refreshed brief before Task8 source work.

Coordinator update received after preparation: Task5 is independently Approved and its documentary checkpoint is `747b50a8`; Task4 is active fixture-first. This is a reported coordination status, not a source refresh or Task8 release. The immutable reading base above remains unchanged, and source work still awaits Approved Task7 and coordinator release.

This supplements, rather than repeats, `pg02-task8-9-preflight.md` and `pg02-browser-env-preflight.md`. The proposed Task7 child ledger supplies intended shared interfaces; it is not an implemented API or a frozen execution contract. Only this scratch note is written. No tracked source, Git state, fixture, database, application, browser, build, package installation or workflow is changed or executed. No nested delegation occurs. **Task7 and PG02 remain incomplete.**

## 1. Authority and concrete boundaries

Read root/tests AGENTS, the documentation index, Owner/open decisions, PostgreSQL decision/roadmap/contracts/source map, PG02 specification/acceptance, the Task8 plan section and the existing preflights. The recovery checkpoint supersedes historical d667 paths: recovery uses the separately qualified genuine `65cc659bf12c3a7572edf8b119c77ca340890e1e` baseline and its actual new hashes. This note never assigns old d667 hashes to it.

The already accepted environment disposition is **local Browser and Full NOT_EXECUTED / NOT_VERIFIED**, followed by mandatory real hosted execution in Task9. Required Chrome at `/opt/google/chrome/chrome` is absent; the other Chromium launcher is broken. Do not install, change channel, introduce executable aliases, use the shared Playwright1.62.1, change the locked1.65.1 dependency, or report a passing skip. Exact Node24.23.0/npm11.21.3 and Default/Release remain required.

Task8 owns source integration and affected pure proof. It does not manufacture a local Browser/Full result when unavailable. Actual focused Browser is26 parents; actual Full is591 after Task7 adds its four parents. At this reading base, Http124 and Full587 remain the source declarations. Future591 is the approved contract target, not an observed execution or a claim that Task7 already landed.

## 2. Source-confirmed integration map

All line anchors in this note refer to the immutable reading base.

| Source | Current behavior and exact Task8 integration |
|---|---|
| `tests/postgres/Program.cs:70,78–80,188–228,232–296` | Eight-minute deadline; PG02 dispatch only Schema/Scope/Names/Uom; final purpose comparison sorts names. Add deliberate Browser and Full paths. Never allow an added selector to fall into Scope's existing final else branch. Keep one main receipt/current fixture/current copy. |
| `CatalogContract.cs:190–191,263–267,298–346` | Browser's17 business and9 harness rows already exist; Full12 harness rows exist. `DatabasePurposes` currently returns fresh/upgrade for Full/Schema and fresh otherwise. Replace with a closed explicit selector mapping and the required Full order. Preserve other selector membership. |
| `PostgresDatabase.cs:26–46,64–107` | Only fresh/upgrade purposes admitted. Generated name, numeric-loopback/environment credential checks, successful-CREATE ownership and guarded Drop are already independent. Extend only the finite purpose admission; keep generated `whms_pg01_<guid>_main/failure` names and all guards. A purpose is not a caller-chosen database name. |
| `CatalogSchemaCases.cs:27–63,462–519` | Existing Schema includes a nested upgrade owner, actual separate baseline migration and populated repeat/start/restart. Keep that composition and its finally cleanup. Baseline process is disposed before current upgrade; both schema databases finish before Scope starts. |
| `PostgresDatabase.TypedValues:397–451` | Emits exactly six required typed-value rows and creates `whms_fixture` without IF NOT EXISTS. In Full call it once on the new Scope database **before** WarehouseScopeCases setup. Do not repeat Seed or move this onto the already-used Schema database. |
| `FocusedHarnessCases.cs:10–103` | Program owns two cleanup rows; this helper owns seven common rows plus Schema's baseline row. It assumes `receipt.Focused`. Add Browser26 admission and a separate Full finalization path, sharing actual provenance checks without treating Full as focused. |
| `Receipt.cs:12–35,49–55,81–120` | Required vector is copied, Check rejects duplicates and throws on a failed required row, Complete controls eligibility. Preserve these mechanisms. Do not merge old focused receipts or overwrite an interrupted ledger. Composite eligibility stays false. |
| `FixtureRegressionCases.cs:317–391` and `ApplicationProcess.cs:226–306` | Existing real failure child preserves SQLSTATE42703 through failed/stalled drains; cleanup has an uncancelled bounded deadline and never replaces the body error. Reuse this actual child for Full's foundation and additional PG02 predicates. |
| `ApplicationProcess.cs:49–82,146–208` | ArtifactPlan binds original source/publications and token-owned current/baseline copies. Existing process factory is deliberately dotnet-specific; it clears the environment and uses verified artifact input. Do not point that dotnet factory at a Node script or expose PG maintenance credentials to browser children. |
| `scripts/build/Invoke-PostgresSmoke.ps1:125–152` | Copies/hashes only top-level `.cs`/`.csproj` into compile; fixture finalizer expects exactly that set. Browser inputs need a separate explicit vector/copy/admission path, not silently appended C# inputs. |
| `tests/masterdata/Browser/exact-decimal.mjs` | Existing39 named successful observations, native sign-in, actual UI save/reopen, exact input strings, both error vectors, screenshot and finally-close. Reuse its data/credentials contract and freeze its exact expected labels. |
| `tests/masterdata/Browser/master-grid-excel.mjs:16–25,75–84` | Only pageErrors collected; Chrome/context/page launch before try; catch stores a redacted error but rethrows the original; finally writes before close. Add console capture and failure-safe launch/close/report handling, preserving current SQL Server caller input. |
| `tests/masterdata/Http/ExactDecimalBrowser.cs:6–38` | Existing SQL launcher treats absent script as optional and does not provide PG stream/process facts. Use its stdin-credential/native-launch intent, not its optional-skip semantics or claim that it already supplies PG ownership. |

No application UI, seven editor attributes, capability policy, vendor, migration, pin, lock or business change is required by this design. If actual hosted browser behavior exposes an application defect, retain the real failure and return the bounded finding to the coordinator before adapting expectations.

## 3. Full591 composition and ordered ownership

### 3.1 Exact parent purpose vector

The required ordered successful parent creations are:

`fresh`, `upgrade`, `scope`, `names`, `uom`, `catalog`, `http`, `browser`.

Full retains **one existing composite Schema group** for fresh+upgrade, followed by six fresh current-stage groups. Fresh remains available while Upgrade compares its schema, so this is not a claim that fresh must be dropped before upgrade begins. The nested upgrade's own finally drops it; after Schema returns, dispose its host and drop fresh before creating scope. All later groups must fully finish host/application/fixture participants and owned database cleanup before advancing. A sorted final set alone does not establish that order.

| Group / purpose | Actual call path and fixed business rows |
|---|---|
| Schema / fresh, nested upgrade | `CatalogSchemaCases.Run(...)`, including ProviderCases without capability assertions, exact fresh seed, same-stage mutations/restoration, actual exact65 upgrade and current populated repeat/start/restart:160 rows. |
| Scope / scope | Current migration; `database.TypedValues(...)` emits6; `WarehouseScopeCases.Run(...)` emits38. Its real native context rebinds RowFieldsProvider from this group's host. |
| Names / names | Current migration; `CatalogNameCases.Run(...)`:125. |
| Uom / uom | Current migration; `CatalogUnitCases.Run(...)`:44. |
| Catalog / catalog | Current migration; final Approved Task4 CRUD and number entries, same owned database:62. Re-read exact final method names after Task4. |
| Http / http | Current migration; final Approved Task7 setup/capability/native entries including inherited lifecycle/concurrency and real restart-login:119. Do not call broad ProviderCases/Seed a second time or repeat Schema's startup-preservation parents. |
| Browser / browser | Current migration; `CatalogBrowserCases.Run(database, receipt, current, report, token)`:17. Uses the shared assertion-free PG02 auth setup and genuine Chrome. |

Accounting is **571 group-owned rows +8 residual PG01-09 rows +12 execution PG02-14 rows =591**. This is a source ownership crosswalk; it is not the sum of historical executions. No focused finalizer runs between groups. Do not add phase facts as new top-level assertion IDs.

### 3.2 Narrow implementation shape

Keep Program as the owner of finite stage dispatch and final cleanup. A small private helper may contain the already duplicated current migration/admission and host lifetime for a named group, but it must have a finite switch over the existing selectors/purposes, not an arbitrary case-filter runner. Retain every group's checked row delta and migration facts under a distinct key/report label.

For each group record a small ordered fact containing the requested selector/purpose, actual created database name(s), starting/ending assertion positions, process range/IDs, start/end disposition and actual resource completion. Add it before execution and save; mark completion only after the body, host disposal, process joins/drains and database removal really finish. Preserve an incomplete fact on exception. Before advancing require the actual prior process facts to have exit/drain/cleanup observations and the prior database facts to be removed. The parent `databases` list remains an idempotent final fallback; it must not be used to fabricate completion.

Use the correct disposal nesting: the host's using scope must exit **inside** the try whose finally performs database cleanup, rather than declaring a using variable outside and dropping its database before Dispose runs. Scope/Names/Uom already bind RowFieldsProvider from their current host; preserve that per-group rebinding. Do not carry services, wrapped transactions or an old host's cache into a later database.

Final creation reconciliation compares `receipt.Databases.Select(Purpose)` to the exact vector **without sorting**, checks the exact eight actual names/facts and successful create/cleanup/removal, and validates group completion order. Nested upgrade is included through its real receipt fact even though its owner is not in Program's list. Failure-probe child databases stay in their original child receipts; they do not pad the eight parent purposes.

Only one current copied publication and fixture assembly serve the entire run. Keep the existing separately verified baseline copy under the adapter's original token until final adapter cleanup, even though its baseline process has already been released. Do not introduce early baseline-copy deletion, another publication copy per group, reconstructed ownership markers or a second orchestration invocation.

### 3.3 Eight residual foundation rows — actual source paths

| PG01-09 ID | Concrete Full execution and oracle |
|---|---|
| `cleanup-guard` | Call existing `fresh.CleanupGuard(token)` after real successful fresh Create. Its four refused names must cause zero mutation delta and leave the owned fresh DB present. Full-only placement; focused Schema must not receive this extra parent. |
| `command-failure` | While the restored populated fresh DB is still owned, snapshot it and run a real current `ApplicationProcess.Migration(..., dialect: "SqlServer2012")`. Preserve the original provider/dialect error, exit1, zero selected versions, artifact identity and unchanged snapshot. The Schema `preflight-before-migrate` is a different row. |
| `deliberate-failure` | Reuse Program's existing FailureChild logic: actual created child database, actual missing-column SQLSTATE42703, nonzero/FAIL, original streams, matching parent ExecutionIdentity, actual child cleanup and independent absence check. |
| `receipt-completeness` | Exercise the actual Receipt.Validate with the existing small synthetic exact/missing/duplicate/extra/failed vector. This row proves the validator, not a business result. |
| `primary-process-cleanup` | Invoke existing `FixtureRegressionCases.ProcessCleanup` once. Read its original child receipt, primary Npgsql42703, exactly two distinct cleanup failures, actual exited children, partial log contents and database removal. |
| `stalled-drain-bound` | Same actual child; retain the existing500ms bound,1500ms scheduling tolerance,5000ms controlled stall, stdout undrained/stderr drained and actual elapsed interval/timeout. No mocked process result or sleep-only inference. |
| `cleanup-main` | After all groups or failure unwinding, validate actual parent owner facts and exact ordered purposes, including nested upgrade. |
| `processes-stopped` | After all scopes unwind, every parent-created process has actual exit/stream-drain facts. The expected malformed-drain probes are inside the preserved child receipt and are assessed by their separate negative rows. |

Run the non-final residual checks while fresh is still owned, after the Schema body has restored its state. Their database/process children have their own normal ownership and are not extra parent groups. Final checks remain in the parent finally. Preserve primary body errors and append cleanup failures separately.

### 3.4 Exactly-once Full finalization

Program's Full finalization emits the two foundation owner rows above **and** the two PG02 owner rows (`all-owned-databases`, `all-owned-processes`) using the same actual observations with explicitly different required IDs. Focused Program emits only its existing two PG02 owner rows. The common finalizer must never emit those rows again.

Full's remaining ten PG02-14 rows are actual current/baseline artifact/provenance, exact toolchain/locks, fixture+browser input hashes, closed required ledger, checked vector, focused-ineligibility contract, scratch ownership, original primary error and bounded drain. Shared code can calculate the same source-bound facts once, while a separate `CompleteFull` path supplies the Full-specific predicates. Do not invoke `FocusedHarnessCases.Complete` on a Full receipt.

- `focused-ineligible` in Full proves the focused-receipt contract with the same pure validator/in-memory synthetic diagnostic used by ContractProbe. It must not assert that the actual Full receipt is focused, force Full eligibility false after success, save a synthetic Full receipt or insert synthetic business rows.
- `original-primary-error` and `bounded-process-drain` reference the **actual just-executed process-cleanup child**, its original receipt/hash and raw observations. A bounded helper may return that observation or retain its exact path/hash in Facts. Rechecking the original child is acceptable; rerunning it or using only a historical PASS is unnecessary. Keep primary SQL failure, separate cleanup exceptions and partial/undrained hashes distinct.
- `closed-required-ledger` checks exact Full591/Browser26 and externally separate PG02-12/13/composite14. Final `checked-vector` runs last, after all required rows except itself, and validates exact membership/count, no failed/duplicate/extra/missing rows, no primary or cleanup failure and the real phase-order facts.
- `Receipt.Complete` remains the final authority. Successful Full may have QualificationEligible=true for its recorded environment and CompositeQualificationEligible=false. A canceled/incomplete phase cannot acquire eligibility merely because final cleanup succeeded.

The current eight-minute whole-fixture deadline is not proven adequate for the eventual complete HTTP ledger plus three browser scripts. The coordinator must freeze a bounded Full deadline/job budget before qualification, using the final workload and available timing evidence, and retain timeout/cancellation as incomplete coverage. This note proposes no unmeasured performance result or silent timeout increase.

## 4. Browser26 design and reuse

### 4.1 Shared handoff, one application and serial browser work

Re-read the final Task7 interfaces at release. Required shared pieces are assertion-free `PostgresDatabase` auth setup (PG02 password exactly32 lowercase hex; PG01 unchanged), real `HttpCases.Session` cookie/CSRF handling, safe raw business-body retention/culture support, capability-only probe entry and **one** `CatalogWorkbookOracle.Read(byte[])`. CatalogBrowserCases must consume those instead of copying Seed, invoking Http128, bypassing authentication or implementing another workbook parser.

CatalogBrowserCases owns one real served current publication on the already migrated Browser database. It calls real native login/setup and launches these scripts serially, under one admitted dependency installation:

1. Reused `exact-decimal.mjs`; independently reconcile its six created business rows, exact stored decimals and relationships; retire only its known owned dataset through native dependency-ordered deletes after evidence is captured.
2. Seed the fixed PG workbook dataset through native endpoints, including an explicit synthetic-admin all-scope grant; run reused `master-grid-excel.mjs`, read/hash all32 actual downloads and validate them against fixed expectations and typed SQL; clean its known owned dataset before the final scope/lookup journey.
3. New `Browser/catalog-scope.mjs`; run the finite native seven-slot accent-pair selections and same-session scope/navigation/export transitions. Leave all remaining fixture rows to the owned DB cleanup after capturing independent observations.

The exact sequence can be refined before freeze, but dataset isolation is required. The decimal script reopens a grid row by its **displayed price/factor** (`exact-decimal.mjs:81–89,213–219`). Simultaneously keeping another workbook Product at the same high-precision value can create two matching rows and an incidental selector failure. Native cleanup between datasets preserves the reused literal test intent without changing the app, replacing selectors or adding another Browser database. It also avoids claiming an unfiltered conversion workbook has only one row while earlier script conversions are still present. Only exact fixture identities are deleted; no wildcard/table-wide cleanup is proposed.

### 4.2 Exact decimal child contract

The immutable reused script declares39 success observations:

| Label family | Exact cardinality and evidence |
|---|---:|
| `01R-I18N-01 native browser sign-in` |1 real UI sign-in |
| `01R-I18N-02 <culture> <product|tax|factor> create` |6, both vi-VN/en-US; actual posted invariant string and returned integer ID |
| `01R-I18N-03 <culture> <product|tax|factor> list and reopen` |6, exact localized list/input, screenshot |
| `01R-I18N-04 <culture> <product|tax|factor> invalid input` |6, each four invalid values plus malformed grouping; no save request; unchanged retrieved exact string |
| `01R-I18N-05 <culture> <product|tax|factor> <minimum|maximum|exact> save and reopen` |18, literal boundary/input round trips |
| `01R-I18N-06 display precision changes only the price list and preserves exact price on save` |1, three/zero display precision and exact price retained |
| `01R-I18N-07 browser runtime health` |1, pageErrors and consoleErrors both empty |

Freeze the literal expected labels/counts before execution and reject missing/duplicate/extra/failed observations; a scalar `status: passed` is insufficient. These39 are nested browser observations, not new fixture parents. Source reading is not execution.

Map each of the six PG02-11 decimal parents to its corresponding culture/entity child family plus independent typed SQL. The script returns created IDs in the six create observations; query those exact IDs with Npgsql typed reads and verify independently authored names, foreign keys and values: price `9999999999999.123456`, factor `9999999999.123456789`, tax `7.125001`, with the exact default/boundary cases observed in the script. Keep native transport fields as strings; never convert them through JS Number. Min/max validation is not replaced by a final row query.

The English creates occur after the shared vi/en editing loop; the loop edits/reopens the original records in both cultures, then the final separate English create proves the second input culture. Preserve that actual distinction in the parent crosswalk. Do not describe every record as having been independently min/max-edited in both cultures when only the shared original was.

### 4.3 Native lookup selection

Freeze two distinct IDs/spellings for each of the seven retained slots: Product.BaseUnitMeasureId, Product.ProductGroupId, ProductUnitConversion.UnitMeasureId, Customer.CustomerGroupId, Customer.CustomerCategoryId, Vendor.VendorGroupId and Vendor.VendorCategoryId. A suitable finite design uses a plain/accented pair per referenced catalog, with unique PG-owned prefixes and a separate neutral base UOM for the conversion Product.

For both variants of every slot, use the actual `.select2-choice`/dropdown controls and accent-tolerant search, require both independently bound IDs and exact stored labels to remain available, select by the exact label, then submit a real native form. Record the selected value, actual request's foreign-key ID, successful entity ID, reopened displayed label and a separate typed SQL foreign-key/name observation. The logical14 slot/choice cases and any self-edit spelling control are nested children under the two lookup parents. An API lookup payload alone cannot satisfy browser selection. Keep required party fields valid so an unrelated validation failure cannot masquerade as lookup proof.

Do not normalize IDs/names, replace editor attributes, invent an operational ScopeWarehouse endpoint or require accent-sensitive local lookup filtering. Native accent-tolerant matching and exact database uniqueness have separate purposes.

### 4.4 Scope, navigation and existing browser session

Use a real privileged fixture-admin browser context for native grant/permission/account mutations and a separately logged-in ordinary actor context whose login count/cookie identity is checked in memory. Retain only booleans/labels, never cookie values/hashes, passwords, CSRF values or authentication bodies. New script scope setup may remove the prior explicit admin setup grant to observe the no-grant admin state, then restore an owned all grant for further setup; no superadmin bypass is assumed.

The closed journey must observe initial restricted UserData/capability/navigation, ordinary no-grant and specific/all/revoked scope, exact grid row IDs/names, same-session next-request/explicit refresh results and native durable outcomes. Grant/permission/account changes use native endpoints; corresponding post-transition SQL checks use a separate connection. A signed-out inactive account does not regain its original cookie merely by reactivation. Actual navigation uses permitted catalog/Warehouse UI; future operations remain absent/denied under Task7's capability contract.

The existing SessionManager automatically asks for WarehouseScope only when the actual DOM has `[data-session-warehouse]` or `[data-session-warehouse-ids]` (`SessionManager.ts:106–160`). Do not insert synthetic markers into a catalog page or claim a closed operational warehouse widget was exercised. On the native Warehouse grid, observe real bound SessionStatus with explicit refresh flags and a real subsequent grid refresh/navigation. Distinguish those actual operations from automatic client widget replacement. Do not replace native page/bootstrap state with mocked script data or cache resets.

Expected authorization denials must not be hidden by filtering browser console/page errors. The native actor's APIRequestContext can make expected denied requests with the actual existing browser cookie; real UI navigation/toolbar/state checks remain explicit. Any unexpected UI error remains a failed observation.

### 4.5 Workbooks — exact values and row sets

Use the16-module descriptor vector already frozen in Task7's proposal / MasterGridExcelMatrix intent, with both vi-VN/en-US, native quick-search/parent filters and actual normal-toolbar downloads. Each original file is a report-owned `.xlsx`, bound to the request/culture/path and byte length/SHA-256. Parse only with the reviewed shared workbook oracle; compare exact localized captions, cell coordinates/types, expected row IDs/cardinality/filter exclusion and independently fixed values corroborated by typed SQL. A filename, successful download or API JSON alone does not pass.

**Product export precision is explicit in production:** `ProductEndpoint.cs:48–59` calls native List, then sets every `UnitPriceDisplay = UnitPriceText` before Excel export. Thus the actual exported Unit Price column must contain the full invariant exact decimal **as text**, while the visible grid uses localized display precision/currency (`ProductListHandler.cs:13–37`). Do not compare that workbook cell to the rounded visible grid text or demand a numeric Excel cell that loses precision. Factor and Tax text projections are also field-specific literal expectations, not a blanket numeric-to-string allowance.

**Raw/adapter precision limitation stays local to the actual evidence pair:** Task5's observed 12 numeric differences apply only to its new raw/adapter pair. Do not copy that count, field set or explanation into a future Browser/Full report. Inspect every new pair independently, retaining the original raw bytes and SHA256 values before any adapter parsing. Rounded numbers embedded by an adapter are not precision evidence. Exact decimal claims require the independent literal assertions, preserved text lexemes where the transport specifies them, actual typed PostgreSQL values and the exact-text XLSX cells above; none may be reconstructed from a rounded embedded number.

Keep literal `=1+1` as text with no formula; reject external links/formulas. Preserve accent-pair spelling. Contacts require excluded-parent data and actual parent-filter exclusion. NumberSequence's Product filter is distinct from an entity Id filter. Warehouse browser exports require permitted scope plus actual View+Export denial and empty-scope controls; shared master-data exports must not be incorrectly tied to Warehouse:Export.

The four workbook parents have distinct predicates: independent rows/columns and filter truth; exact decimal digits/type; warehouse scope/denial/empty rows; literal/display Name spelling. The same downloaded file can support multiple predicates without adding parent IDs or inventing separate downloads.

## 5. Browser input, process and failure evidence

### 5.1 Separate bounded input vector

At minimum the final Browser/Full adapter must admit/copy/hash exactly:

- `tests/masterdata/Browser/exact-decimal.mjs`
- `tests/masterdata/Browser/master-grid-excel.mjs`
- `tests/masterdata/Browser/package.json`
- `tests/masterdata/Browser/package-lock.json`
- `tests/postgres/Browser/catalog-scope.mjs`

Use a separate `browserInputs` vector with source-relative identity and actual source/copy/executed hashes. Retain the existing C# `fixtureInputs` semantics/count. Copies and one dependency directory belong under the original adapter scratch token; report files/downloads belong in the disjoint retained report tree. Verify plain unlinked paths and exact selection before execution; no caller-selected arbitrary script/filter. Failure children inherit the same admitted plan but execute no browser merely because their parent is Full.

The established dependency command is the single existing lock with `npm ci --ignore-scripts --no-audit --no-fund --prefix <owned browser dependency directory>` (`Invoke-MasterDataAcceptance.ps1:361–388`). Reuse that route with exact admitted Node/npm; record lock/install/source identities and actual installed Playwright1.65.1/Chrome version. Do not install independently per script or use a second package lock. The coordinator's scratch `run-focused.ps1` also needs admission for reused masterdata Browser files before any source-bound Browser/Full run.

Browser-aware finalizer checks require complete exact browser input membership/source-copy equality and loaded dependency version for Browser/Full. Other focused sets retain their original vectors and do not install/run a browser. A pure input-vector mismatch test is evidence for admission only.

### 5.2 Actual process supervision

Use a narrow PG browser-launch helper in the existing fixture, with the current artifact/source identity as the application being driven and a separately recorded exact Node executable/script/dependency identity. Node launch is not an application DLL execution; do not mislabel its executable. Reuse ProcessFact/Drain and bounded cleanup intent, redirect both streams, pass the transient payload only over stdin, close stdin and observe exit/drain completion. Clear ambient environment and explicitly carry only ordinary OS paths, admitted report/dependency locations and needed native runtime settings; never pass WHMS_PG_ADMIN_CONNECTION or CI tokens to Node/Chrome.

Normal script completion requires observed browser/context close, then Node exit and stream drain. On timeout/body failure, cleanup must be attempted with a fresh bounded deadline, terminate only the owned process tree, join/drain and append cleanup errors without replacing the original failure. Preserve incomplete browser receipts and screenshots when safe; a missing receipt or missing browser binary fails actual Browser/Full, never takes an optional-skip route. All three scripts' pageErrors/consoleErrors must be explicitly present and empty, independently of their status strings.

The exact owned Chrome-process observation must be frozen before implementation qualification. Existing ApplicationProcess records dotnet only, and Node exit by itself does not prove every Chrome child exited. The implementation must record actual browser close/disconnect and owned child lifetime/termination evidence and make it part of the all-owned-processes predicate; it must not fill Chrome PID/exit facts from assumptions. Keep Chrome channel and existing fixture guards; do not introduce a general process framework or claim that the unmodified SQL launcher already supplies this proof. This is a technical supervision detail for the coordinator/Task8 release, not an Owner policy question or authorization to start a browser now.

### 5.3 Shared grid-script correction

Move Chrome/context/page creation inside the script's try/finally, using nullable handles so launch failure still writes a failed receipt. Add consoleErrors (and retain warnings separately), actual version fields consistent with the existing decimal script, and explicit successful close state. Keep the input object `{address,password,fixture:grids}`, native UI selectors, Chrome channel and32-title contract.

The present catch rethrows the original error after storing a redacted copy; Node can then print an unsanitized original stack. Preserve a safely redacted primary failure in the report/output and set a nonzero exit, with later close/report failures appended separately. Close must not prevent receipt writing or overwrite a successful body with an unrecorded failure. No credentials/tokens, login screenshots, HAR or browser storage-state files are retained. These source changes also belong to Task9's existing SQL browser regression; no local SQL runtime claim is made here.

## 6. Affected pure proof and release gates

After actual Task7 approval and the coordinator's release, freeze the source-authored Browser child vectors and finite Full composition **before** requested execution. The affected pure contract probe should cover:

| Contract risk | Meaningful pure mutation checks |
|---|---|
| Parent membership | Exact Browser26/Full591, unchanged Schema170/Scope47/Names134/Uom53/Catalog71/Http128, original Foundation140 and separate23 external obligations; immutable returned vectors. |
| Purpose/order | Exact Full eight names/order, Schema fresh/upgrade, focused fresh; reject unknown purpose/selector, missing/extra/duplicate/reordered parent facts and incomplete predecessor cleanup. Do not construct a real DB for this pure check. |
| Browser child closure | Exact39 decimal labels and32 export titles plus frozen new scope/lookup children; reject missing/extra/duplicate/failed/unexecuted child, not merely count mismatch. |
| Input provenance | Separate C#/browser vectors, one edited/missing/extra source/copy/script/lock hash fails; known expected paths are not derived from observed successful files. |
| Finalizer distinction | Full does not invoke a focused-only assertion predicate or duplicate cleanup rows; focused remains ineligible; Complete refuses an incomplete/failed Full. |
| Failure observations | Full primary/drain predicates reject substituted primary SQLSTATE, lost cleanup exceptions, absent partial-log markers, stale run identity, missing actual cleanup or an unbounded drain observation. These are predicate tests, not actual process executions. |

No pure result may be labeled Browser26 or Full591 business execution. Use the coordinator's existing separately owned compile/contract-probe helper against the current qualified application; source-only Task8 changes should reuse the approved Task7 publication locally. Any real runtime source change requires a new bounded impact/build decision, not automatic rebuilds for documentation.

Before Task8 source release, the coordinator should confirm these concrete interfaces/dispositions: final Task7 shared setup/helper/method names and exact Http128 child vector; explicit ownership of Program/finite purposes/Full finalizer/browser input and process facts; the bounded Full deadline/job budget; and the Chrome child-observation mechanism. All are technical within the authorized increment. No new business decision was found.

Task8 then receives one fresh independent review of its full scoped range, including the declared local NOT_EXECUTED/NOT_VERIFIED browser disposition and actual affected pure evidence. Task9 owns genuine hosted Full591/Browser execution, preserved existing CI and actual selected SQL browser/history/runtime proof. Root owns the single heavy slot, publication/source mapping and external reconciliation. No review, acceptance, merge, production status or future increment is promoted by this preparation.

## 7. Source anchors retained for final refresh

Use immutable `git show a02d883808ff56b40fd1d28965ea1adec90e9693:<path>` for every source observation above. Refresh only the affected approved interfaces when final Task7 BASE is supplied.

- `tests/postgres/{Program,CatalogContract,PostgresDatabase,CatalogSchemaCases,FocusedHarnessCases,Receipt,FixtureRegressionCases,ApplicationProcess}.cs`
- `tests/postgres/{WarehouseScopeCases,CatalogNameCases,CatalogUnitCases,ProviderCases}.cs` for real context initialization and phase-owned predicates
- `scripts/build/Invoke-PostgresSmoke.ps1`; `tests/masterdata/Invoke-MasterDataAcceptance.ps1`
- `tests/masterdata/Browser/{exact-decimal,master-grid-excel}.mjs`, `package.json`, `package-lock.json`
- `tests/masterdata/Http/{ExactDecimalBrowser,MasterGridExcelMatrix}.cs`
- `src/MyWHMS.Web/Modules/MasterData/Product/{ProductEndpoint,ProductRow,ProductColumns}.cs` and `RequestHandlers/ProductListHandler.cs`
- `src/MyWHMS.Web/Modules/Common/Authentication/{SessionManager,SessionState}.ts`; `SessionContext.cs`; native Authorization and NavigationModelFactory
- Existing sibling preflights, especially the Task7 proposed shared workbook/auth/raw-evidence interfaces; their original stated reading bases and proposal status remain unchanged

**Prepared and held. Only this note is created. Await final Task7 approval, BASE and coordinator release. Task7 and PG02 remain incomplete.**

## 8. Bounded follow-up — exact Playwright 1.65.1 browser lifetime

**Read-only primary-source inspection; no Task8 source release or runtime execution.** This section resolves the normal-path source question left open in §5.2. It does not make a Browser/Full cleanup assertion pass, select a Full timeout or change the accepted local NOT_EXECUTED / NOT_VERIFIED disposition.

### 8.1 Exact version and primary-source binding

The existing browser-environment preflight already records both lock integrities. Fresh small GETs of the official [playwright1.65.1 metadata](https://registry.npmjs.org/playwright/1.65.1) and [playwright-core1.65.1 metadata](https://registry.npmjs.org/playwright-core/1.65.1) returned the same metadata SHA256 values, respectively `142a893e43143a8660ccbf91827d6112169e1f24939cf78503d23d2e618a5715` and `7508a44c868fc36f8d35466b21293756d2c7ff3eda1da68fccf7b1249b829438`. Both declare **gitHead `bbd948344ea9a60bf1e6f125c02ca99b2b51593b`**, and playwright still declares the exact playwright-core1.65.1 dependency. The previously recorded integrity strings match these responses. No npm archive or dependency was downloaded or installed; metadata and source inspection do not verify installed package bytes.

The close-path source initially read at tag v1.65.1 was then read at the immutable npm gitHead. The client/browser.ts, server/browser.ts and server/browserType.ts responses were byte-identical between those two locators. The commit reads of these three files completed on **2026-12-14T08:14:51Z**; the playwright metadata read completed at **08:14:58Z**. Additional primary files below were read at that same immutable revision. The web-page tool could not open the raw URLs; bounded direct HTTPS source reads succeeded. Only source text and metadata were read into memory.

| Exact pinned primary source | Purpose | Bytes | SHA256 |
|---|---|---:|---|
| [packages/playwright-core/src/client/browser.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/client/browser.ts) | Public Browser.close, connected state and disconnected event | 7637 | `1509e38f3ca65b6be04a6d43e49622c7587643687b8a75da05ec4a83e08c6258` |
| [packages/playwright-core/src/client/browserType.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/client/browserType.ts) | Local launch entry | 9237 | `aba34e19637e207ec2bc845dfa894cf83f9c5bad554e948f50b886b07b646df9` |
| [packages/playwright-core/src/server/dispatchers/browserTypeDispatcher.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/dispatchers/browserTypeDispatcher.ts) | Launch supplies normal BrowserDispatcher | 3449 | `d72a5460f8cdf11001f8ae26af159e6d552dcaad21a83bd1d8cc13e896824a1a` |
| [packages/playwright-core/src/server/dispatchers/browserDispatcher.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/dispatchers/browserDispatcher.ts) | Close dispatch and Browser disconnected event | 7215 | `ae4e4a51e2449f1679f0c5af75ba84250f76dfbf7e14feb46985cf116d661bf0` |
| [packages/playwright-core/src/server/dispatchers/dispatcher.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/dispatchers/dispatcher.ts) | RPC disposal and in-flight close response | 18412 | `d36f4b9599c46ad545e907a3573964b384b855da4c84fdcc80ca7b0db4998860` |
| [packages/playwright-core/src/server/browser.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/browser.ts) | Server awaits owned process close | 10247 | `8b48913bf967f440be683281833869d6b485a01d5c7b8126c508b540dfd141f8` |
| [packages/playwright-core/src/server/browserType.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/browserType.ts) | Normal launch, close-or-kill and failure paths | 17388 | `f63faa5ac82e65629520d25a4c86496aafe9bffc49a5ed6242f885a700cd008e` |
| [packages/utils/processLauncher.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/utils/processLauncher.ts) | Actual ChildProcess close, cleanup and kill | 11478 | `00a14f9c98d0a6db1eb90decd4d9d9f7575f51f90c971bcc9580305017a0598c` |
| [packages/playwright-core/src/server/chromium/crBrowser.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/chromium/crBrowser.ts) | Chromium transport disconnect forwarding | 24801 | `b8553078358be5326ca4905983059947a0f838111f0fde73940bf0e7792c43c9` |
| [packages/playwright-core/src/server/chromium/crConnection.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/chromium/crConnection.ts) | Transport-origin disconnected event | 9863 | `dcdd9ca2091fa6353f69ec2883c4025bd8972166b4fe4f5caadc3c4310a1abca` |
| [packages/playwright-core/src/server/progress.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/progress.ts) | Abort races and cleanup limitations | 7580 | `0770a2b225b77df82f0aefea8ca89b699ebb3e58eb4274771d5e0c0cf43aed01` |
| [packages/isomorphic/time.ts](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/isomorphic/time.ts) | Default internal timeout | 1299 | `82946e2f05595deaf3d5b879e91057882e784394f6ec009b5ebbdff8aa5073bd` |
| [docs/src/api/class-browser.md](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/docs/src/api/class-browser.md) | Pinned public API scope | 13173 | `fe3c45f8ec76ca2a3dad8c91583dcf0a4ecad05f0f77e8fc9c0f9ff5e391ad09` |

The pinned [Node24.23.0 child-process documentation](https://github.com/nodejs/node/blob/v24.23.0/doc/api/child_process.md) was also read:89,116 bytes, SHA256 `595e2f320b9b8dd16ed1a538fee0dc78048555f64bf3f9d3d30437d3e3e3ba41`. Its close-event definition distinguishes process termination plus closed stdio from exit alone; its detached-child/ref discussion explains why an ordinary parent remains alive while a referenced child exists. This is documentation, not a Node/Chrome execution.

### 8.2 Exact normal launch/close guarantee

**Yes: in the ordinary local chromium.launch path, the server-side close implementation awaits termination of the actual Chrome child it launched.** This is stronger than sending a protocol command or observing disconnection. The source chain is:

1. The local client [BrowserType.launch](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/client/browserType.ts) receives a normal Browser object; [BrowserTypeDispatcher.launch](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/dispatchers/browserTypeDispatcher.ts) constructs its dispatcher without reuse/ignore-close options. The Browser client defaults to the ordinary channel-close path.
2. The first normal [client Browser.close](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/client/browser.ts) awaits the close RPC, then its disconnected promise. [BrowserDispatcher.close](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/dispatchers/browserDispatcher.ts) awaits the server Browser close. The server [Browser._close](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/browser.ts) awaits `browserProcess.close()` before completing its remaining connected-state check. Do not use concurrent/duplicate calls as if they supplied independent waits: the server's first-close guard makes later calls a different path.
3. [BrowserType._launchProcess / closeOrKill](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/browserType.ts) binds that close operation to the actual launcher's graceful-close promise. Its internal timeout falls back to the actual launcher's kill promise and awaits that promise.
4. The [process launcher](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/utils/processLauncher.ts) resolves its wait-for-cleanup promise only after the launched ChildProcess's **close event** and the subsequent temporary-directory cleanup attempt. Both its graceful-close and kill-and-wait paths await this promise. Under [Node24.23.0's close-event contract](https://github.com/nodejs/node/blob/v24.23.0/doc/api/child_process.md), that event follows actual child termination and closure of its stdio. No invented PID, OS-wide search or private Playwright hook is needed to understand this relationship.
5. BrowserDispatcher's normal disconnect disposal removes objects/listeners, but [Dispatcher._disposeRecursively](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/dispatchers/dispatcher.ts) does not abort an already-running close controller. The in-flight RPC handler still awaits its method and sends the result. Thus the normal server wait is not automatically bypassed merely because a disconnect event arrives during close.

The guarantee concerns the directly launched Chrome process managed by Playwright and its connected streams. It is **not** an independent inventory of every possible detached OS descendant. Completion of Playwright's temporary-directory cleanup promise means the attempt completed; the launcher logs individual removal failures instead of turning every such error into a rejected close. Do not infer successful removal of every directory from close resolution.

### 8.3 Observable normal completion and the public-API limit

The minimal proposed script observation is one actual local launch, one close attempt, and the following retained facts. Record values only when their actions/events actually occur:

- Launch attempted/succeeded and actual loaded Playwright version; browser connected immediately after launch. Attach the browser-disconnected listener immediately and retain whether disconnection occurred **before** the script requested close.
- For each explicitly created context, its close request, awaited completion and observed close event. Attempt the browser close even if context close fails; preserve both the original error and cleanup error.
- Before the sole browser close request, capture connected state; mark the close request, await it, then capture close resolution, the disconnected observation and connected state after close. Preserve errors and timestamps/order. A request flag or an event alone is not completion.
- Finish all receipt writes after the cleanup outcome is known. The C# supervisor independently observes the owned Node process's actual exit and both completed drains. For a clean successful child require exit0, normal/unforced completion, a complete original receipt with the exact child vector, zero browser runtime errors and no cleanup errors.
- Scripts must finish naturally: set a failing exitCode after safely retaining an error instead of forcing process.exit; do not unref children, introduce another remote connection, or use private hooks. Exact admitted script hashes bind this condition. The [launcher source](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/utils/processLauncher.ts) uses referenced ChildProcess handles and pipes; it does not unref the launched Chrome. The pinned [Node documentation](https://github.com/nodejs/node/blob/v24.23.0/doc/api/child_process.md) therefore supplies a second source-bound lifetime constraint when the supervised Node process ends naturally. Natural Node exit is used together with the actual browser lifecycle observations, never as an isolated browser assertion.

**Public close resolution alone has a real ambiguity.** [Browser.close](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/client/browser.ts) suppresses TargetClosedError. If the target was already closed, or it disconnects in the interval before the dispatcher begins handling close, the method can return without having traversed the normal server wait. A pre-close connected-state check narrows this race but does not eliminate it. The public API does not report whether its resolved result followed the normal RPC response or that suppressed exception. Therefore call a recorded field `browserCloseResolved`, not an invented `chromeExitCode`, `gracefulExitConfirmed` or direct OS-exit observation.

**The local Chromium disconnected event is not itself tied to ChildProcess.close.** [CRConnection](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/chromium/crConnection.ts) emits disconnection when its transport closes; [CRBrowser](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/chromium/crBrowser.ts) forwards that through Browser and its dispatcher. This is separate from the launcher's child-close listener. Transport closure can precede process termination. The returned Browser object, its disconnected event and isConnected=false do not by themselves close this evidentiary gap.

Consequently the combined normal evidence may support a **source-bound conclusion that the managed browser lifetime ended**, using the awaited normal close contract plus unforced natural Node termination/drains and the exact source/runtime identities. It cannot distinguish a last-instant browser crash from a graceful protocol shutdown, cannot assign a Chrome exit code, and cannot attest a census of detached descendants. Do not silently promote that conclusion to the stronger claims. Any observed unexpected disconnection, error, external termination, missing lifecycle fact or failed cleanup remains incomplete/failed evidence. If a later acceptance requirement demands the stronger direct OS observation, it must remain unverified until a separate bounded observation is explicitly approved; this follow-up adds no process framework.

### 8.4 Launch failure and force-kill limits

| Case | What pinned source establishes | Required evidence disposition |
|---|---|---|
| Executable/preparation failure before a child is created | BrowserType preparation may reject before launchProcess. No Browser handle exists. | Retain the actual launch error. Do not synthesize a close/disconnected event or a successfully launched Chrome. Browser/Full coverage fails. |
| spawn failure with no child PID | The launcher handles the spawn error and attempts its temporary-directory cleanup before throwing. | No fabricated PID or process-close fact. Preserve failure; do not treat rejected launch as a browser test. |
| Child starts but browser launch/initialization fails | BrowserType's failure handlers attempt close-or-kill. However those waits are raced against the same progress/abort object; [Progress.race](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/playwright-core/src/server/progress.ts) can already be rejected when cleanup starts. Launch rejection is therefore not a universal completion proof for cleanup. | Preserve original launch error, any actual partial receipt and supervisor exit/drain observations. No Browser handle means no public close proof. A missing final cleanup observation stays unknown/incomplete. |
| Playwright's own close-or-kill fallback completes | The fallback awaits the launcher's actual child-close/cleanup promise. On POSIX its kill targets the child's process group; on Windows it calls taskkill for the tree. | A resolved ordinary close still supports the managed-child termination contract, but public API does not expose whether fallback ran. Do not invent its signal, PID, exit code or “graceful” status. |
| External timeout/cancellation kills Node/tree before normal cleanup completes | The awaited close chain may be interrupted. Kill requested, Node exit or drained Node streams alone do not prove Chrome closure or all descendants stopped. | Record the actual bounded cleanup attempt and its outcome separately, preserve the primary error, keep browser cleanup unknown/failed and qualification incomplete. Never fill missing close facts from the library's intended behavior. |
| Browser was already disconnected or close fails | The client may suppress TargetClosedError; other close errors propagate. | Retain the known early disconnect/error. Do not count another close call as a fresh successful lifecycle or convert it to a PASS. |

The library's [default internal close-or-kill threshold](https://github.com/microsoft/playwright/blob/bbd948344ea9a60bf1e6f125c02ca99b2b51593b/packages/isomorphic/time.ts) is30,000ms. **That is not a hard upper bound on Browser.close:** after the threshold, the fallback still waits for actual child close and cleanup, which can take additional time or fail to complete. No fixture/job timeout is selected here. Keep the coordinator's actual timeout decision held until the final Task7 workload and timings are available; then give cleanup a fresh bounded budget and retain failure when that budget is exhausted.

### 8.5 Decision retained for release

The normal-path question is resolved without a new PID registry or OS process framework. At Task8 release, implement truthful lifecycle observations and the existing narrow Node supervisor contract; keep the public TargetClosed/disconnect ambiguity and abnormal-run dispositions above explicit. Public browser close/disconnect facts plus natural supervised Node completion are source-bound lifecycle evidence, not a direct all-descendant census. Do not install dependencies or launch anything to turn this preflight into a runtime claim.

Only this appendix is added by the follow-up. Repository source and immutable reading base are unchanged. **Task8 source remains held; local Browser/Full remain NOT_EXECUTED / NOT_VERIFIED; final workload timeout remains held; Task7 and PG02 remain incomplete.**
