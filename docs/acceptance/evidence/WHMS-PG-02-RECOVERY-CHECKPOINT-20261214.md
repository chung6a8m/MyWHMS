# WHMS-PG-02 recovery checkpoint — 2026-12-14

## Current continuation using new source — 2026-12-14

The bounded recovery search did not recover original `1dcff9fbea5c9feb71595d37a968571da12bd9a6`, its application publication or original raw evidence. The [new recovery record](WHMS-PG-02-REIMPLEMENTATION-20261214.md) and [sanitized search record](WHMS-PG-02-RECOVERY-SEARCH-20261214.json) now govern continuation from authentic remote `0b872b75`. Do not repeat the completed search without a new recovery lead, and do not assign historical source or binary identities to the recreated implementation.

| Recreated task | Actual new implementation/evidence | Current gate |
|---|---|---|
| Task 2 schema/upgrade | `7ea73dd2405c45b43afd5ab1bcbbd647d99b1f19`; [Schema170 evidence](WHMS-PG-02-TASK2-RECOVERY-20261214.md) | Independent review Approved after I1 correction |
| Task 6 scope | `8fcd43c3427c60cc97890202b2b13645d07292f0`; [Scope47 and covering Schema170 evidence](WHMS-PG-02-TASK6-RECOVERY-20261214.md) | Independent review Approved |
| Task 3 names | `07bd6e35e613257b51b6579c6f467803e7fdb77c`; [Names134 evidence](WHMS-PG-02-TASK3-RECOVERY-20261214.md), including native sync/async prechecks | Independent review Approved |
| Task 5 UOM/history | `377d88b92fece18ffeced84fc877f881f01f3e93`; [original Uom53 evidence](WHMS-PG-02-TASK5-RECOVERY-20261214.md) with all 12 non-equivalent adapter numeric projections enumerated | Original focused execution passed; independent review Approved with explicit numeric evidence limitation |
| Task 4 catalog/numbering | `a12ef49ea401abf01e59094a66262899202c2307`; [Catalog71 evidence](WHMS-PG-02-TASK4-RECOVERY-20261214.md), followed by the wording-only `a0750d2f37c1b329d53076e6e0143aa3dd3955e6` correction | Independent review Approved; original tested SHA retained |
| Task 7 native HTTP | Fixed BASE `66c2a96377ac9893a6124f8f19e7eb83986713c9`; capability RED at fixture `11325bb7`, qualified capability application `844a19db`, and actual warmed-role rename RED at fixture `6717484f`; [new recovery record and immutable attempts](WHMS-PG-02-TASK7-RECOVERY-20261214.md) | New qualified application `93036173`; complete Http128 / 301 children / 1,546 observations at fixture `639a8c6e` passed; formal independent review pending, Task7 not complete |
| Tasks 8/9 | Browser, complete Full, hosted and selected SQL proof | Pending actual implementation/execution |

The Task3 original documentary archive and technical clarifications are published at `e57e0dee3dbb3f67cc2552d36c152f85d62723f6`; its application/fixture test identity remains `07bd6e35`, not that documentation SHA. Read the actual current branch and the linked task records before continuing. The ordered recovery sequence remains Task2 → Task6 → Task3 → Task5 → Task4 → Task7 → Tasks8/9. Tasks2/6/3/5/4 now have independent approval within their documented scopes. Task4 retained its actual failing predecessor run and the new Catalog71 result at `a12ef49`; its later correction changes one expected-label string only and does not create a new execution. Task7 begins from the documentary checkpoint `66c2a963`, using the retained Task4 application for the first capability-denial regression. The exact65 baseline was genuinely rebuilt with its own new hashes; all focused results remain ineligible for Full/composite qualification.

**Task 7 and PG-02 remain incomplete.** The historical handoff below is preserved as history; it cannot qualify the newly recreated source. No main merge, Owner result acceptance or production activation is implied.

## Historical status and purpose

**SOURCE_SYNC_BLOCKED / HISTORICAL_LOCAL_RESULTS_NOT_CURRENTLY_RETRIEVABLE.**

The Owner requested a push to `v2` before moving to another session. At that point, the reopened execution environment no longer exposed the previous checkout or runtime evidence directory. This document preserves the last known state and the recovery boundary. It does not contain the missing implementation, replace its raw evidence, close Task 7, or qualify PG-02.

Fresh observations on 2026-12-14:

