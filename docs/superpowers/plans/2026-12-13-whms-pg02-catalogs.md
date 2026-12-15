# WHMS-PG-02 Catalogs and Warehouse Scope Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement and qualify PostgreSQL catalog/settings/UOM/numbering and warehouse scope through native Serenity services and UI, with the approved catalog-name uniqueness rule and preserved SQL Server behavior.

**Architecture:** Add two forward PostgreSQL migrations and one database-owned canonical Name-key function. Keep native Rows/handlers/permissions, add narrow exact-Name and provider-SQL adaptations, and expand the existing capability boundary only after persistence/locking checks. Extend the existing publication-bound PostgreSQL fixture with independent stage contracts and distinct current/baseline application processes.

**Tech Stack:** .NET SDK 10.0.405/runtime 10.0.16; Serenity 10.12.1; FluentMigrator 8.0.1; Npgsql 10.0.3; PostgreSQL 18.7; Node 24.23.0; existing Playwright 1.65.1 lock; Default publication for CI.

**Spec:** [WHMS-PG-02 engineering specification](../../engineering/WHMS-PG-02.md), particularly §§2–6; [recorded Owner decision](../../decisions/PG02-STRING-01-CATALOG-NAMES.md); [PG roadmap](../../roadmap/WHMS-PG-ROADMAP.md); [incremental requalification](../../engineering/INCREMENTAL_REQUALIFICATION.md). The specification's exact schema, literals and case matrix travel with this plan; do not substitute remembered summaries.

**Status:** approved-roadmap execution plan, 2026-12-13 (Asia/Bangkok); PG02 is [CLOSED / OWNER_ACCEPTED](../../acceptance/evidence/WHMS-PG-02-CLOSEOUT.md) under the original [hosted evidence](../../acceptance/evidence/WHMS-PG-02-IMPLEMENTATION.md). Original task text and local paths describe the planning and recovery boundary. Foundation evidence-extension entry is `54cee2d1a3287a940ce27be477564489d0ddcbbb`, a documentation-only follow-through after the qualified local/hosted source and Approved scoped review. Repository-relative paths below are rooted at `/workspace/scratch/10409cdfdd6e/MyWHMS` (R).

### Recovery execution entry — 2026-12-14

The [recovery checkpoint](../../acceptance/evidence/WHMS-PG-02-RECOVERY-CHECKPOINT-20261214.md) and [new execution record](../../acceptance/evidence/WHMS-PG-02-REIMPLEMENTATION-20261214.md) govern continuation after loss of the original checkout/publications. Start from the authentic published `v2` history at `0b872b75e8d50dd764d50d8e6e594d0b9c97543a`. Task 1 is published; original Task 2–7 source and raw evidence have not been recovered. Reimplement them with new identities and fresh affected evidence. **Historical checkpoint:** Task 7 and PG-02 were incomplete at recovery entry. This is superseded for the recreated implementation by the 40d41f9d hosted evidence and 2026-12-15 Owner closeout; the original lost source/evidence are not relabeled recovered.

The original local paths and d667 publication below are historical inputs, not available resources. Exact published PG01 source `65cc659bf12c3a7572edf8b119c77ca340890e1e` is present in the new clone; its separately qualified Default rebuild supplies the new local baseline with its own hashes. Preserve all original provenance and never assign historical binary hashes to this rebuild.

Use this dependency order for recovery: **Task 2 → Task 6 → Task 3 → Task 5 → Task 4 → Task 7**, followed by the still-required Tasks 8/9. Bring the approved Tax.PercentageText dialect projection from Task 4 into Task 3 as an explicit native-read prerequisite, with real failing/passing evidence and scoped review. Native Warehouse Name handlers require Task 6 scope SQL, and Tax List/Retrieve selects PercentageText. Keep Product.UnitPriceText and ProductUnitConversion.FactorText in Task 4 with their native Catalog checks: the closed Names vector does not exercise those rows, and Task 5 save/delete paths select table fields. Task 5 can use the existing UOM fixture precedent's direct-SQL Product setup while retaining actual native conversion and existing-Product/Company mutations; its required cases do not include ProductCreate or native projection Retrieve. Complete Catalog71 in Task 4 only after those UOM/history paths exist. This changes sequencing, not the closed assertion vectors or business policies.

Apply the checkpoint's four exact HTTP parent additions only to Http/Full, yielding Http128 and Full591. Full must own the ordered fresh, upgrade, scope, names, uom, catalog, http and browser phases. Keep every required assertion, actual ownership fact and external obligation; no partial or synthetic Full result is permitted.

The original HTTP child-ID vectors were not recovered. Preserve the checkpoint's reported 174/5/39/127 child totals as historical information only. Before Task 7 execution, freeze a new explicit child-ID ledger and crosswalk to every approved CRUD, live-stage, scope and Name obligation; do not pad or drop cases to reproduce an unavailable historical vector. Record the new vector/counts at their actual source. The four parent additions, closed focused parent counts and Full591 contract remain unchanged.

Task 3 recovery R12 permits the narrowly demonstrated PostgreSQL `UPPER(Name)` field-mapping repair described in specification §2.3 after actual RED at fixture `f6b444c9` / application `8fcd43c3`. Validate the original native field/function first, preserve UPPER semantics and bound values, and retain negative field/read/filter checks. Do not canonicalize explicit transformations or rewrite raw empty IN/NOT IN semantics. This is a technical compatibility correction, not a new Name policy or permission bypass.

Task 3 recovery R13 permits a narrow PostgreSQL Name literal-backslash correction for Contains/StartsWith after the actual failed literal child at application `e39de5cd` / fixture `c9732fc7`. Keep native bound LIKE/UPPER operators and an explicit retained escape, with original preconditions. Raw intentional LIKE, non-Name fields/modes, SQL Server and vendor remain unchanged; the literal/search parent identities and expected correct matches stay required.

