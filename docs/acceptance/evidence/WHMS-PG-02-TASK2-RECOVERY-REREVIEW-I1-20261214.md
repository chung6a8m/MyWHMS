# Task 2 re-review — I1, round 1

**Verdict: Approved. I1 is closed at `7ea73dd2405c45b43afd5ab1bcbbd647d99b1f19`.** The confirmed incompatible-index admission defect is corrected, the retained real RED demonstrates the original failure, and the corrected covering Schema run passes its unchanged closed 170-row contract. No new Critical or Important issue was established in this fix.

**Spec Compliance: Approved for this Task 2 correction. Task quality: Approved.** Together with the original scoped review, this closes the Task 2 source-review blocker. Task 7 and overall PG-02 remain open; Full, hosted, browser, Owner acceptance and production readiness are separate gates.

## Scope and method

- Fix range: `6e9fd681f648964bb255979f2368da276a43ac11..7ea73dd2405c45b43afd5ab1bcbbd647d99b1f19`.
- Read the source and fixture hunks of `.superpowers/sdd/2026-12-13-whms-pg02-catalogs/review-6e9fd68..7ea73dd.diff` once. Coordinator documentation/archive changes in that package were treated as context, not as new source-review scope.
- Read the I1 section of the updated implementer report and verified its SHA-256: `f32e9854268a98ac30bd764fb869fb2edea526a4d57586a8efeae3aa6b940d7f`.
- Reused the original review context rather than repeating the full Task 2 review. A focused source lookup checked every remaining `CanonicalSql` call site and the relevant semantic-probe/error-conversion lines because I1 involved a shared helper.
- Independently read and rehashed the retained I1 prerequisite failure, intended RED and corrected GREEN raw/adapter/plan receipts.
- No builds, suites, database commands or application processes were run. No repository, index or HEAD mutation was made. This report is the only new artifact written by this re-review.

## Final disposition of I1

### Production correction is narrow and sufficient

`src/MyWHMS.Web/Modules/Common/AppServices/PostgresSchemaContract.cs:157`–`:165`, in `ValidateIndexes`, now compares the complete approved expression literally. It accepts only the known qualified expression and its complete known unqualified PostgreSQL 18.7 deparse form:

```sql
dbo."CatalogNameKey"(("Name")::text)
"CatalogNameKey"(("Name")::text)
```

The unqualified literal alone is mapped to the qualified constant. Every other observed expression remains unchanged before comparison. Numeric casts, additional casts in different positions, parentheses and other qualification therefore remain discriminating. The fix removes index admission from the generic normalizer without widening the allowlist or changing migration DDL, the independent observer, capability scope or the expected schema.

The originally reported numeric-roundtrip expression no longer compares equal to the approved expression. Retained real SQL confirms that both production guard entry points reject it with `PostgresSchemaIncompatible: Application index definitions are incompatible.`

### Every affected normalizer use was considered

After the correction, `CanonicalSql` has one caller: the closed function-body comparison in `ValidateFunction` at `PostgresSchemaContract.cs:215`; its definition is at `:234`. The index comparison no longer calls it. CHECK comparison had already been changed to the exact pinned PostgreSQL predicate output in the originally reviewed source.

For the **specific numeric-roundtrip mutation behind I1**, applying that mutation to the canonical function's text pipeline would affect the function itself. The mandatory direct ordinary-name probes immediately following the body comparison include `EA` at `:218`. A numeric conversion in that pipeline cannot successfully process that ordinary-name input. The resulting database exception is converted to the named compatibility rejection at `:84`. The original index defect bypassed this protection because the canonical function remained correct while its index argument changed.

This is a bounded source assessment of the reported cast defect, not a claim of newly executed function-mutation testing or a proof that the helper is a general SQL-equivalence algorithm. No additional concrete admitted function-body defect was established within this named risk. Leaving that otherwise unchanged caller in place does not leave the confirmed I1 index path open.

### The regression proves changed behavior independently

The added `name-index-numeric-cast` child in `tests/postgres/CatalogSchemaCases.cs`, under the existing `PG02-06/missing-prefix-object` assertion, independently constructs a complete seven-version stage in an owned rollback scope. It first proves that the approved index accepts `Each`, `01` and `1` as three stored names. It then reconstructs the independent stage before building the altered index, so recently deleted tuples do not interfere with index construction.

Under the altered expression it observes:

- `Each` fails with SQLSTATE `22P02`.
- `01` succeeds, then `1` fails with `23505` at `UX_UnitMeasure_Name`.
- Only `01` remains stored.
- The unchanged independent index observer rejects the expression.
- Both production guard calls must produce the named compatibility error.
- Guard calls leave the altered metadata/VersionInfo fingerprint unchanged, and rollback restores the original stage.

