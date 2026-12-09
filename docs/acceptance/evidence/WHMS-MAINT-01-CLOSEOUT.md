# WHMS-MAINT-01 — Owner-accepted closeout

**CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED) — 2026-12-09.** MAINT-01 through MAINT-06 accepted on the incremental evidence basis. Main CI is tracked separately below; G-DEPLOY remains NOT_VERIFIED.

**Subsequent policy note, 2026-12-09:** [OWN-WHMS-DEV02-01](../../decisions/DEV-02-SINGLE-TOOLCHAIN.md) removes historical per-source toolchain retention as a standing preproduction DEV-02 requirement. The versions and retained-toolchain statements below describe this accepted historical run and remain unchanged as evidence. Future rebuilt artifacts use explicit effective-toolchain provenance; existing scripts await DEV-02 implementation. The accepted evidence-reuse method is now described in the [shared requalification contract](../../engineering/INCREMENTAL_REQUALIFICATION.md).

## Authorization and Git provenance

- [PR #29](https://github.com/chung6a8m/MyWHMS/pull/29), base `4dfd1d1f0932cdaaf45a4965bfc5cf0ff893708e`.
- On 2026-12-09 the Owner explicitly accepted independent review round 2, authorized merge at exact HEAD `7de5454f9e2b3f513945d3224264dc0717c3089c`, requested closeout, roadmap/acceptance/evidence index synchronization, no full WHMS-06A rerun and no G-DEPLOY promotion.
- Merge commit [`1af98abf1d0dd4c6066697f10efdf1e033a1c1c3`](https://github.com/chung6a8m/MyWHMS/commit/1af98abf1d0dd4c6066697f10efdf1e033a1c1c3); merge parents are the stated base and authorized HEAD. Independently fetched Git commit objects: both candidate and merge have exactly tree `837209e1ecf8c0f6e277c98e3b32c38edd3a6677`. Main ref was verified at the merge commit before documentation closeout.
- [Round 1](https://github.com/chung6a8m/MyWHMS/pull/29#pullrequestreview-6258457236) · [Round 2](https://github.com/chung6a8m/MyWHMS/pull/29#pullrequestreview-6259099382). Both actionable P2 findings fixed, no new actionable findings within review scope; both review threads resolved.
- Toolchain: exact SDK 10.0.405 and shared .NET/ASP.NET Core 10.0.16, roll-forward disabled. Historical 10.0.404/10.0.15 retained as required for old releases and recovery. No package lock, vendor snapshot, migration or business source change.

## Finding dispositions

| Finding | Disposition |
|---|---|
| F29-TOOLCHAIN-01 | FIXED at first review — first dotnet host on PATH, regression passed. |
| F29-PROVENANCE-01 | FIXED at first review — guard dependency in provenance fixture, stage-specific migration diagnostics. |
| F29-PIN-02 (P2) | FIXED — 11 previously accepted invalid cases rejected; 22/22 guard cases and four isolated host checks passed. |
| F29-CROSS-FILE (P2) | FIXED — nonempty files and actual backup, staged restore, retained generation and forward update verified in disposable cross-version journey. |

## Accepted evidence

| Case | Status and tested revision | Evidence |
|---|---|---|
| MAINT-01 | PASS — final HEAD | Exact SDK/runtime, 22 guard cases, 4 host checks, PATH regression. |
| MAINT-02 | PASS — final HEAD | Locked restore, build/publish, native generation, TypeScript, unchanged locks, vendor isolation, 567 published entries. |
| MAINT-03 | PASS — final HEAD | Local, Windows CI and Ubuntu CI runtime smoke 37 assertions each; both shared frameworks 10.0.16, 28 fresh/repeat/upgrade migrations. |
| MAINT-04 | PASS — reused reviewed HEAD `7b9c53dbc88338d3a964f0567f9044978a9d1cd8` | 22/22 WHMS-06A groups across initial run and same-fingerprint HTTP/Chrome retry; Golden and session evidence. Not a fresh run on final HEAD. |
| MAINT-05 | PASS — final HEAD plus unaffected evidence reused from `7b9c53dbc88338d3a964f0567f9044978a9d1cd8` | Cross-version SQL and filesystem journey, actual staged restore and forward update; prior 10 lifecycle cycles, 3 offline cases, 12 mandatory fault cases retained. |
| MAINT-06 | PASS — final HEAD | Ubuntu disposable SQL container smoke and cleanup, hosted CI. Not native deployment or target-host qualification. |

F29-PIN-02 red/green guard evidence and actual host observations were reviewed; exact-present and missing-runtime cases plus positive roll-forward control were accepted. Acceptance provenance 10/10 and session provenance 8/8 passed.

F29-CROSS-FILE: synthetic fixture F1 (56 bytes) survives old release, verified BeforeUpdate backup, update, restart, staged restore and forward update; F2 (44 bytes), created only at T2, remains in retained T2 and is absent from restored T1. Database generation `61930d8d…` is unchanged across initial update; restore creates distinct `08118dd7…`. Both generations have 28 migrations, zero reconciliation mismatches and zero duplicate effects. Restored T1 retains 4 operations/ledger rows and one active reservation; retained T2 has 6 operations/ledger rows and zero active reservations. Evidence is DEV filesystem-fixture preservation, not fresh upload UI qualification.

The original WHMS-06A Golden replay evidence at the reviewed HEAD showed A=62 units/VND 620,000, B=28 units/VND 280,000, VND 900,000 total and zero remaining reservation/transit. Do not confuse these totals with the separate cross-version fixture. The original failed HTTP/Chrome attempt was retained; native SNI path-length failure (0x800700CE) was retried using shorter TEMP with the same source SHA, assembly hash and publish manifest hash. No single-run all-green claim.

## Evidence integrity and reuse

See [evidence index](WHMS-MAINT-01-EVIDENCE.md) for the two archives, hashes, receipt mapping and PR CI runs. Independent reviews rehashed the supplied archive bytes and 2,693/2,693 original and 117/117 supplementary payload entries and matched available runtimeconfig/provenance and live artifact metadata. Failed attempts retained. No independent Windows/LocalDB/Chrome execution, rehash of excluded publish binaries/SQL backup binaries, or independent download/rehash of original CI artifact ZIPs.

The reviewed-to-final delta is limited to the shared pin guard, its test, new filesystem qualification test and acceptance document. No application source, schema, authorization, business rules, generated assets, backup/restore implementation, dependency locks, vendor or CI policy change in remediation. Reuse MAINT-04 and unaffected DEV receipts by original tested SHA; rerun affected guard, build/publish, runtime, DEV release and filesystem qualification on final HEAD. One necessary historical baseline rebuilt; twelve avoided. No additional full WHMS-06A execution, per explicit Owner acceptance. This documentation-only closeout is not a new qualification execution.

## Hosted CI

PR CI at `7de5454f9e2b3f513945d3224264dc0717c3089c`: **PASS (4/4 jobs)** — [source verification 48286719167](https://github.com/chung6a8m/MyWHMS/actions/runs/48286719167) and [build/runtime 48286719309](https://github.com/chung6a8m/MyWHMS/actions/runs/48286719309). Five artifact IDs/digests/sizes matched live API metadata at review.

Main push CI at merge SHA `1af98abf1d0dd4c6066697f10efdf1e033a1c1c3`: **PASS (4/4 hosted jobs at merge commit)**. [Source verification 48289959324](https://github.com/chung6a8m/MyWHMS/actions/runs/48289959324) · [Build/runtime 48289959351](https://github.com/chung6a8m/MyWHMS/actions/runs/48289959351).

| Job | Job ID | Observation |
|---|---|---|
| Verify source (windows-latest) | 148254503860 | PASS |
| Verify source (ubuntu-latest) | 148254511048 | PASS |
| Build and runtime (ubuntu-24.04) | 148254505056 | PASS |
| Build and runtime (windows-2025) | 148254505439 | PASS |

All four merge-commit job conclusions were independently checked. No new full WHMS-06A run on main; no claim about CI at a later documentation-only commit.

## Remaining boundaries

- Prior accepted gates and historical receipts remain unchanged. G-DEPLOY **NOT_VERIFIED**; all WHMS-06B production qualification remains separate. No go-live, real production deployment, workload capacity or offsite restore claim.
- No Owner workspace mutation performed by reviewer. Retain old SDK and runtime pair while historical builds, retained releases and recovery points need them. Owner trial upgrade is a separate explicit operation using the accepted [laptop guide](../../guides/LAPTOP-TRIAL-GUIDE.md).
- No CI workflow or branch-protection policy change. The next planned production increment remains WHMS-06B.1.