## Global Constraints

- PG02-STRING-01 is approved: case-insensitive, accent-sensitive, NFC-equivalent, leading/trailing whitespace ignored for uniqueness, display spelling preserved with native input trimming. Apply only to Warehouse, UnitMeasure, ProductGroup, CustomerGroup, CustomerCategory, VendorGroup, VendorCategory and Tax. No repeated policy question.
- Use `NFC(casefold(NFD(TrimWhitespace(s)) COLLATE pg_catalog.pg_unicode_fast))`, compared under explicit `pg_catalog."C"`, with PostgreSQL's qualified Unicode 16.0 semantics. The explicit whitespace set is U+0009–000D, U+0020, U+0085, U+00A0, U+1680, U+2000–200A, U+2028, U+2029, U+202F, U+205F, U+3000. No NFKC, generic accent removal, ICU dependency or client-only uniqueness.
- Preserve native accent-tolerant interactive lookup/search when distinct IDs, correct names and authorization remain intact. Exact Name filters and uniqueness share the database key; Contains/StartsWith/LIKE/ordering are separately tested native operators. No blanket seven-editor replacement or new ScopeWarehouse endpoint.
- Preserve every historical DefaultDB migration byte/ID, SQL Server's 28-version vector and four-version legacy baseline. New PG IDs are `20261213010000` and `20261213020000`; PG's five foundation IDs remain unchanged. SQL Server retains its native collation-bound behavior.
- Preserve quoted PascalCase identifiers in `dbo`, Search Path=dbo, existing provider rejection, existing dependency/toolchain/profile locks, native Serenity extension points and vi/en behavior. Vendor is reference-only.
- Preserve UTF-8 without BOM and LF, four-space C#/general indentation and existing two-space JSON/csproj/CSS overrides from `src/MyWHMS.Web/.editorconfig`. Current common/PG fixture files already use UTF-8/LF; no formatting-only churn.
- Primary qualification is CI. An actual complete hosted run can fulfill the CI gate without a laptop PostgreSQL installation or duplicate full local run. Absent local browser/database execution remains local NOT_EXECUTED/NOT_VERIFIED, never LOCAL_VERIFIED; required hosted cases still execute.
- Consume final Ruling14 `BusinessUnitOfWork` completion tracking. Native completion can bypass wrapper Commit/Dispose and Npgsql can reuse transaction objects. No reference-only replacement guard. Lock-dependent PostgreSQL rereads require ReadCommitted; caller owns commit/rollback.
- Keep future inventory/document/report/attachment/Todo/profile/Mobile capabilities closed. No stub history tables, future counters, seeded warehouse grants or superadmin scope bypass.
- Independent expected schema/case vectors precede execution. Missing, duplicate, failed, unexpected or skipped required checks cannot pass. Local execution, hosted execution, reused evidence, rebuilt baseline, Owner acceptance and production readiness remain distinct.
- Use one coordinator/heavy slot and existing storage/target/provenance guards. No heavy restore/build/SQL/browser work starts without the coordinator's slot grant. Task/reviewer agents do not independently publish or launch parallel heavy runs.
- Implementation continues on `v2`. The original execution lacked CLI fetch; the recovery entry now has an authentic fresh clone containing exact `65cc659`. Use the applicable entry's actual source and publication identities. The coordinator owns tree-identical connected-GitHub publication mapping when CLI write authentication is unavailable and records local/remote identities separately. No merge to main or production activation is implied.

## Review Focus

1. Equivalent direct SQL/concurrent Name writes must collide while accent-distinct records retain separate IDs and original spelling — Tasks 2/3/8.
2. A later schema, shadow relation or already-running old process must not return a false “no history” answer — Tasks 2/5.
3. Completed native owners and RepeatableRead snapshots must not invalidate numbering, parent-lock or scope guarantees — Tasks 4/5/6.
4. Exact baseline migration must execute from its own verified publication; a focused case set or historical 140-count must not masquerade as current full-stage proof — Tasks 1/2/9.
5. Native scripts, existing cookies, session refresh and catalog XLSX must obey the exact capability/warehouse boundary — Tasks 6/7/8.

---

## Entry identities and resource ownership

| Input | Fixed identity / handling |
|---|---|
| Local source at planning | `54cee2d1a3287a940ce27be477564489d0ddcbbb`; complete foundation evidence-extension entry, documentation-only after c0157da |
| Published foundation source | `65cc659bf12c3a7572edf8b119c77ca340890e1e`; coordinator reports its tree equals local c0157da and scoped review Approved |
| Confirmed foundation entry | Scoped source review Approved; local PG 140/140 at d667; hosted PG 140/140 and SQL 84/84 on each OS at 65cc659; all five jobs succeeded; independent CI reconciliation PASS 89/89. These qualify the foundation, not PG02. |
| Foundation CI reconciliation | `/workspace/scratch/10409cdfdd6e/runtime/pg-ci-final-fix/ci-reconciliation.json`, SHA-256 `109e0a1c707c7450719400c49a77b31c6e255ce0d51cf4674c0b5922537d7624`; documentation/archive extension is committed at `54cee2d1a3287a940ce27be477564489d0ddcbbb`. |
| Retained local baseline | `/workspace/scratch/10409cdfdd6e/runtime/pg-final-fix/build-d66789d/published`, source `d66789deb81e1d671e3b895647534d3ed2bb09b4`, Default/Release |
| Local baseline DLL SHA-256 | `87e9a0a6c31794fc6997e84e07fd8d154e768ad76ffc094d143e29adeba3c3fe` |
| Local baseline manifest SHA-256 | `4e7f3af9cc48576d7b43731db08961bb4d286ba6668ac707134ed5094f237e03`; manifest is the parent build directory's `publish-provenance.json` |
| Local baseline build key | `290925ec685a7b657fb3ebd53a529a342732e471028b5afcf86c675aad70f9a7`; empty overlay, 563-file inventory, original source identity retained |
| Hosted baseline build source | Exact `65cc659bf12c3a7572edf8b119c77ca340890e1e`, fetched by a separate bounded checkout in Task 9; record its own rebuilt artifact hashes. Never stamp the local d667 binary as 65cc659. |