The fixture retains these observations before rejecting a failed child. The second independent-stage construction fixes a prerequisite problem without weakening an expected outcome or introducing another ownership mechanism. The top-level required vector remains exactly 170 rows.

## Retained evidence

### Prerequisite failure remains distinct

`task2-review-i1-red1/fixture.json` has SHA-256 `23bf1e7fb25fd8ffe1161dbd67876df3d57363ea4403d0478246ec7c9eada781`. It is FAIL, with a `22P02` setup failure and no completed numeric-cast child observation. It is not treated as the intended guard RED. The one actually created fresh database was removed, its process was drained, and adapter scratch was removed; the unreached upgrade obligation remains incomplete in the failed receipt.

### Intended RED establishes the reported bug

The unchanged application is `580ac6c58c2a5dea2bbbdde925de3674fcc1a6cb`; the fixture is `6ff3263e6f826e24a0e28d721d6802e9b216b9c7`.

- Raw receipt SHA-256: `4b67b5c58789dfaa36e24a40c880e8fe15baf87e7e8690f803e67b8cb918bf49`.
- Adapter receipt SHA-256: `35bad26a925fe3ab646132205d57777bfd2416e9f70335bef3fc653d52063454`.
- Compilation exits 0; fixture exits 1; both receipts remain FAIL.
- The retained child contains the changed SQL behavior and independent observer rejection described above, while `inputError` and `currentError` are both null. Its before/after fingerprints match and `restored=true`.
- Only the fresh database was reached; it was removed. Its application process was drained/cleaned and adapter scratch was removed. Missing upgrade/completeness obligations remain visible and are not promoted to successful execution.

### Corrected covering GREEN

Directory: `/workspace/scratch/792eb3f6bb98/runtime/pg02-focused/task2-review-i1-green1`.

| Item | Verified value |
|---|---|
| Application and fixture source | `7ea73dd2405c45b43afd5ab1bcbbd647d99b1f19` |
| Raw receipt SHA-256 | `deefab85cc04679282a420dfbfdfcc02fd7808294743bcba51473d6c944c9244` |
| Adapter receipt SHA-256 | `9f3ed0a54027278fb9292f4ca42db52bc916a325549465d6777e0deb80f57130` |
| Artifact plan SHA-256 | `302e1868cb7c21616844846d38ebcd97af2243640bb875bc94bc81f5bb9c5217` |
| Current application DLL identity | `3d18837dc0c9c220be8924ae59a201d32352d5bf7f88072a56ae529166dc0476` |
| Current manifest identity | `e65f445e6766f00d00ae429f2538ee79da89e2eea4ead21944dc33f6004e6dd9` |
| Baseline | Separately rebuilt exact `65cc659bf12c3a7572edf8b119c77ca340890e1e`, retaining its prior distinct DLL/manifest identities |
| Result | Raw and adapter FOCUSED_PASS; compile exit 0; fixture exit 0 |
| Completeness | 170 unique successful assertions; required and checked sets equal; no primary, completeness, cleanup or adapter errors |
| I1 child | Same changed index behavior; both named guard rejections; unchanged altered fingerprint; original stage restored |
| Cleanup | Fresh and upgrade owners created and removed; seven processes exited with drained stdout/stderr and no cleanup failure; no undrained logs; scratch REMOVED |
| Qualification | Both qualification flags false; 417 outstanding Full identities retained |

The intentionally rejected migrate process exits 1. The startup/restart processes retain exit 137 with `StoppedByFixture=true`; they are not mislabeled successful migration commands. The original Schema group counts are unchanged.

The new I1 executions belong to the coordinator's replacement PostgreSQL 18.7 target on port 55433, under the supplied environment ruling. Earlier Schema evidence retains its original execution/source identities. This re-review did not reconnect to either target or independently operate cluster lifecycle. It also did not repeat the coordinator's decimal-preserving raw/adapter projection audit.

## Findings and limits

- **Critical:** None established.
- **Important:** I1 corrected and closed; no new Important issue established in the fix.
- **Minor:** None requiring action.
- **Remaining limits:** The function-body numeric-cast assessment is source reasoning, not a new SQL execution. Only retained covering execution is cited. Later handler, HTTP, browser, Full and hosted gates remain outside this re-review.

**Final disposition: Approved for Task 2 after the I1 correction.** Preserve the original review, original focused receipt, both I1 failed attempts and corrected focused receipt as separate historical records. Task 7 and overall PG-02 are not complete.