- The expected working directory `/workspace/scratch/10409cdfdd6e` exists, but its previous `MyWHMS` checkout and `runtime` tree are absent.
- GitHub `refs/heads/v2` was still `cb1ed716a1696404f8538e7347e7e4e25265412e` before this documentation commit.
- GitHub's Git commit-object endpoint returned HTTP 404 for the last reported local commit `1dcff9fbea5c9feb71595d37a968571da12bd9a6`.
- Read-only exact-object checks, with lazy fetching and network protocols disabled, found neither `1dcff9fbea5c9feb71595d37a968571da12bd9a6` nor `d6a509039d4e16597540596c493da724cc858f7c` in 32 accessible checkout/worktree roots. The alternate MyWHMS checkout at `/workspace/scratch/a0d4caa77026/MyWHMS` has HEAD `7ec20104688f2097acba60596df2a11bd8f3bc8c` and does not contain those commits. Bounded filename searches of accessible workspace, temporary and home locations found no PG-02 source, review package or task-related bundle.
- These observations establish that this session cannot push the missing source. They do not establish permanent deletion from every possible storage location.

The earlier source and runtime results below come from the preceding session's recorded handoff. Their original bytes cannot be re-read in the current environment. Keep that limitation explicit. No new test, build, migration, cleanup, or production operation was run for this document.

## Authorization and settled policy

The Owner authorized the complete PostgreSQL CI-first PG-00 through PG-06 roadmap on `v2`, and separately requested synchronization before switching sessions. Main merge, implementation acceptance and production activation remain separate.

PG02-STRING-01 is settled: catalog-name uniqueness is case-insensitive, accent-sensitive, Unicode NFC-equivalent, and ignores outer whitespace; preserve display spelling after native input trimming. It applies to Warehouse, UnitMeasure, ProductGroup, CustomerGroup, CustomerCategory, VendorGroup, VendorCategory and Tax. Do not ask this business-policy question again.

The corresponding PostgreSQL key contract is `NFC(casefold(NFD(TrimWhitespace(s)) COLLATE pg_catalog.pg_unicode_fast))`, compared under explicit `pg_catalog."C"`. Keep the approved whitespace set and PostgreSQL Unicode semantics from the engineering contract. SQL Server retains its existing behavior.

Authoritative repository documents already available at the remote checkpoint:

- [Owner PostgreSQL decision](../../decisions/PG-01-POSTGRESQL-CI-FIRST.md)
- [Name decision](../../decisions/PG02-STRING-01-CATALOG-NAMES.md)
- [PostgreSQL engineering contract](../../engineering/WHMS-PG.md)
- [PG-02 engineering contract](../../engineering/WHMS-PG-02.md)
- [PG-02 implementation plan](../../superpowers/plans/2026-12-13-whms-pg02-catalogs.md)
- [PostgreSQL roadmap](../../roadmap/WHMS-PG-ROADMAP.md)

Some later local plan corrections described below were not published. Do not assume the remote plan already contains them.

## Source and artifact identities from the previous session

| Item | Historical identity |
|---|---|
| Last local `v2` HEAD | `1dcff9fbea5c9feb71595d37a968571da12bd9a6` |
| Qualified application used by final HTTP run | `d6a509039d4e16597540596c493da724cc858f7c` |
| Task 7 original review BASE | `4e04f3c0073483dcd787ee1e1ab5905b8119dad2` |
| Task 7 prepared review range | `4e04f3c..1dcff9f`, nine commits, 195,864-byte package; formal review not performed |
| Last published source checkpoint | `cb1ed716a1696404f8538e7347e7e4e25265412e` |
| Historical local commit tree-equivalent to that remote checkpoint | `c8d876dc8754a2fc6a9a3cc248081c2f9c386843` |
| Last qualified current DLL SHA-256 | `8697c099fecd2961914670617e3f4686a22cb80cd9810476ed9906f3ffdb2d11` |
| Last current publish-provenance SHA-256 | `e74290e29a79dd9c99f579a32900093d84b6add15cdf6c9c8bc7c9854f0ce5fb` |
| Last current effective build key | `f264b3915ef24a6fdca989dab5f24939b56fe786909d9ebf5fabf1d32ba3abd2` |

The previous current publication path was `runtime/pg02-publications/q6cbdec9cea4e/build-3/published`, relative to the previous working directory. It used the existing Default/Release qualification workflow. Do not fabricate this artifact or assign its hashes to a rebuild.

The original PG-01 local baseline was source `d66789deb81e1d671e3b895647534d3ed2bb09b4`; the hosted baseline source remains `65cc659bf12c3a7572edf8b119c77ca340890e1e`. They are distinct identities. The repository's existing PG-01 evidence is unaffected by this checkpoint.

## Historical implementation state

The previous session reported:

