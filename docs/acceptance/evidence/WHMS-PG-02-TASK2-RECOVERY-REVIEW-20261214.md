# Task 2 scoped review

**Verdict: Needs fixes.** One Important defect remains in production schema admission. The retained closed Schema run is a valid **FOCUSED_PASS (170/170)** for its declared vector, but that vector does not exercise the incompatible index expression described below. Task 7 and PG-02 remain open.

## Review identity and method

- Repository: `/workspace/scratch/792eb3f6bb98/MyWHMS`, existing `v2` history.
- Immutable reviewed range: `5828bca7dfe59c6ce4bd3856964815932cf8a3f1..6e9fd681f648964bb255979f2368da276a43ac11`.
- Reviewed the supplied `task-2-brief.md`, `task-2-report.md`, and complete `review-5828bca..6e9fd68.diff` under `.superpowers/sdd/2026-12-13-whms-pg02-catalogs/`.
- The range changes exactly six source/fixture files. Later coordinator documentation/archive commits are outside this review.
- Read the diff once. Tool truncation hid two portions of the new fixture; focused recovery reads covered only those missing portions: the remainder of `Run`, `SchemaAndSeeds`, and the middle of `MigrationStageRejections`. No changed source file was reread wholesale.
- Outside-diff reads were limited to named risks: specification §3 for the required strictness of object admission; retained final/failed receipts for provenance, result and cleanup truth; and Git tree/blob identities to check historical migration and independent-oracle preservation.
- No builds, suites, database commands, application processes or browser runs were launched. A small, read-only source-level reproduction of the expression string transformation checked the concrete comparison collision in finding I1. It did not execute PostgreSQL or the application guard. No repository, index or HEAD mutation was made. This report is the only review artifact written.

## Spec Compliance

**Needs fixes for the exact source/current-stage admission requirement.** The implementation otherwise satisfies the inspected Task 2 scope and the recovery rulings:

| Requirement | Assessment |
|---|---|
| Two forward PostgreSQL migrations, prescribed IDs, unchanged foundation and DefaultDB history | Satisfied by the scoped source diff. Only `20261213010000` and `20261213020000` are added. The DefaultDB tree hash is identical at both endpoints: `d6b19ae4e774507d45ff42e23ef34c48fa9e624a`. |
| Eight specified canonical Name indexes, exact whitespace set, Unicode 16 / PostgreSQL 18.7, full folding and explicit C comparison | The new DDL implements the required algorithm and scope. It retains text results without a 120-character key truncation and does not introduce a nonblank Name CHECK. |
| 17 tables, 17 non-PK uniques, 12 FKs, eight checks, one function, identities and prescribed seeds | The DDL matches the task/specification shapes. Retained independent schema and direct SQL checks passed. CompanySettings is inserted as the first generated row; no warehouse grants or future history/counter structures are seeded. |
| Explicit prefixes 0–7, no missing-VersionInfo shortcut, relation-kind/shadow rejection, full-stage checks | Substantially implemented, but I1 permits a semantically different Name index to be admitted as the reviewed expression. This is a blocking gap in the exact object contract. |
| Native pre/post migration integration and named rejection | Present in `DataMigrations`. PostgreSQL admission occurs before runner construction/MigrateUp, with complete-stage validation afterward. The final real command rejection preserves `PostgresSchemaIncompatible`. SQL Server does not enter the PostgreSQL validator. |
| Authentic independent baseline and preservation proof | The actual rebuilt exact `65cc659bf12c3a7572edf8b119c77ca340890e1e` publication is separately identified and executed. No unavailable d667 artifact or historical hash is substituted. |
| Closed focused evidence, owned lifetimes and cleanup | Satisfied for the retained final Schema execution. Focused and composite qualification flags remain false. This does not qualify Full, hosted execution, Task 7 or PG-02. |

## Strengths

1. **Database-owned enforcement is precise in the migrations.** The canonical function uses pre-fold NFD, `casefold` under `pg_catalog.pg_unicode_fast`, post-fold NFC, the explicit whitespace vector and C comparison on exactly the eight approved expression indexes. UTF8/server/Unicode/collation/driver preflight is performed before each new migration mutates schema. Native identity generation, FK actions, numeric storage bounds and grant NULL semantics are preserved.

2. **The production guard reads its supplied connection each time.** There is no cached startup boolean or catch-and-return-no-history path. Prefixes are explicit, later/gapped/duplicate IDs fail, and the relation census includes ordinary, partitioned, foreign, view and materialized relations across dbo/public. CHECK predicates now preserve their actual grouping through verbatim pinned-server deparse comparison.

