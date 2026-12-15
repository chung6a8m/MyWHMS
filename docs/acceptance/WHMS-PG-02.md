# WHMS-PG-02 — Catalogs and warehouse scope acceptance

**Status** · [IMPLEMENTED_CANDIDATE / CI_VERIFIED at 40d41f9d](../acceptance/evidence/WHMS-PG-02-IMPLEMENTATION.md). [Task 8 closed](../acceptance/evidence/WHMS-PG-02-TASK8-CLOSEOUT-20261215.md) under [PG02-11-B](../decisions/PG02-11-B-NATIVE-CONSOLE.md). Task 9 reconciled all [23 external rows](../acceptance/evidence/WHMS-PG-02-COMPOSITE.json). Owner accepted and PG-02 is [CLOSED / OWNER_ACCEPTED](evidence/WHMS-PG-02-CLOSEOUT.md) on 2026-12-15 (UTC+07). [Engineering specification](../engineering/WHMS-PG-02.md) · [approved Name decision](../decisions/PG02-STRING-01-CATALOG-NAMES.md) · [impact and evidence boundaries](evidence/WHMS-PG-02-IMPACT.md).

## Independent oracle

[CatalogContract.cs](../../tests/postgres/CatalogContract.cs) is the source-authored oracle for PG02. It declares all required subassertions before candidate behavior executes. Expected values are never generated from discovered migration types, database metadata or candidate query answers. The literal Name vector, source-stage shapes, function properties, columns, indexes, foreign keys, CHECK predicates and seeds are separate from observations.

The seven PostgreSQL IDs are `20141103140000`, `20141111113000`, `20160515072600`, `20161029130000`, `20261105120000`, `20261213010000`, `20261213020000`. The new types are `MyWHMS.Migrations.Postgres.PostgresDB_20261213_0100_MasterData` and `MyWHMS.Migrations.Postgres.PostgresDB_20261213_0200_WarehouseAccess`. SQL Server retains its exact 28-version vector, four-version historical runtime baseline and byte-identical historical migration sources.

The final schema has 25 application tables plus `dbo."VersionInfo"`. The 17 added tables contain 17 non-PK unique definitions, including exactly eight approved expression indexes; 12 immediate validated foreign keys; eight CHECKs; and 17 generated-always integer identities with owned sequences. Only UserWarehouseGrant.UserId cascades on delete. Its UserId/WarehouseId index uses NULLS NOT DISTINCT. No new trigger, history relation or NameKey column is admitted. The five foundation types/IDs and nine-table foundation schema remain independently reproducible at the original PG01 source.

The Name function is exactly `dbo."CatalogNameKey"(input_name text) RETURNS text`, SQL, immutable, strict, parallel safe, without security-definer behavior or function configuration. The algorithm is `NFC(casefold(NFD(TrimWhitespace(s)) COLLATE pg_catalog.pg_unicode_fast))`, with explicit `pg_catalog."C"` comparison and qualified PostgreSQL Unicode 16.0 semantics. The function body and exact 25-code-point outer-whitespace set are frozen in the contract. The eight keys are Warehouse, UnitMeasure, ProductGroup, CustomerGroup, CustomerCategory, VendorGroup, VendorCategory and Tax.

The 53 explicit Name cases cover ASCII and accented case, accent distinctions, Vietnamese NFC, reordered combining marks, all outer trim characters, significant interior/U+200B/U+FEFF text, sharp-s, sigma, folding ligature, dotted/dotless I, fullwidth letters, Greek pre-fold canonical equivalence, empty/whitespace equivalence and literal SQL/search metacharacters. Each stores literal expected keys. Native Contains/StartsWith/LIKE and accent-tolerant lookups are separately named assertions; they are not described as unique-key equality.

Fresh seed checks expect the one foundation admin separately from catalog seeds: CompanySettings first generated Id=1, MyWHMS/VND/0/Asia/Ho_Chi_Minh with all optional columns null; five NumberSequence rows Product/PRD/0, Customer/CST/0, Vendor/VND/0, CustomerContact/CC/0 and VendorContact/VC/0; and the other 15 new tables empty, including grants. Populated upgrade preservation compares explicit snapshots and identity state; it must not reuse a one-admin fresh-seed assertion on the populated database.