1. Two new PostgreSQL migrations, quoted `dbo` identifiers, seven-version PG-02 schema, independent direct-schema and genuine PG-01 upgrade checks. Historical SQL Server migration source was preserved.
2. PostgreSQL warehouse-scope and session queries, current account/grant/warehouse locking, actual ReadCommitted checks and immutable active-UOW ownership.
3. Exact-name database constraints, native uniqueness prechecks, eight native list integrations and precise decimal Row projections; broader lookup/search semantics remained separate.
4. Product UOM capture/edit locks and current-stage history guards.
5. Transactional PostgreSQL UPDATE/RETURNING numbering, rollback and concurrency checks through native catalog handlers.
6. Explicit `PostgresCatalogs` capability admission, native HTTP cases, actual raw response capture and one shared independent XLSX parser.
7. A discovered common role-name cache defect fixed by the standard `Cache.InvalidateOnCommit(UnitOfWork, UserRoleRow.Fields)` addition to RoleSaveHandler. SQL Server regression execution remains required.
8. A fixture-only correction for native non-bare criteria: HTTP 400 / InvalidCriteriaField with Arguments omitted. Unknown fields and nonfilterable Tax fields retain their distinct native Arguments.

The recorded focused results were:

| Group | Historical result | Historical tested source / boundary |
|---|---:|---|
| Schema | 170/170 | application `d83fa4e9124a7f3efe831cd51d38656acf1bcc92` |
| Scope | 47/47 | application `51463bf4876417d9df605aa90310b487eff68399`; task HEAD `0fc9f510acdecc0abbea578c0d81bdc1a885e012` |
| Names | 134/134 | final application/fixture `89ed955942912b48b79c3a1cfab214f012712334` |
| UOM | 53/53 | application `0ab8bb8ad65928bee8dd815668aa6c2c97b51769`; fixture `ffc9fd2f578dc1dee0aa97c79698c8ef110042bd` |
| Catalog CRUD/numbering | 71/71 | application/fixture `3a3fa6e57b681385e8005f658e4be196651e2eb5` |
| HTTP green-4 | 128/128, 345/345 children | application `d6a5090`; fixture `1dcff9f` |
| Final affected pure contract probe | 204/204 | fixture `1dcff9f`, admitted `d6a5090` publication |

These are separate executions at separate source identities. Do not sum them into Full qualification or relabel them as execution of the documentation commit. Tasks 2–6 were reported as independently reviewed and approved; their local review files are currently unavailable. Task 7 has not passed its independent review gate.

### Last HTTP/raw evidence identifiers

- Original `runtime/pg02-task7/green-4/fixture.json` SHA-256: `b62a411984162ef2c3e51fecd69c5ad37bd10289e4d4e93e62b2598b796e3600`.
- Adapter `runtime/pg02-task7/green-4/postgres-smoke.json` SHA-256: `65a986a709570b2c271f13294973acb257a6fc5663561ec813ea9febf232802c`.
- Reported status: FOCUSED_PASS; Full591 outstanding463; external obligations23; both qualification-eligibility flags false.
- Fixed HTTP child counts: CRUD174, live-stage5, scope39 and Names127.
- The interrupted independent audit reported exact 128/345 membership, zero numeric value/type mismatches across10,739 numeric leaves, and96 date-string projections requiring final exact instant-equivalence reconciliation. No completed audit report is claimed.
- Final pure probe fixture DLL hash: `593a08e1734b2fe2980b542c05df65054f8a6bb39b560327753f72603c458c5e`; twenty copied input hashes were recorded. The original probe count was204.

### Task 7 failures and their disposition

Preserve original attempts if they can be recovered; do not rewrite them as passes.

- Meaningful initial HTTP RED: the previous foundation-stage artifact denied UnitMeasure/List with503/CapabilityUnavailable.
- Build1 produced output but failed the unchanged generated-file drift gate. Its actual generated changed bytes were not retained after native scratch cleanup; the later inferred projection was explicitly reconstructed. The matching generated DatabaseCapabilityTexts.ts property rename retained its native BOM/no-final-newline convention. Build2 later passed actual generator/source/lock parity.
- One build2 command was rejected before build due to an incorrect full SHA; the corrected invocation used a separate command record.
- HTTP green1 had an incorrect fixture expectation that a referenced Role could be deleted. Native RelatedRecordExist was retained; cleanup removed dependencies before deletion.
- HTTP green2 exposed the actual role-name cache defect. Commit `349551d64a290139f750ec323d763690b66d1d73` added the missing on-commit user-role cache invalidation and stronger same-cookie state checks.
- Commit `d6a509039d4e16597540596c493da724cc858f7c` also preserved primary fixture errors while appending cleanup failures separately.
- HTTP green3 passed the role regression but failed the non-bare Arguments oracle. Fixture commit `1dcff9fbea5c9feb71595d37a968571da12bd9a6` corrected only that expectation and its affected pure assertion; the qualified application was reused.
- HTTP green4 passed the complete focused HTTP contract. This does not close Browser, Full or SQL regression gates.