3. **Expectations remain independent of implementation.** `CatalogContract.cs` and `FoundationContract.cs` have identical blobs at both range endpoints (`02fcfc572970a978708e49dce4ed007333476d29` and `b8606eb0ef40f8ae2b55b7182b1d7896b081d0b0`). The fixture consumes those preexisting contracts, constructs independent source stages, and asks PostgreSQL to parse independent function/CHECK literals rather than deriving expected definitions from candidate output.

4. **The SQL tests establish behavior, including failures.** The new fixture checks 8×53 direct Name vectors, self-edits and retained display spelling, distinct accent-sensitive values, INSERT and UPDATE races with observed blocking PIDs, named SQLSTATE/constraint failures, all/specific grants, user cascade, nullability and numeric boundaries. Savepoints or owned transactions recover expected failed statements before the next assertion.

5. **Upgrade and repeated-start preservation are meaningful.** Separate current/baseline processes and publications operate on the separately owned upgrade database. High foundation identity sentinels, row/schema/identity snapshots and old VersionInfo descriptions/times are compared. The unsupported-source command is checked before either pending migration can apply and now also compares foundation row/identity state.

6. **Lifetime fixes are appropriately narrow.** The nested upgrade owner is cleaned in its own `finally` (`CatalogSchemaCases.cs:519`), consistent with the coordinator's R7 ruling. Program reconciles required receipt purposes and actual outer owners without pretending one lexical list contains every owner. `CompleteHarness` now clones retained manifest JsonElements (`CatalogSchemaCases.cs:816`) before their JsonDocuments are disposed.

7. **Failed evidence has remained honest.** The initial missing-migration failure, observer prerequisite failure, CLI named-error failure, changed-CHECK-grouping failure, and final-save crash remain failed or RUNNING at their original source identities. The pure probe remains attached to `eecff3b`, rather than being relabeled as final-HEAD execution.

## Findings

### Critical

None established in this scoped review.

### Important

#### I1 — Schema admission erases semantic casts from Name index expressions

**Locations:** `src/MyWHMS.Web/Modules/Common/AppServices/PostgresSchemaContract.cs:162`, `:232`, `:251`–`:253`. The independent stage rejection additions belong near `tests/postgres/CatalogSchemaCases.cs:695`.

`ValidateIndexes` passes both the approved expression and observed PostgreSQL expression through `CanonicalSql`. That helper removes all parentheses and then globally removes `::numeric` and `::text`. These are not necessarily redundant casts. Consequently these distinct expressions produce exactly the same comparison string:

```sql
-- Approved
 dbo."CatalogNameKey"(("Name")::text)

-- Different behavior, accepted by the same string comparison
 dbo."CatalogNameKey"((("Name")::numeric)::text)
```

Both normalize to:

```text
dbo."CatalogNameKey""Name"
```

The source-level reproduction returned equality for these two strings. The approved form also matches the retained `PG02-01/expression-index/Warehouse` observation, so this is not a guessed alternate approved shape.

On an empty named table, replacing its unique expression index with the numeric-roundtrip form can retain every other index property that this guard inspects: table/name, one ascending expression key, uniqueness, explicit C collation, null semantics, validity/readiness, no predicate/includes, and immediacy. The canonical function itself remains unchanged, so its direct semantic probes do not detect the altered index argument. Prefix 6 or 7 therefore has a path to passing admission with a different Name expression.

**Practical impact:** ordinary names such as `EA` cannot be converted to numeric, while distinct permitted text spellings such as `01` and `1` can collapse to the same index key. The validator can certify an incompatible catalog schema and allow migration/startup/current-stage work to continue. This violates the requirement to admit only the reviewed exact Name expression and object state. The migration DDL is correct; the compatibility validator is too permissive.

**Requested fix:** compare the exact qualified PostgreSQL 18.7 expression shape, permitting only explicitly demonstrated nonsemantic qualification/deparse differences. Preserve cast type, cast position and grouping; do not use the generic cast/parenthesis-stripping normalizer for index admission. Review the remaining use of this helper under the same principle without broadening accepted expressions.

**Required regression:** independently replace one of the eight approved Name indexes with a numeric/text roundtrip expression in an owned rollback-scoped test. Demonstrate the changed behavior with a text name or distinct numeric spellings, then require both production guard entries to throw the named compatibility error, leave the altered source state unchanged, and restore the original stage on rollback. Establish the actual RED before the correction and retain the final result under the coordinator's existing heavy-slot/provenance procedure. This can be a child mutation of the existing `missing-prefix-object` case; it does not require weakening or replacing the closed 170-row top-level vector.