The [final-fix record](../../acceptance/evidence/WHMS-PG-01-FINAL-FIX.md) holds the local raw identities. Task 1 records the confirmed reconciliation and evidence-extension entry `54cee2d1a3287a940ce27be477564489d0ddcbbb`; no rerun is required merely for that documentation-only closeout. Owner implementation acceptance remains NOT_RECORDED and does not block the already-authorized PG02 increment.

**Count-based budget:** one active development checkout; one coordinator/heavy operation; one selected current publication per effective application input key; one retained local PG01 baseline. Tasks 2–7 can change application inputs and may each need one coordinator-owned publication for their meaningful focused test cycle. Task 1 uses the retained baseline for fixture-only checks; Tasks 8/9 reuse the latest matching application publication locally when only fixture/workflow/docs changed. Reviewers consume retained results; they do not repeat successful runs on unchanged inputs. This is not permission to prebuild six candidates or retain all superseded copies.

At any time own at most one temporary build source root, or the fixture's current application copy and temporary baseline copy; serialize builds and fixture execution. Release the baseline process immediately after upgrade setup. Retain its one temporary copy under the adapter’s original owned scratch token until fixture final cleanup; record actual copied/retained bytes and guarded cleanup. This bounded Schema/Full overlap avoids a new IPC/deletion API; keep the immutable original. Track current/source/baseline/fixture directories, leases, processes, database creation facts, browser downloads, retained logical bytes and retirement reasons in the task ledger. Root reported about 6.4 GiB free; this is an observation, not a capacity guarantee or new quota. Old provisional publications, failed candidates and foundation evidence are not this plan's cleanup targets. No cleanup now, blanket deletion or invented ownership markers.

For each new intermediate candidate, the coordinator calls existing `New-QualificationScratch` from `scripts/build/QualificationStorage.ps1` to create an owned slot, with that helper's original token marker and direct-child checks. Put its build report/publication inside the slot. Copy required documentary receipts/logs/provenance and all consumed input/output hashes to permanent task evidence outside the slot before retirement. After consumers finish and hashes reconcile, call existing `Remove-QualificationScratch` with the original returned ownership object; record retired publication hashes and complete rebuild inputs. Retain d667 plus one current candidate, rather than every approximately 804 MiB intermediate. Do not add a cleanup API, attach markers after the fact or retire an unresolved failure's needed input. Record any temporary overlap required by a specific fix/reproduction in the coordinator's resource ledger.

SDD execution uses one fresh implementer and one task-scoped reviewer per task, then one whole-branch review. Record actual BASE..HEAD, brief/report/review paths and heavy-slot ownership in this plan's ledger. No nested agents or parallel implementers. Continue between authorized tasks; technical rulings belong in the ledger. The coordinator has completed the preflight scan and continues through these authorized tasks without another plan-approval pause.

## File ownership and verification protocol

| Task | Primary ownership |
|---|---|
| 1 | PG02 acceptance/impact/independent contracts; existing PG adapter, process/receipt/database fixture interfaces |
| 2 | Two PG migrations, Name-key DDL, production schema-stage validator; schema/upgrade fixture |
| 3 | Native exact Name behavior and eight list-handler integrations; Name fixture |
| 4 | Three decimal Row expressions and DocumentNumberAllocator; CRUD/number fixture |
| 5 | Product/UOM/company locks and active history guard; UOM/history fixture |
| 6 | WarehouseScope and SessionContext provider queries; scope/race fixture |
| 7 | Exact capabilities, native HTTP, restricted admin envelope and landing |
| 8 | Existing browser reuse, bounded scope browser, independent workbook oracle |
| 9 | Hosted baseline retrieval/build, CI Full invocation, selected SQL Server execution, evidence/source-map closeout |

Task 1 introduces `-Stage PG02 -CheckSet Full|Schema|Names|Catalog|Uom|Scope|Http|Browser`. Every non-Full set is a closed diagnostic contract and returns `FOCUSED_PASS`, `QualificationEligible=false`, its exact checked vector, and the complete outstanding Full vector. It cannot supply PG02 full acceptance or hosted PASS. Full local success means complete current local obligations only; hosted/composite obligations remain separate. No arbitrary case-ID/filter switches.

All database-dependent task cycles use the same coordinator command after Task 1 implements it:

```powershell
# candidateArgs contains PublishDirectory, ReportDirectory, ExpectedPublishHead,
# ExpectedPublishAssemblySha256 and DisposableServer; credentials stay in environment.
& ./scripts/build/Invoke-PostgresSmoke.ps1 @candidateArgs -Stage PG02 -CheckSet <named-set>
```

Schema and Full additionally receive the separately verified baseline arguments defined by Task 1. Exit 0, the expected scope/status, exact checked IDs, zero completeness errors and successful owned cleanup establish the focused result. A new test runs against the preceding matching application artifact to establish its expected failure where feasible, then against the minimal changed artifact; no mutation of retained publications. Compilation failures do not replace the intended database/behavior assertion. During Tasks 2–6, use the existing explicit fixture permission context for real persistence/locking; native authorization is proved through HTTP in Task 7.

### Task 1: Independent contracts and stage-aware artifact harness