## Required case ledger

The executable ledger expands these cases into fixed named subassertions. Its count is calculated from that committed vector, never used as a substitute for exact IDs. Missing, duplicate, failed or unexpected rows fail receipt validation. Unimplemented rows stay missing/incomplete; no success stub is permitted.

| Case | Required evidence | Implementation owner |
|---|---|---|
| PG02-01 | Seven selected/applied IDs/types; full schema/function/index/identity/default/seed oracle; direct unique/FK/CHECK/null/numeric SQLSTATE failures | Task 2 |
| PG02-02 | Actual separate baseline PG01 migration; populated upgrade; preserved foundation metadata/rows/identities/VersionInfo; populated current repeat/start/restart | Task 2 |
| PG02-03 | Native catalog CRUD/joins/nullable contacts; singleton and read-only counters; exact decimal transport/errors; all five numbered saves | Task 4 |
| PG02-04 | Atomic namespace numbers, rollback/downstream failure, missing/exhausted counters, concurrency, ReadCommitted and final native/successor/callback UOW ownership | Task 4 |
| PG02-05 | Exact UOM boundaries/conversion/overflow, base-one/current validation, active UOW/isolation checks and both orders/releases of parent-lock races | Task 5 |
| PG02-06 | Eight admissible source prefixes; pre-migration compatibility failures; active full-stage checks and already-running Product/Company rejection with unchanged values/counters | Tasks 2/5 |
| PG02-07 | No/specific/all/both grants, independent functional permissions, scoped reads/lookups/export/session, existing-cookie role/membership/permission/grant/account revalidation | Tasks 6/7 |
| PG02-08 | Real warehouse writes, creation with all grant, patch merge, FK/cascade behavior, mixed/sorted targets, revocation/account/deletion races and both completions | Task 6 |
| PG02-09 | Fixed key vector, all eight direct/native create/update/self/display cases, concurrent equivalent writes, native exact criteria/search/lookup/pagination | Tasks 2/3/8 |
| PG02-10 | Exact permission/page/controller/action/method/Form/Columns/Lookup policy, restricted admin, both dynamic transports, account/query admission and denied-before-DB behavior | Task 7 |
| PG02-11 | Real vi/en decimal browser round trips, distinct-ID lookup selection/spelling, scoped bootstrap/revalidation/navigation, independent workbook values/scope, zero page and JavaScript errors, complete [PG02-11-B console accounting](../decisions/PG02-11-B-NATIVE-CONSOLE.md) | Task 8 |
| PG02-12 | Actual hosted candidate and verified baseline execution, Full fixture, required browser and retained raw receipts | Task 9, external ledger |
| PG02-13 | Affected SQL Server runtime/business/browser/history obligations with observed environment identities and unchanged historical stream | Task 9, external ledger |
| PG02-14 | Exact source/artifact/profile/toolchain/fixture/lock provenance; closed ledger; original errors/process drains; all owned database/process/scratch cleanup; external composite reconciliation | Tasks 1/2/9; fixture and external parts distinct |

`HostedRequired` contains PG02-12, PG02-13 and the composite portion of PG02-14. Those rows are never automatically satisfied by a local fixture or by a successful hosted fixture alone. The fixture always sets `CompositeQualificationEligible=false`; the coordinator joins real external receipts. Execution environment, evidence reuse, rebuilt baseline, Owner result acceptance and production readiness remain separate.

PG02-13's two business-history rows are explicit and separate from the migration-history rows and PG02-06's valid no-history admission:

| External subassertion | Task 9 native SQL Server evidence required |
|---|---|
| `sqlserver-company-currency-history-freeze` | `HistoricalInventoryContracts.Run/VerifyCurrencyHistory`, actual CompanySettingsSaveHandler/QuantityPosting calls and independent SQL sessions; both lock orders, commit/rollback/retry; `InventoryCurrencyLocked` after first durable posting and after depletion; original operation currencies/ledger retained; direct SQL 547; allowed unchanged currency/display precision saves. The native method's timezone 51051/InventoryTimeZoneLocked and valued-history checks remain included. |
| `sqlserver-product-history-freeze` | `Run/VerifyProductHistory` for both Physical and BaseUnitMeasureId with actual ProductSaveHandler/QuantityPosting calls; both lock orders, rollback/retry and stale-post rejection; `InventoryPhysicalLocked`/`InventoryBaseUnitLocked` for durable and zero-balance history; direct SQL 547; original unit/physical ledger eligibility retained; unchanged historical fields and unrelated Name edits allowed. |