**Verification limit:** no PostgreSQL mutation was run during this review. The comparison collision and missing discriminating metadata are established directly from the code and a small read-only transformation reproduction. The proposed real-SQL regression is the remaining confirmation step for the fix.

### Minor

None requiring action. The review is not blocked on formatting or stylistic preferences.

## Retained evidence independently checked

The final evidence directory is `/workspace/scratch/792eb3f6bb98/runtime/pg02-focused/task2-schema-green2`.

| Evidence | SHA-256 / observation |
|---|---|
| `fixture.json` | `38e6fec09fef0f7505f1402d698d1921586f006ab51c1bda0747dc4ef6fa6289` |
| `postgres-smoke.json` | `443911bab5274df5ebcc11956f5c365fb3120ef487abf83d7cf1e95593999c82` |
| `artifact-plan.json` | `424d04aaf2a2a1f9131ecbe9fe9e1d4d5d5bdc4292a0ba81463e9f1eef61c2d4` |
| Loaded fixture assembly identity | `3a59e9c1cef627337e8a50cabe195848b965937deb86bea40bb4bd8cdd7dcb53` retained in the adapter |
| Application / fixture source | `580ac6c58c2a5dea2bbbdde925de3674fcc1a6cb` / `6e9fd681f648964bb255979f2368da276a43ac11` |
| Application DLL / manifest | `ff2983f8d145c7f6fbfa2f895460062184e5d29d8af5f363885c5b5a1ca1021c` / `1990233a5e11eba51cee23a690ccb308dfa0119d3e6401a4c5d0669adac7f4bc` |
| Baseline source | Exact `65cc659bf12c3a7572edf8b119c77ca340890e1e`, with its own rebuilt DLL/manifest identities |
| Closed result | Raw and adapter FOCUSED_PASS; compile exit 0; fixture exit 0; 170 distinct successful assertions; declared and checked identity sets equal; no primary/completeness/cleanup/adapter errors |
| Qualification boundary | `qualificationEligible=false`, `compositeQualificationEligible=false`, 417 outstanding Full identities |
| Cleanup | Both fresh/upgrade owners Created/CleanupAttempted/Removed; seven processes exited with drained streams and no cleanup failure; no undrained logs; adapter scratch `REMOVED` |

The baseline migrate is the only process using exact65. The rejected candidate command exits 1 as expected; start/restart exit 137 with `StoppedByFixture=true`, so those are not mislabeled successful migration commands. The final preflight observation contains the named error, identical before/after stage fingerprints and foundation snapshots, and exactly the five foundation versions. The final changed-grouping observation has named errors from both guard methods, unchanged source fingerprints and successful rollback restoration.

I also read and rehashed the retained initial RED and the observer/named-error/grouping/save-failure raw receipts. They retain FAIL, or RUNNING for the serialization crash, rather than PASS. The pure-probe receipt remains `PURE_CONTRACT_PROBE_PASS` at `eecff3b1945af3239929cd5296a2ebabc6aef6e9`, hash `9fa4b150002310919d97ec372f254094724111ead56079f34329623a194f1aea`. No new pure-probe run is claimed. The coordinator's separate decimal-preserving raw/adapter reconciliation was not repeated during review.

## Cannot-verify limits and gate boundaries

- I1's real-SQL RED and corrected execution have not happened in this review. The existing successful vector does not contain this cast mutation and cannot close it.
- No fresh suite, build, SQL runtime, browser, Full or hosted execution was performed by the reviewer. The evidence above is retained execution evidence whose relevant identities and content were inspected.
- The unavailable original d667 publication and original unrecovered `1dcff9f` source are not treated as recovered or executed. The authentic rebuilt exact65 baseline is assessed under the supplied recovery ruling.
- The coordinator reported that the still-PG01 hosted workflow at source6e9fd681 fails its five-versus-seven selection contract before database work. That Task 9 workflow migration remains outside this Task 2 source review; this report does not independently certify its downloaded artifact or turn it into PG02 CI evidence.
- Native catalog/list/HTTP behavior, history-free handler wiring and already-running-process tests, scope/UOM/numbering services, browser/XLSX, hosted matrices, Owner acceptance and production readiness are later, separate gates. No capability expansion in Task 7 or overall PG-02 completion is inferred from Task 2's Schema evidence.

## Task quality

**Needs fixes.** The implementation and evidence show strong scope control, independent oracles, real database behavior and disciplined ownership. Close I1 with a narrow production correction and independently retained regression before approving this Task 2 gate. Preserve the current FOCUSED_PASS as evidence for its actual source and vector, together with all original failed attempts.