**Dependencies:** confirmed foundation entry above and coordinator's evidence-extension entry commit; recorded Name decision already approved.

**Files:** Create `docs/acceptance/WHMS-PG-02.md`, `docs/acceptance/evidence/WHMS-PG-02-IMPACT.md`, `tests/postgres/CatalogContract.cs`. Modify `scripts/build/Invoke-PostgresSmoke.ps1`; `tests/postgres/{Program,Receipt,FoundationContract,PostgresDatabase,ApplicationProcess,ProviderCases,HttpCases,FixtureRegressionCases}.cs`, `PostgresFixture.csproj`, `README.md`. Preserve historical FoundationContract expected facts; any observation-model extension keeps their defaults and uses explicit current-stage mapping. Documentation index/source map updates belong to this deliverable.

**Interfaces:**

- Consumes existing `Receipt.Check/Validate`, `PostgresDatabase` ownership, `ApplicationProcess.Migration/Serve`, qualified publication helpers and the fixed baseline table above.
- Produces `PostgresStage { PG01, PG02 }`, `PostgresCheckSet { Full, Schema, Names, Catalog, Uom, Scope, Http, Browser }` and `CatalogContract.Required(PostgresCheckSet): Dictionary<string,string[]>`, with a separate Full/hosted ledger and immutable source-authored expectations. No candidate discovery generates expected values.
- Adds adapter inputs `Stage`, `CheckSet`; for PG02 Schema/Full require `BaselinePublishDirectory`, `BaselineSourceRepository`, `ExpectedBaselineHead`, `ExpectedBaselineAssemblySha256`, `BaselineToolchainSourceRef`. Other focused sets do not need a baseline copy. Local BaselineSourceRepository=R and source/toolchain ref=d667; hosted uses the Task 9 sibling checkout.
- Produces `ApplicationArtifact(string Directory, string SourceSha, string AssemblySha256, string ManifestSha256)`, `ApplicationProcess.Migration(Receipt, string report, string label, ApplicationArtifact, string connection, string? dialect=null)` and `ApplicationProcess.Serve(Receipt, string report, string label, ApplicationArtifact, string connection)`. The current fixture references current assemblies only. Baseline migrate is a separate process with its own working directory/content root and identity.

- [ ] Add `FixtureRegressionCases.ContractProbe(): int` and `Program --contract-probe`, with assertions that missing/duplicate/failed/unexpected ledger rows fail and a focused receipt is ineligible for Full. Use actual `Receipt.Validate`; no database is needed. Freeze schema/function/index/seed and the spec's literal Name vector before running candidate behavior.
- [ ] Implement stage/check-set parsing and receipt admission. Unimplemented check sets report incomplete/failure until their owning task lands; never add placeholder passing bodies. Keep existing PG01 and process-cleanup probe behavior.
- [ ] Implement separate current/baseline provenance validation, source repository resolution, application working directories and a created-database vector. A baseline source repository equal to R is valid locally; otherwise require a distinct disjoint source root. Reject nested source roots and source/publication/report/scratch overlaps through existing guards, with pure pre-mutation regression cases. Retain numeric-loopback/environment credential/ownership guards. Use separate `PostgresDatabase` instances with their existing generated ownership names rather than accepting arbitrary caller-supplied names.
- [ ] Expand observation models for exactly eight expected expression indexes, checks, CASCADE, `indnullsnotdistinct`, function metadata and populated catalog snapshots. Retain rejection of an unexpected expression index and process-drain/primary-error regressions. Separate fresh one-admin seed checks from populated upgrade sentinels.
- [ ] Write the current-stage foundation mapping: seven migration types/IDs, current schema, changed catalog denials, ordinary Warehouse:View envelope, new capability identity and all-owned cleanup. Preserve authentication, permission lifetime/races and storage intent. Do not simply concatenate an unchanged five-version/140-expectation object with PG02 cases.
- [ ] Run the compiled fixture's `--contract-probe` against the retained baseline's runtime/deps context through the coordinator. Expected: exit 0 and no SQL/app process launched. Record the exact compile inputs and unchanged baseline inventory. Commit this task and obtain its task-scoped spec/quality review.

### Task 2: PostgreSQL schema, canonical Name indexes and migration-stage guard

**Dependencies:** Task 1 interfaces/oracles.

**Files:** Create `src/MyWHMS.Web/Migrations/Postgres/PostgresDB_20261213_0100_MasterData.cs`, `PostgresDB_20261213_0200_WarehouseAccess.cs`; `src/MyWHMS.Web/Modules/Common/AppServices/PostgresSchemaContract.cs`; `tests/postgres/CatalogSchemaCases.cs`. Modify `DataMigrations.cs`, the fixture observer and Schema dispatch only as required.

**Interfaces:**

- Produces `dbo."CatalogNameKey"(input_name text) RETURNS text`, immutable/strict/parallel-safe SQL function, and the eight `UX_<table>_Name` expression indexes under `C`, exactly as spec §2.
- Produces `PostgresSchemaContract.ValidateMigrationInput(IDbConnection): void` and `RequireCatalogStage(IDbConnection): void`. First accepts only explicit valid source prefixes/object states; second requires the full current PG02 state. SQL Server does not enter these methods.
- Produces `CatalogSchemaCases.Run(IServiceProvider, PostgresDatabase, Receipt, ApplicationArtifact current, ApplicationArtifact baseline, string report, CancellationToken): Task`, owning PG02-01/02 and database portions of PG02-06/09.