The native source anchor is [HistoricalInventoryContracts.cs](../../tests/inventory-core/Contracts/HistoricalInventoryContracts.cs). `CatalogContract.HostedHistoryEvidence` freezes the Task 9 owner and observation requirements. Actual source/artifact-bound SQL Server receipts are required; a synthetic complete ledger does not satisfy either row. Pure regression removes, fails and duplicates each row through the actual receipt validator and requires rejection.

Every receipt captures its execution identity once. Sanitized failure-child invocation preserves the parent's admitted nonsecret GitHub run ID, attempt, source SHA, repository, workflow and job; real failure/cleanup assertions require the child identity to match. Task 9's actual hosted run must retain that parent/child reconciliation. A local test that constructs a synthetic hosted context remains local contract evidence.

## Closed diagnostic selections

The adapter takes `-Stage PG01|PG02` and `-CheckSet Full|Schema|Names|Catalog|Uom|Scope|Http|Browser`. PG01 admits Full, preserving its historical contract; its separate direct fixture review-fixes mode also remains diagnostic. No arbitrary case-ID or filter argument exists.

| PG02 selection | Exact contract ownership | Baseline required? |
|---|---|---|
| Full | Applicable current-stage foundation plus all fixture PG02-01–11 and fixture PG02-14 | Yes |
| Schema | Foundation provider/migration/schema/seed/preservation observations; PG02-01/02; PG02-06 source-stage checks; focused provenance/cleanup | Yes |
| Names | PG02-09 plus focused provenance/cleanup | No |
| Catalog | PG02-03/04 plus focused provenance/cleanup | No |
| Uom | PG02-05 and PG02-06 active history/write checks plus focused provenance/cleanup | No |
| Scope | PG02-07 persistence/scope observations and PG02-08, plus focused provenance/cleanup | No |
| Http | Current foundation login/permission/HTTP obligations, PG02-07 export/session/existing-cookie checks, PG02-10, focused provenance/cleanup | No |
| Browser | PG02-11 plus focused provenance/cleanup | No |

Every non-Full success is **FOCUSED_PASS**, with `QualificationEligible=false`, exact `RequiredVector` and `CheckedVector`, and the full outstanding vector. Full success means complete fixture obligations in its observed environment. Hosted/composite obligations are still pending until joined. Browser requires 26 and Full requires 591 actual checks. The new console parent replaces only the literal console row. Retain all historical outcomes under their original rule.

## Current-stage foundation mapping

The original 140-row PG01 contract remains historical. Its applicable assertion IDs are mapped explicitly rather than treated as unchanged PG02 facts:

| Foundation fact | Current PG02 expectation |
|---|---|
| Five selected/applied migrations | Seven exact selected/applied types/IDs |
| Foundation-only schema | Full 26-relation application schema, with exact added CHECK/FK/function/index observations |
| Reject all expression indexes | Permit only the eight exact named Name expressions; continue rejecting an unexpected expression index |
| Catalogs denied | Exactly the approved catalog/settings/scope actions/scripts admitted; future capabilities denied before their database work |
| Ordinary Warehouse:View filtered | Ordinary native envelope includes Translation and Warehouse:View; actual warehouse grants remain required |
| Foundation admin envelope | Restricted admin, `IsAdmin=false`, exact 12-key supported permission envelope; no scope bypass |
| PostgresFoundation capability | PostgresCatalogs with the bounded PostgreSQL landing |
| Warehouse refresh unavailable | Absent/single true/false query rules, malformed/duplicate rejection, body/form/route isolation and current-account precedence |
| One owned main database | Exact fresh/upgrade ownership vector for Schema/Full and all-owned cleanup |
| Authentication, typed values, permission races and 44 lifecycle checks | Same intent on current assemblies; Ruling14 completion tracking and original process-drain/primary-error tests retained |