At interruption, neither `.superpowers/sdd/2026-12-13-whms-pg02-catalogs/task-7-report.md` nor `runtime/pg02-task7/evidence-manifest.json` had been written/frozen. No final reconciliation artifact existed.

The last implementer handoff said q40 and qb6 predecessor publications had not been retired; their complete inventories and build records had been preserved. Only resolved failed-build slot qd200 had been retired through its original owned helper. Current q6c and protected d667 were retained at that time. These are historical observations, not confirmation that these directories exist now. Never recreate ownership markers or run cleanup against guessed paths.

## Accepted remaining PG-02 work

### Restore and close Task 7 first

Recover the original checkout, a complete Git bundle, or source archive plus original receipts. Confirm the actual Git object and full history before claiming source synchronization. If the original data cannot be recovered, reimplementation must use a new source identity and fresh affected evidence; remembered results cannot qualify recreated code.

If recovered, finish exact raw/adapter reconciliation, final input/output inventories and the Task 7 report/manifest. Independently review the entire original `4e04f3c..1dcff9f` range, not only its last fixture correction. Preserve failed attempts and their explanations. Do not rerun successful unchanged checks solely to recreate missing documentation when their originals are available.

### Task 8: browser and Full composition

The accepted local correction added exactly four HTTP top-level rows, selected only by Http/Full:

- `PG02-03/http-native-crud`
- `PG02-06/http-running-process-new-stage`
- `PG02-08/http-native-scope-writes`
- `PG02-09/http-exact-name`

The resulting required counts are Schema170, Names134, Catalog71, Uom53, Scope47, Http128, Browser26 and Full591. Mandatory children do not add top-level rows.

Full must use one invocation/receipt/current fixture/current application copy and these exact ordered parent purposes: fresh, upgrade, scope, names, uom, catalog, http, browser. Preserve existing Schema fresh/upgrade ownership; then execute isolated database phases sequentially, disposing each host/process and cleaning its owned resources before advancing. Execute the six actual typed-value checks on the new Scope database before Scope. Keep residual foundation failure/cleanup cases and each harness/finalizer row exactly once, with real semantic predicates and exact ownership reconciliation.

Consume the reviewed assertion-free authentication setup, raw HTTP bytes, native HTTP entry and single CatalogWorkbookOracle parser. Reuse the existing locked browser scripts/dependencies. Actual browser checks must cover vi/en decimal values, accent-distinct lookup IDs/display names, same-session scope changes and independent workbook contents.

The previous local Chrome launcher was broken/required Chrome absent. The accepted CI-first route permits Task8 implementation plus actual affected pure proof with local Browser/Full explicitly NOT_EXECUTED/NOT_VERIFIED, followed by mandatory real hosted execution in Task9. No passing skip or synthetic Full business receipt is permitted.

### Task 9: actual hosted and SQL proof

- Build the genuine hosted PG-01 baseline from a separate exact-`65cc659` sibling checkout with its own provenance; keep current source/artifact identity distinct.
- Execute the complete PG-02 Full591 contract and real Chrome/browser/workbook obligations in CI. Preserve existing runtime and vendor matrices.
- Execute both existing SQL runtime OS gates and the existing selected-masterdata-current-browser / selected-inventory-current selections with proper candidate/baseline ancestry.
- Extend `tests/masterdata/Http/WarehouseSecurityMatrix.cs` RunNativeRoleLifecycle /01R-SEC-01 for the shared RoleSaveHandler change: warm role-derived access, native rename/retrieve, exact unchanged permission/membership bindings, same-cookie scoped List and durable Update. Preserve separate revocation/restoration and native dependency-cleared cleanup. Freeze expected assertions before execution.
- Make SHA-bound original fixture.json bytes authoritative for exact numeric evidence. Use decimal/arbitrary-precision parsing; explicitly record each allowed projection difference. The earlier twelve numeric differences applied only to the identified Task2/Task5 pairs, never as a blanket allowance for new pairs.
- Retain the known nonfatal npm unreviewed-script warning as a disclosed Minor; no dependency/lock/script-approval change was accepted for it.
- Reconcile actual raw artifacts, source mapping, required rows, cleanup and all jobs. Finish scoped and whole-branch review. Owner acceptance and production activation remain separate.

PG-03 through PG-06 had only scratch preparation, not implementation or verification. Purchasing follows the transaction/core qualification stage.

## Original next-session entry (historical)

Start by reading this checkpoint and current `v2`, then attempt recovery of the original `1dcff9f` checkout/bundle/evidence. The original directory path and SHA alone are not a recoverable code backup. Do not claim that this documentation commit has synchronized the missing source, that historical raw files were revalidated, or that PG-02 is CI-qualified.

This documentation-only checkpoint preserves existing remote source and evidence unchanged. No main merge, acceptance closeout or runtime activation is performed.