- [ ] Add named cases `versions-and-types`, `schema-and-seeds`, `name-key-direct`, `constraint-negatives`, `pg01-upgrade`, `populated-repeat` and `migration-stage-rejections`; commit exact expected schema from spec §3: 17 new tables, 17 non-PK uniques, 12 FKs, eight checks, one key function, 25 application tables plus VersionInfo, five counter seeds and no grants.
- [ ] Implement both forward-only migrations without historical edits. Check UTF8/qualified Unicode built-ins before mutation. Preserve generated-always identity and first CompanySettings seed Id=1. Do not add a nonblank Name CHECK or truncate folded keys.
- [ ] Wire source-stage validation before `MigrateUp` and full-stage validation afterward. Check version gaps/duplicates/later IDs, per-prefix objects/normalized identity columns, shadow public objects and table/view/partition/foreign/materialized relation kinds. Do not treat missing VersionInfo beside business relations as fresh.
- [ ] Execute direct SQL case/accent/NFC/whitespace INSERT/UPDATE duplicates, concurrent equivalent keys, all/specific grant duplicates and coexistence, invalid grant shape, parent FKs/delete protection/user cascade and numeric/check/null bounds. Assert actual 23505/23503/23514/23502 or appropriate range SQLSTATE; recover every expected failed transaction correctly.
- [ ] Run `-CheckSet Schema @localBaselineArgs`: real d667 baseline migrate out of process, seed identity sentinels, then candidate migrate; separately candidate fresh and populated repeat/start/restart. Assert old VersionInfo descriptions/times and foundation/identity state preserved. Guard negatives leave source schema/versions unchanged.
- [ ] Retain `FOCUSED_PASS` evidence, original failures and all owned cleanup; commit and task-review. This is not native catalog or full PG02 proof yet.

### Task 3: Native exact-Name uniqueness and equality integration

**Dependencies:** Tasks 1/2; fixed literal Name vector from spec §2.4.

**Files:** Create `src/MyWHMS.Web/Modules/MasterData/Services/{CatalogNameEquality,CatalogNameUniqueBehavior,CatalogNameListHandler}.cs`; `tests/postgres/CatalogNameCases.cs`. Modify these list handlers: `MasterData/Warehouse/RequestHandlers/WarehouseListHandler.cs`, `MasterData/UnitMeasure/RequestHandlers/UnitMeasureListHandler.cs`, `MasterData/ProductGroup/RequestHandlers/ProductGroupListHandler.cs`, `MasterData/CustomerGroup/RequestHandlers/CustomerGroupListHandler.cs`, `MasterData/CustomerCategory/RequestHandlers/CustomerCategoryListHandler.cs`, `MasterData/VendorGroup/RequestHandlers/VendorGroupListHandler.cs`, `MasterData/VendorCategory/RequestHandlers/VendorCategoryListHandler.cs`, `Settings/Tax/RequestHandlers/TaxListHandler.cs`, all under `src/MyWHMS.Web/Modules/`.

**Interfaces:** `CatalogNameEquality.AppliesTo(IRow): bool` identifies exactly the eight rows; `Key(BaseCriteria): BaseCriteria` renders only the fixed qualified function/C collation. `CatalogNameUniqueBehavior(ITextLocalizer)` derives native BaseUniqueConstraintSaveBehavior with native sync/async save hooks. `CatalogNameListHandler<TRow>(IRequestContext)` derives `ListRequestHandlerAsync<TRow,ListRequest,ListResponse<TRow>>`. `CatalogNameCases.Run(IServiceProvider, PostgresDatabase, Receipt, CancellationToken): Task` owns the exact-name/native part of PG02-09.

- [ ] Add `native-duplicate`, `native-self-edit`, `exact-equality-filter`, `exact-criteria-and-in`, `equivalent-save-race` and `display-preservation` cases. Explicitly assert EA=ea, a≠á, composed/decomposed ắ equal, the complete whitespace vector, ß/SS and sigma/ligature folds, dotted/dotless-I and width boundaries. Expected literals never call the candidate key to obtain themselves.
- [ ] Implement native prechecks with bound values, self-Id exclusion and existing UniqueViolation localization. Qualify native expression-index 23505 humanization; adapt only a demonstrated missing mapping, preserving the original exception.
- [ ] Override `ApplyFieldEqualityFilter` and use a native CriteriaFieldExpressionReplacer subclass for bare Name EQ/NE/IN/NOT IN; validate original request fields/values/permissions, then create trusted bound key expressions. Preserve NULL/empty-array behavior, other fields and SQL Server base paths. Keep Warehouse's scope predicate composed.
- [ ] Keep raw selected Name and all existing LookupEditor attributes/scripts. Verify native Contains/StartsWith/LIKE/literal `%`/`_` handling, explicit Name/Id pagination and distinct accent-pair lookup IDs separately; no equality claim for broader search.
- [ ] Run `-CheckSet Names` with real handlers under explicit fixture permissions. Expected: native duplicate/self/race/equality and display assertions pass; SQL Server behavior remains unchanged in the source diff. Commit and task-review.

### Task 4: Exact decimal projections and transactional catalog numbering

**Dependencies:** Tasks 1–3; preserves the final foundation UOW implementation.

**Files:** Modify `src/MyWHMS.Web/Modules/MasterData/Services/DocumentNumberAllocator.cs`, `MasterData/Product/ProductRow.cs`, `MasterData/ProductUnitConversion/ProductUnitConversionRow.cs`, `Settings/Tax/TaxRow.cs` (the latter three under `Modules/`). Create `tests/postgres/CatalogCrudCases.cs`, `CatalogNumberCases.cs`.

**Interfaces:** Preserve `DocumentNumberAllocator.Next(IUnitOfWork,string,ITextLocalizer?): string`. Add PostgreSQL dialect expressions for UnitPriceText/FactorText/PercentageText only. Both new case classes expose `Run(IServiceProvider,PostgresDatabase,Receipt,CancellationToken): Task`; Catalog check set owns PG02-03/04 portions ready at this stage.