## Artifact, target and resource admission

PG02 Schema/Full additionally require `BaselinePublishDirectory`, `BaselineSourceRepository`, `ExpectedBaselineHead`, `ExpectedBaselineAssemblySha256` and `BaselineToolchainSourceRef`. Current and baseline publications are validated independently with the existing source/build-context/inventory/profile/toolchain helpers. A local baseline source repository may equal the active repository. Any distinct source root must be wholly disjoint. Nested roots, linked paths and source/publication/report/scratch overlaps are rejected before report or scratch creation.

The historical local PG01 run used d66789deb81e1d671e3b895647534d3ed2bb09b4, Default/Release, DLL SHA-256 `87e9a0a6c31794fc6997e84e07fd8d154e768ad76ffc094d143e29adeba3c3fe`, manifest SHA-256 `4e7f3af9cc48576d7b43731db08961bb4d286ba6668ac707134ed5094f237e03`, build key `290925ec685a7b657fb3ebd53a529a342732e471028b5afcf86c675aad70f9a7`, with its original 563-file inventory. The recovered Schema and Full paths, local or hosted, require rebuilding exact source `65cc659bf12c3a7572edf8b119c77ca340890e1e` from its separate bounded checkout and recording newly built hashes. Local d667 is never relabeled as hosted 65cc659.

The fixture references current assemblies only. Every application process receives `ApplicationArtifact(Directory, SourceSha, AssemblySha256, ManifestSha256)`, its own working directory/content root and its own dependency/runtime manifests. Migration uses the native lone `migrate` argument, with content root bound by the artifact working directory. The baseline migration is an actual separate process. Databases are distinct `PostgresDatabase` instances using their existing generated names and successful-create ownership, with environment-only maintenance credentials and numeric-loopback guards.

One original `New-QualificationScratch` ownership object controls current/baseline copies and compilation. Baseline process disposal occurs immediately after upgrade setup; the one temporary baseline copy remains under that token until final guarded cleanup. This bounded overlap avoids introducing an IPC/deletion API. The adapter records actual current/baseline logical bytes and final cleanup; the immutable original baseline is not a cleanup target.

## Task 1 verification boundary

`--contract-probe` compiles against the retained publication and executes pure ledger/path/artifact/child-context tests. It does not construct a database, application host or child application process. It checks actual `Receipt.Validate`, required external-history rows, synthetic focused-receipt ineligibility, source-authored vector structure, exact trim literals, source-root/path overlap rejection, artifact identity mismatch rejection and synthetic local/hosted identity admission. This is fixture-contract verification only. PG02 database deparser observations, real migration/upgrade, native business/HTTP/browser/workbook execution and required CI are NOT_EXECUTED/NOT_VERIFIED until their owners retain actual receipts.

Observed Task 1 fixture-contract result: **119/119, exit 0** at exact source `10e71aee4d56d716c052832374545e3e8ff4b974`, zero compile warnings/errors, with unchanged retained baseline inventory and successful original-token scratch cleanup. [Execution identities, hashes, preserved initial compiler failure and limits](evidence/WHMS-PG-02-IMPACT.md#observed-task-1-execution--2026-12-13-utc). This result does not execute any of the 587 declared Full business/fixture assertions or satisfy hosted/composite qualification.

Task 1 review fix round 1 extends the original pure-only grant for the demonstrated native migration argv defect. Its exact fixture source `86eaf2d2d7addc1a7db74d1cd078f310346715df` passed **143/143 pure checks** and **31/31 local review-fixes assertions**, with zero compile warnings/errors. The retained d667 artifact executed fresh/repeat/rejected-dialect commands, preservation and existing schema/process cleanup regressions. This diagnostic is `FOCUSED_PASS` and remains ineligible for Full qualification. The separate [impact record](evidence/WHMS-PG-02-IMPACT.md#task-1-review-fix-round-1) retains RED, actual final tested source, unchanged baseline inventory, guarded cleanup and execution limits; it does not relabel the original Task 1 result.