- [ ] Add `decimal-projection-exact`, `five-number-namespaces`, `number-rollback`, `number-after-failed-save`, `number-exhaustion`, `number-concurrency` and `number-owner-lifecycle` cases. Assert min/max exact decimal strings, zero/defaults, rejected excessive scale, final int value 2147483647, missing/exhausted counter and invariant Prefix-D6 output.
- [ ] Use PostgreSQL quoted atomic UPDATE/RETURNING on the caller's active UOW; preserve the SQL Server OUTPUT branch and typed reads. No nextval/cached counter/separate commit. Retain Ruling14 native marker/callback handling without replacement.
- [ ] Add CAST-to-varchar(40) dialect expressions while retaining original SQL Server expressions and native decimal-string validation. For conversion projection here, direct SQL can seed the row; full conversion handler mutations belong to Task 5.
- [ ] Verify actual numbered native save paths and rollback after allocation using existing contract intent. Include stale predecessor with usable successor, native completion callbacks and both commit/dispose paths. Full CompanySettings meaning changes wait for Task 5.
- [ ] Run `-CheckSet Catalog`; qualify bounded CRUD/projection/number results and no partial durable entity/counter effects. Commit and task-review; selected SQL Server allocator/projection execution remains a Task 9 obligation.

### Task 5: UOM parent locks and active catalog-history compatibility

**Dependencies:** Tasks 2/4.

**Files:** Modify `src/MyWHMS.Web/Modules/MasterData/Services/ProductUnitSnapshots.cs`, `MasterData/Product/RequestHandlers/ProductSaveHandler.cs`, `Inventory/Services/InventoryMasterData.cs` (latter two under Modules); CompanySettingsSaveHandler only if routing the existing contract requires it. Create `tests/postgres/CatalogUnitCases.cs`. Read existing ProductUnitConversion save/delete hooks unchanged as the parent-lock composition.

**Interfaces:** Preserve public Preview/Capture APIs and InventoryMasterData lock/history signatures; consume Task 2 `RequireCatalogStage(IDbConnection)`. `CatalogUnitCases.Run(IServiceProvider,PostgresDatabase,Receipt,CancellationToken): Task` owns PG02-05/06 active-write cases.

- [ ] Add `uom-exact-range`, `capture-factor-edit`, `capture-conversion-delete`, `base-versus-conversion-both-orders`, `unsupported-isolation`, `history-free-meaning-edit` and `running-process-new-stage` cases from the actual masterdata contract intent.
- [ ] Keep Preview nonlocking. PostgreSQL capture locks Product FOR SHARE then conversion FOR SHARE; conversion create/edit/delete and base-unit change first lock Product FOR UPDATE, including absent conversions. Product/company capture uses SHARE and changes UPDATE. Require active ReadCommitted before the PG lock protocol; preserve SQL Server SQL.
- [ ] Replace TOP conversion existence with a provider-specific LIMIT/native Exists under the same parent lock. Preserve factor-one, explicit-base-conversion rejection, BigInteger arithmetic, six-decimal exactness and existing field-change detection.
- [ ] Before any PG false-history answer require the full current stage on the supplied transaction connection. Exercise real BaseUnitMeasureId/Physical/BaseCurrency/BusinessTimeZone updates in valid state and after unknown/later version, later history relation, missing current object or incompatible relation kind, using the already-running fixture host and actual handlers. Failed changes leave entity/counter state unchanged. Task 7 repeats this boundary through a separately started published HTTP process after capabilities are admitted.
- [ ] Run `-CheckSet Uom` with independent connections and observable PostgreSQL lock/barrier facts, both race orders and commit/rollback release. Preserve SQL Server history freeze obligations for Task 9. Commit and task-review.

### Task 6: Warehouse read/write scope and bounded session refresh

**Dependencies:** Tasks 2/3; consumes final BusinessUnitOfWork guard.

**Files:** Modify `src/MyWHMS.Web/Modules/WarehouseSecurity/Services/WarehouseScope.cs`, `src/MyWHMS.Web/Modules/Common/Authentication/SessionContext.cs`; create `tests/postgres/WarehouseScopeCases.cs`. Read `Modules/Membership/Account/AccountPage.Session.cs` and grant/Warehouse handlers as composition authorities.

**Interfaces:** Preserve existing scope APIs and SQL Server ReadableWarehousesSql constant. Add `WarehouseScope.GetReadableWarehousesSql(ISqlDialect): string` for SessionContext. `WarehouseScopeCases.Run(IServiceProvider,PostgresDatabase,Receipt,CancellationToken): Task` owns PG02-07/08 focused persistence/races.

- [ ] Add `scope-none-specific-all-both`, `scope-existing-targets`, `scope-mixed-intent`, `grant-revoke-before-after`, `account-deactivation-held`, `warehouse-delete-held` and `scope-owner-and-isolation` cases using actual WarehouseSaveHandler composition.
- [ ] Dispatch read SQL from native field/connection dialect, bind user Id, quote PostgreSQL identifiers, use boolean AllWarehouses and smallint IsActive=1. Keep current native permission checks, all-target validation and distinct ascending IDs.
- [ ] Require active ReadCommitted; lock existing Warehouse SHARE or UPDATE as appropriate, then active Users SHARE and a deterministic matching grant SHARE on the same transaction. All grant cannot authorize a nonexistent warehouse. No seeded admin grant.
- [ ] Preserve ManageScope-only administrative ScopeWarehouse/ScopeUser lookups, patch merge semantics and operational scoped selection. Preserve SessionStatus's existing `[FromQuery]` and account binding; capability admission of true refresh belongs to Task 7.
- [ ] Run `-CheckSet Scope` with independent connection/barrier evidence for revocation committed first and revocation waiting after authorization; both caller commit/rollback, user deactivation, warehouse deletion and mixed-target denial. Commit and task-review.

### Task 7: Exact catalog capabilities and real native HTTP qualification

**Dependencies:** Tasks 3–6.

**Files:** Modify `src/MyWHMS.Web/Modules/Common/AppServices/{DatabaseCapabilities,DatabaseCapabilityMiddleware,DatabaseCapabilityTexts}.cs`, `Modules/Administration/User/UserDataScript.cs`, `Modules/Common/Dashboard/DashboardIndex.cshtml`, `texts/resources/database-capability.texts.vi-VN.json` under the web project; fixture ProviderCases/HttpCases; create `tests/postgres/CatalogHttpCases.cs`.

**Interfaces:** Replace the provider flag name with `IsRestrictedPostgres` across its real callers; retain restriction at PG02. Code-owned capability header/stage is `PostgresCatalogs`. `CatalogHttpCases.Run(IServiceProvider,PostgresDatabase,Receipt,ApplicationArtifact,string report,CancellationToken): Task` starts the current published process through existing ownership utilities.

- [ ] Add explicit independent permission/controller/action/method/script/parameter expectations from spec §4.3; complete the native HTTP portions of PG02-03/07/08/09/10. No broad namespace/prefix allowlist.
- [ ] Admit the 17 catalog/settings/grant modules' actual pages/actions: normal CRUD/ListExcel where defined, Warehouse Summary, Company Update/Retrieve/List/ListExcel, NumberSequence Retrieve/List/ListExcel, grant CRUD without Excel. Add only MasterData Read/Manage, Settings Read/Manage and Warehouse View/Create/Update/Delete/Export/ManageScope beyond retained foundation permissions.
- [ ] Enumerate exact Form/Columns and the eleven MasterData plus two administrative scope lookup names. Retain native IsAdmin restriction and bounded dashboard landing. Admit one true/false refresh query value; reject empty/malformed/duplicates, with no body/route override.
- [ ] Run actual login/cookies/antiforgery CRUD, lookup, roles/membership/permission/grant/account changes and same-cookie refresh. Add `PG02-06/http-running-process-new-stage`: start the published process in valid PG02, commit an unsupported schema state, then require real Product/CompanySettings meaning-changing HTTP requests to fail unchanged. Preserve native next-request functional-permission semantics without inventing commit-held role freezes.
- [ ] Run `-CheckSet Http`: full catalog native paths and current-stage foundation HTTP/provider/capability assertions. Probe still-unported page/service/script routes before their feature DB work, both dynamic transports and native unmatched 404/405 behavior. Commit and task-review.

### Task 8: Real vi/en browser, distinct lookup selection and XLSX oracle

**Dependencies:** Task 7; reuses its matching current application publication locally.

**Files:** Create `tests/postgres/CatalogBrowserCases.cs`, `CatalogWorkbookOracle.cs`, `Browser/catalog-scope.mjs`; modify fixture Program/CatalogContract, binary-response path in HttpCases, PostgresDatabase synthetic PG02 credentials and adapter browser-input hashing. Reuse `tests/masterdata/Browser/exact-decimal.mjs`, `master-grid-excel.mjs`, existing package lock; add console-error capture to the latter if needed without changing its SQL Server input contract.

**Observed local environment input:** `/usr/bin/chromium` is a broken launcher: `chromium --version` exited 127 because `/usr/lib/chromium/chromium` is absent. `/opt/google/chrome/chrome` and the installed browser test package are absent. The reused scripts explicitly request `channel: 'chrome'`; command lookup does not establish a usable browser. The coordinator may install the actual locked test dependency and required browser in the assigned slot, or retain local browser NOT_VERIFIED and execute the required Browser/Full obligations in Task 9's hosted CI. Keep the scripts' Chrome channel contract; diagnostic subsets remain ineligible for Full. A user laptop installation is not an entry requirement.

**Interfaces:** `CatalogBrowserCases.Run(PostgresDatabase,Receipt,ApplicationArtifact,string report,CancellationToken): Task`; `CatalogWorkbookOracle.Read(byte[] workbook)` returns the independently parsed cell/row representation required by the existing MasterGridExcelMatrix intent. Hash reused/new JS and lock inputs; no second package lock or new browser framework.

- [x] Add `browser-decimal-vi-en`, `browser-accent-distinct-selection`, `browser-scope-refresh` and `workbook-filter-value-scope` cases with explicit required check vectors. PG02's synthetic admin password is a 32-character lowercase GUID, matching the two scripts' actual input contract; PG01 credential behavior remains unchanged.
- [x] Feed the reused scripts PG-owned fixture data. Verify create/edit/reopen exact storage values in vi-VN/en-US, distinct accent-pair IDs/display names in native lookup controls, permitted navigation and same-session scope changes.
- [x] Obtain workbook bytes, parse rows/columns and compare with independently prepared expected data plus a separate DB read. Include native filters/parent filters and Warehouse View+Export/scope denial. A downloaded filename alone does not pass XLSX.
- [x] Require actual browser/Chrome execution, every browser assertion, zero page and runtime errors and [PG02-11-B](../../decisions/PG02-11-B-NATIVE-CONSOLE.md) attribution of every console event. Absent scripts or browser cannot skip to PASS. Preserve redaction, process/download ownership and failure artifacts.
- [x] Run `-CheckSet Browser`, then Full on an available owned qualification target; local execution uses the verified d667 baseline arguments. If the local browser/PG target is unavailable, record local NOT_EXECUTED/NOT_VERIFIED and carry these exact execution obligations to Task 9's actual complete hosted run; do not claim LOCAL_VERIFIED or install laptop PostgreSQL as an entry gate. Full executes the applicable current-stage foundation obligations and PG02-01..11 plus execution PG02-14, with hosted PG02-12/13/composite-14 separate. Commit and task-review the implementation and its explicitly owned execution disposition; final qualification remains with Task 9.

[Task 8 closed on hosted 21fe07a4](../../acceptance/evidence/WHMS-PG-02-TASK8-CLOSEOUT-20261215.md). Browser and Full used the authorized CI path with the separate hosted PG01 rebuild. Local runtime NOT_EXECUTED.

### Task 9: Hosted baseline retrieval, selected SQL Server proof and evidence closeout

**Dependencies:** Tasks 1–8; root's finalized foundation reconciliation and local/remote source mapping.

**Files:** Modify `.github/workflows/whms-postgres.yml`, adapter final integration/README as needed; create `docs/acceptance/evidence/WHMS-PG-02-IMPLEMENTATION.md` and composite/raw manifests; finalize PG02 impact/acceptance, `docs/engineering/WHMS-PG.md`, `WHMS-PG-SOURCE-MAP.md`, roadmap and index. Use the existing requalification JSON contract and suite registry; no new general registry framework.

**Interfaces:** Hosted runner supplies the candidate artifact plus exact baseline source repository/publication to Task 1's adapter. Final receipt joins local and remote source/artifact identities without rewriting either.

- [x] Fix the concrete baseline checkout gap: current Actions checkout omits fetch-depth and only guarantees the requested commit. Use the same pinned checkout action for the candidate at `path: current`, and a second checkout at `path: pg01-source`, `ref: 65cc659bf12c3a7572edf8b119c77ca340890e1e`, `fetch-depth: 1`, `persist-credentials: false`. Both paths stay inside GITHUB_WORKSPACE and are siblings, not nested repositories. Set `defaults.run.working-directory: current`; setup-dotnet reads `current/global.json` and setup-node reads `current/.node-version`. Every candidate git observation runs in current; evidence paths remain absolute under RUNNER_TEMP. BaselineSourceRepository points to the sibling; no local 65cc659 object, full-history fetch or credential-bearing ad hoc git fetch is required.
- [x] Build the hosted baseline once using its own checked-out `scripts/build/Invoke-BuildSmoke.ps1 -Qualification -BuildProfile Default -BaselineRef 65cc659bf12c3a7572edf8b119c77ca340890e1e -ToolchainSourceRef 65cc659bf12c3a7572edf8b119c77ca340890e1e`, with a separate report/publication. Validate exact resolved commit, pins equal to current SDK 10.0.405/runtime 10.0.16, and actual new provenance/DLL/inventory hashes; label it rebuilt baseline. The current adapter verifies BaselineSourceRepository independently; do not override repository discovery in shared build helpers. Build the current Default candidate once and run `-Stage PG02 -CheckSet Full` with both identities. Preserve existing job identities/matrices and PostgreSQL image identity/health safeguards.
- [x] Install the existing locked browser dependencies and actual required browser target in the same job; record versions. Extend always-upload to baseline/current provenance, fixture/logs/browser/XLSX/cleanup results. Coordinate existing fixture/job deadlines from observed workload; no invented performance limit or silent subset fallback.
- [x] Execute the candidate-bound impact JSON through `tests/qualification/Invoke-Requalification.ps1`: both existing SQL runtime OS jobs with lifecycle/fresh/repeat/upgrade/28-ID proof, plus affected `selected-masterdata-current-browser` and `selected-inventory-current` coverage for shared number/UOM/scope/history/UI changes. Keep Windows/LocalDB blockers explicit; PG or Linux runtime cannot replace them. Preserve unaffected evidence only with exact source-delta justification.
- [x] Reconcile PG02-12/13/14, source/fixture/current/baseline/profile/toolchain/manifest identities, exact required rows, errors, skipped/cancelled jobs, migration hashes and resource ownership. Do not infer counts from green job headers. Record technical Name/search distinctions and SQL Server environment observations accurately.
- [x] Commit evidence with actual tested SHAs and review the closing delta. Complete this task's scoped review, then the single whole-branch SDD review. No new publication for documentation-only closeout without an affected obligation. Owner implementation acceptance, main merge, PG03–PG06 completion and production activation remain separate.

The current [composite](../../acceptance/evidence/WHMS-PG-02-COMPOSITE.json) joins the reviewed execution SHA with hosted PG01 and the original local foundation record. The retained runner-level requiredCi status is separate from this join. Historical task checklists above preserve their original working state. The linked evidence governs the recovered implementation.

## Execution entry contract

1. **Foundation closure:** the confirmed 89/89 CI reconciliation and documentation/archive extension `54cee2d1a3287a940ce27be477564489d0ddcbbb` are the entry evidence. Technical entry is satisfied; the extension preserves the record and does not require a new build or Owner acceptance of results.
2. **Artifact identities:** local upgrade consumes the real d667 publication and original hashes; hosted upgrade consumes a newly qualified exact-65cc659 rebuild. Local implementation remains on original history with coordinator-owned remote tree mapping.
3. **Adapter work is real:** Stage/CheckSet, BaselineSourceRepository and the other baseline arguments do not exist yet. Task 1 owns them and their negative/completeness tests; Task 9 supplies a resolvable hosted source checkout. Baseline migrate stays out of process.
4. **Current-stage compatibility:** the foundation case intent remains, but five-version/schema/capability/ordinary-envelope/cleanup facts change. CatalogContract must explicitly map them before any Full claim; 140 is not an immutable expected PG02 total.
5. **Heavy slot:** no restore/build/SQL/browser execution begins before the coordinator grants the slot against the concrete owned paths and artifact reuse decision. There is no current cleanup need and no new Owner business-policy question.
