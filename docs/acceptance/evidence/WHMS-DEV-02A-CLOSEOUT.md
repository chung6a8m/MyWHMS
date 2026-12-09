# WHMS-DEV-02A — Owner-accepted closeout

**CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED) — 2026-12-10 (UTC+07).** DEV02-A01–A06 passed on the laptop and were accepted after independent review round 2. The original laptop observations dated 2026-12-09 are retained below. Main push CI is tracked separately. G-DEV-EFFICIENCY and G-DEPLOY remain NOT_VERIFIED.

| Identity | Value |
|---|---|
| Review base | `a68f01401c2e4c2e56d25ed0ca91d96c544d48b6` |
| Workload tested SHA | `b137609fae13c1e4c82bf1f8cc9eab78e95d5128` |
| Workload tested Git tree | `84cace4a938c7dad03b7a32d6924820cbf5a62c3` |
| Regression tested SHA | `3dad78b7612a16732c4e41a799d4c37dcdd8bbff` |
| Regression tested Git tree | `21fb6a30bf679ff77d889b3fdeae18665889dac6` |
| Compatible historical publish source | `1af98abf1d0dd4c6066697f10efdf1e033a1c1c3` |
| Historical Git tree | `837209e1ecf8c0f6e277c98e3b32c38edd3a6677` |
| Laptop | Nitro AN515-58, 12th Gen Intel(R) Core(TM) i7-12700H, 16 GB RAM, Windows 11 x64 build 26300 |
| Effective toolchain | PowerShell 7.7.0, SDK 10.0.405, .NET and ASP.NET Core 10.0.16, Node 24.23.0, npm 11.21.3, Release |
| SQL fixture | Disposable SQL Server Express LocalDB 15.0.4382.1. Each publish used two task-owned databases and verified their cleanup. |
| Comparison window | 2026-12-09 22:47:34 to 2026-12-09 22:55:17 (UTC+07) |

[Impact plan and source mapping](WHMS-DEV-02A-IMPACT.md) · [Acceptance cases](../WHMS-DEV-02.md) · [Registry](../../../tests/qualification/suite-registry.json)

## Local verification

| Case | Actual verification |
|---|---|
| DEV02-A01 | Validator regression covers Git-backed complete deltas from multiple tested SHAs, omission before the review base and explicitly affected shared harness/toolchain input. |
| DEV02-A02 | Composite separates execution and reuse. Regression covers changed/missing receipts and archives, failed and skipped checks, wrong artifact source, changed and duplicate raw evidence, and preservation of original SHA, counts and limitations. |
| DEV02-A03 | Fixture reruns its changed input guard, tests a later documentation-only delta and verifies an equivalent merge tree plus independent declared CI results. The real laptop receipt records the implementation SHA and local outcome. |
| DEV02-A04 | Metrics regression covers original errors, failed cleanup, disappearing files, missing measurements, sampled interval and gaps, and separate mock active and inactive SQL generations. Real measurements include phase durations, storage snapshots, provenance and temporary source/build cleanup. |
| DEV02-A05 | MAINT-01 fixture compares actual Git history, scopes six affected checks and binds the two reuse obligations to their original tested SHA. The fixture used synthetic receipts and left the unavailable historical archive unverified. |
| DEV02-A06 | Registry rejects unknown suite or artifact IDs. The paired runtime comparison and Release workload each completed one cold and three warm observations. |

Run the scoped regressions with PowerShell 7.4 or later.

```powershell
pwsh -NoProfile -File tests/qualification/Test-RequalificationPlan.ps1
pwsh -NoProfile -File tests/qualification/Test-QualificationMetrics.ps1
pwsh -NoProfile -File tests/qualification/Test-BuildSmokePhaseTimings.ps1
```

The regressions passed **22 checks**, **23 assertions** and **the opt-in timing regression** respectively. The saved composite covers **5/5 local groups** with three regression executions at the regression SHA and two measured workload groups carried forward from the workload SHA. The original workload receipt envelopes and their bound raw logs were rehashed. The validate-only receipt records zero executions. Independent subagent review resolved artifact, raw-evidence, duplicate-counting, CI-scope and MAINT-01 fixture findings in the implementation. A second review covered the owned-junction correction.

## Comparison protocol

Run `tests/qualification/Measure-QualificationWorkload.ps1` with the exact validated plan. Select the registered `runtime-smoke-pair` and `release-noop` workloads. Supply fresh `-ReportDirectory` and `-ScratchRoot` for each observation. Run `-Condition Cold` once with a new `-CacheRoot`, then `-Condition Warm` three times against that same cache. Use the tested checkout and listed toolchain.

- Cold prepared two committed-source Release publishes with `Invoke-BuildSmoke.ps1 -Qualification -RecordPhaseTimings`. Warm rehashed every file in both prepared publishes and matched the cold manifests. Each observation ran the unchanged `Invoke-RuntimeSmoke.ps1` against each publish, with **37/37 assertions per application per observation**. The runtime runner covers startup, HTTP checks and fresh, repeat and upgrade migrations against synthetic SQL data. Its migration upgrade fixture is built from the application under test.
- The separate Release sequence exported the tested source, performed one locked restore and built with `dotnet build MyWHMS.slnx -c Release --no-restore --tl:off -clp:PerformanceSummary`. The first build was clean in that export. The three no-edit builds retained its build state and used the identical build command. Checks bound the Release runtime configuration and the unchanged source, generated files and locks to the candidate.
- Existing laptop npm and NuGet caches were retained. Their locations and the npm cache directory's presence are recorded in the raw reports. Cold refers to the task-owned build state and publish cache. External cache contents and hit ratios were not measured. The runtime pair always reran its SQL fixture after publish verification.

## Observed time

Seconds, rounded to two decimals. Verification and runtime columns each sum the candidate and historical invocation. A warm publish preparation is absent because both manifests were revalidated and reused.

| Run | Candidate prep | Historical prep | Verify both publishes | Run both runtime checks | Release build command | Prepared publishes | Verified cache hits |
|---|---:|---:|---:|---:|---:|---:|---:|
| cold | 73.70 | 62.41 | 4.06 | 67.14 | 13.11 | 2 | 0 |
| warm-1 | — | — | 3.22 | 62.94 | 10.09 | 0 | 2 |
| warm-2 | — | — | 2.43 | 62.32 | 10.16 | 0 | 2 |
| warm-3 | — | — | 3.06 | 64.43 | 10.17 | 0 | 2 |

Cold publish phase seconds from `build-phases.json`. The raw build logs include MSBuild target durations for npm install, code generation, C# compilation and TypeScript bundling.

| Phase | Candidate | Historical |
|---|---:|---:|
| source-export | 0.46 | 0.46 |
| toolchain-check | 0.19 | 0.17 |
| locked-restore | 1.17 | 1.26 |
| generator-failure-probe | 1.33 | 1.42 |
| msbuild-evaluation | 2.33 | 1.14 |
| release-build | 19.66 | 16.66 |
| typescript-validation | 0.32 | 0.28 |
| publish | 16.14 | 15.26 |
| input-audit | 0.57 | 0.33 |
| scratch-cleanup | 2.21 | 0.62 |
| publish-provenance | 27.66 | 24.10 |

The locked restore for the standalone Release workload took 1.18 seconds in Cold. MSBuild reported these individual target and task durations in milliseconds. They can overlap.

| Release run | npm install | Server typings | Final TypeScript bundle | C# compiler task |
|---|---:|---:|---:|---:|
| cold | 4,026 | 1,942 | 238 | 1,600 |
| warm-1 | 4,588 | 1,819 | 242 | — |
| warm-2 | 4,804 | 1,787 | 236 | — |
| warm-3 | 4,774 | 1,767 | 238 | — |

## Observed storage

Logical file bytes from storage walks. The publish cache includes build diagnostics and manifests. Release state includes the export and retained build outputs. The final scan excludes the metrics file and cold-success marker written afterward. Each owned Serenity dependency junction is an alias for a regular directory in the same measured root. The walk counts the target once.

| Run | Publish cache after | Release state after | Raw report after | Scratch before | Scratch after | Total before | Total after |
|---|---:|---:|---:|---:|---:|---:|---:|
| cold | 1,679,797,159 | 890,285,022 | 159,842 | 1,460,719 | 0 | 2,571,702,742 | 2,570,242,023 |
| warm-1 | 1,679,797,159 | 890,285,232 | 113,849 | 1,451,929 | 0 | 2,571,648,169 | 2,570,196,240 |
| warm-2 | 1,679,797,159 | 890,285,232 | 113,851 | 1,451,896 | 0 | 2,571,648,138 | 2,570,196,242 |
| warm-3 | 1,679,797,159 | 890,285,232 | 113,850 | 1,451,921 | 0 | 2,571,648,162 | 2,570,196,241 |

Cold candidate build's internal export/build scratch measured **898,972,629 bytes before cleanup and 0 after**.

Cold runtime-baseline build's internal export/build scratch measured **898,754,428 bytes before cleanup and 0 after**.

The observations cover task-owned directories. Allocated bytes, disk I/O, sampled peaks, transient SQL storage outside the scratch root and existing trial releases, backups and SQL generations were not measured. This establishes the comparison baseline for DEV-02B/C. Optimization benefit has yet to be measured.

## Failure and evidence index

The initial attempt at `63882c498f3f2c39d094dfeaca03b0673f3a328c` completed the cold build and both first warm runtime checks. The first warm Release check stopped at five expected npm/Serenity junctions. The correction counts regular in-root targets once and continues rejecting links outside the owned root. The Windows regression and a probe of the actual export confirmed the distinction. The four corrected observations above use fresh task-owned state. The first regression attempt after measurement stopped because the synthetic receipt was reserialized before the mutated-log check. Its actual receipt was NOT_VERIFIED for the earlier hash mismatch. The fixture-only fix restores exact input bytes and verifies the intended raw-log rejection. The initial regression report is retained under `2248/regressions/`.

Laptop raw evidence is retained under `%LOCALAPPDATA%/MyWHMS/Evidence/WHMS-DEV-02A/2248/`. The failed attempt is in sibling `2239/`. Preparation reports and publish manifests are copied under the laptop evidence directory. The benchmark cache is under `C:/MyData/d2a-2248/cache/`.

| Raw evidence | SHA-256 |
|---|---|
| Original measurement plan | `90e3fe6e0ca7db7c913c7f7fa31f33b03914353b65f1bf09b64f79bf68691092` |
| Final plan with fixture-only delta | `6b44f3c9946eef969bef4a9d06da472dbfdfae0bb142da56f3aec45ac6998d3c` |
| Validate-only receipt | `852ce7cf335617d79795238d8dd82941e6f8b374eef1d6bb5b99c7edf437dbd5` |
| Composite laptop receipt | `04cf7e415d0fddfaa11266b134eb41685e8aeb958ee84e671681b827e2580570` |
| cold metrics with raw runtime receipt fingerprints | `181192673f46d31bbee055846a5e1d21be198206d1fc2db1f41f380e5acdb5d0` |
| warm-1 metrics with raw runtime receipt fingerprints | `56b80a848e83e52845f475f36bb65a9c815d5e75032e70e988b7ca361e9f8dc8` |
| warm-2 metrics with raw runtime receipt fingerprints | `36691496cf83e8d8c5922d6dce14acd32ee318fb7b925f08a555372969bb45db` |
| warm-3 metrics with raw runtime receipt fingerprints | `52e3afc3d86451028688e305bcf48229913c5e103842a2576e27af1c243c7f13` |
| candidate publish manifest | `9f21d0d712cc68354a2cb7275e437dd81c21ddf1a4b9b50ad9891ce9094c4306` |
| candidate build phase report | `be4328540c4da9b39ddda12da477f5e6a95bcce753bb10fa73c69f69a8772d44` |
| runtime-baseline publish manifest | `9769e7a9ade60ab01473e61e8535d8fb69ce4650f0097315c71df62b7ef5888c` |
| runtime-baseline build phase report | `f7d26835a1cf98bcd94d6ce38e5a435ef71b93c14c314f57c55037008cb02c5b` |
| Initial failed `2239/warm-1/metrics.json` | `8e28b4ef0256fbd42d8255b869e106fe53428fe15ea10a9be23d18df03df7b29` |

## Delivery boundary

The regression-tested SHA is the direct successor to the workload-tested SHA. Its complete delta modifies only `tests/qualification/Test-RequalificationPlan.ps1`. The fix restores the original synthetic receipt bytes after each negative test. The measured selection and its build, application and SQL inputs are equivalent across that delta. All three regression commands ran at the new SHA.

The evidence commit's parent is the regression-tested SHA. The document and provenance check covers its complete delta below. Every receipt retains its tested SHA.

- `README.md`
- `docs/INDEX.md`
- `docs/acceptance/WHMS-DEV-02.md`
- `docs/acceptance/evidence/WHMS-DEV-02A-CLOSEOUT.md`
- `docs/acceptance/evidence/WHMS-DEV-02A-IMPACT.md`
- `docs/engineering/INCREMENTAL_REQUALIFICATION.md`
- `docs/engineering/WHMS-DEV-02.md`
- `docs/roadmap/INCREMENTS.md`
- `docs/roadmap/ROADMAP.md`
- `docs/roadmap/WHMS-DEV-02-ROADMAP.md`
- `docs/superpowers/plans/2026-12-09-whms-dev-02.md`

At the original laptop evidence capture, CI was NOT_VERIFIED. The four declared jobs are Verify source on Ubuntu and Windows, and Build and runtime on Ubuntu and Windows. Owner acceptance and merge were pending at that point; see the final record below. Scope is DEV02-A01–A06, the affected build and the recorded G-BOOT/G-MIG smoke checks. The rest of DEV-02, full WHMS-06A and production qualification have separate evidence requirements.

## PR #31 remediation review record

The first independent review examined [5ba9fb1](https://github.com/chung6a8m/MyWHMS/commit/5ba9fb158cfe2c65a7b126ac4834ca266d9f270d). The remediation implementation and Windows regressions are anchored to `886feaea373d503de2577bf77c8a0c6287624a08`. The delivery documentation delta is checked separately. Owner acceptance and independent review round 2 were pending when the remediation candidate was delivered; see the final record below.

| Finding | Severity | Reviewed behavior | Remediation and evidence |
|---|---|---|---|
| F31-EVIDENCE-01 | P1 | Reuse accepted an intact envelope with altered or missing raw assertions. It could count overlapping proof across receipts. | The shared execution validator checks original scope, source identities, timestamps, arguments and raw hashes. Composition detects overlapping assertion coverage across execution and reuse. Positive and negative fixtures cover archive limits, duplicate accounting, and manifest versus payload verification. |
| F31-IMPACT-01 | P2 | Complete Git path lists allowed conflicting impact dispositions for the same actual change. | Each changed path explicitly dispositions every applicable obligation. The validator compares Git mode/blob transitions and requires reviewed explanations for divergent impact across distinct transitions. The MAINT-01 fixture file and historical record are preserved. |
| F31-METRICS-01 | P2 | Functional success could yield a successful baseline with an incomplete mandatory storage measurement. | The runner records functional, cleanup, measurement and baseline outcomes. Composition assesses the four SHA-bound original observations and rejects an incomplete mandatory measurement. Optional sampled, allocated-byte and I/O metrics retain their reported limitations. |

The reviewed validator failed 15 of 41 checks when run with the remediation fixture set. The reviewed metrics finalization branch reported PASS with an INCOMPLETE mandatory category in the synthetic counterexample. The remediation passed **41/41 plan checks, 31/31 metrics assertions, and the build-smoke timing regression**. The timing regression was rerun because its driver loads the amended metrics file. Its SDK-failure fixture stops before restore or compilation.

Validate-only recorded **0 executions**. The implementation composite recorded **3 executed groups and 2 inherited workload groups**, with local status **PASS** and SHA-256 `442317847c80c1ff22b0023ee5c1c781ae95a05b701811befd8701b8b87bb5d1`. On the delivery commit, a docs-only complete delta carries forward the three new regressions at their actual tested SHA. The original runtime smoke pair and Release no-op remain at b137609 with **8 invocations / 296 assertions** and **4 observations**, respectively.

The 228-file original copy, 12 historical closeout anchors, 5 normalized receipts and 23 original raw references were SHA-256 verified. The updated validator independently checked the two inherited envelopes and all 18 bound raw references. Both publish manifests retained their original hashes and 567 unique entries each. The workload replay verified four complete mandatory storage observations from the untouched metrics, with successful cleanup and zero retained scratch each time. The five replay variants rejected altered raw bytes, missing raw bytes, duplicate raw proof, inconsistent impact and incomplete storage for their specific causes. The verification covered original reports and manifests. Physical published-file hashes and the reviewer’s ZIP hash retain the original inspection limits. The original independent inspection reviewed raw evidence without repeating the Windows/LocalDB execution.

The failed attempt at 63882c498f3f2c39d094dfeaca03b0673f3a328c was recovered from 2239/warm-1. Its original metrics SHA-256 is 8e28b4ef0256fbd42d8255b869e106fe53428fe15ea10a9be23d18df03df7b29. The original warm logs accompany it. The separate failed regression under 2248/regressions remains in the original copy.

Required hosted CI is tracked against the delivery HEAD in the evidence bundle and PR. Local status is independent of hosted CI, Owner acceptance and review. DEV-02B/C remain PLANNED, and G-DEV-EFFICIENCY and G-DEPLOY remain NOT_VERIFIED. [PR #31](https://github.com/chung6a8m/MyWHMS/pull/31)

## Owner-accepted closeout

- On 2026-12-10 (UTC+07) the Owner explicitly accepted independent review round 2 and the laptop evidence, authorized merge of [PR #31](https://github.com/chung6a8m/MyWHMS/pull/31) at exact HEAD `463cba17029da9207cd6d3cc8167126e41b5f482`, requested closeout and explicitly retained G-DEV-EFFICIENCY and G-DEPLOY as NOT_VERIFIED.
- [Independent review round 2 — PASS / OWNER ACCEPTED](https://github.com/chung6a8m/MyWHMS/pull/31#pullrequestreview-6265310528) recorded all three findings FIXED (F31-EVIDENCE-01, F31-IMPACT-01, F31-METRICS-01), no new actionable findings, and evidence limits. The review is a COMMENT submission, not a separate GitHub approval identity.
- [Merge commit `3de295cd93b2502f0350396369fc1a52cbd34bb8`](https://github.com/chung6a8m/MyWHMS/commit/3de295cd93b2502f0350396369fc1a52cbd34bb8) has parents `a68f01401c2e4c2e56d25ed0ca91d96c544d48b6` and `463cba17029da9207cd6d3cc8167126e41b5f482`. Both Git commit objects were independently fetched and have identical tree `8fe228fde4aaea4c32396990026753e3dd712037`; compare reports zero changed paths. Main ref was checked at the merge SHA before this documentation update. Source equivalence is not a new execution.
- All six DEV02-A01–A06 obligations are PASS (LOCAL VERIFIED / OWNER ACCEPTED). The implementation composite retains 3 executed / 2 inherited groups at `886feaea`; delivery retains 0 executed / 5 inherited groups at `463cba1` (SHA-256 `e527539ad6280ab0b66138d69adc7ff8cc2d2b1c9ed97a8eeff4fc242b452607`). Original workload and regression tested SHAs above remain unchanged. No new full WHMS-06A run or new laptop workload is claimed.
- Evidence `PR31-remediation.zip` SHA-256 `57b50f3e955d0176aab116ce31456d8e5391dac98cac2bf61be83d62423d82a5`. Archive SHA, CRC and all 941/941 manifest-listed entries were rechecked (942 files including SHA256SUMS; no unlisted files). The accepted review records matching 12/12 historical anchors, 5/5 original normalized receipts and 23/23 raw references. Preserve original failed attempts, inspection limits (no independent laptop rerun or physical published-binary rehash; original reviewer archive not separately supplied), and unmeasured allocated bytes, I/O and continuous peaks.

### Hosted CI and merge provenance

PR CI at `463cba17029da9207cd6d3cc8167126e41b5f482`: **PASS (4/4 required jobs)**. [Original source verification 48352774192](https://github.com/chung6a8m/MyWHMS/actions/runs/48352774192) passed 2/2; after ready-for-review, [source verification 48356587797](https://github.com/chung6a8m/MyWHMS/actions/runs/48356587797) passed 2/2 (jobs 148491361491, 148491362387). [Build/runtime 48352774589](https://github.com/chung6a8m/MyWHMS/actions/runs/48352774589) passed 2/2 (jobs 148477596059, 148477596773). Both latest workflow runs completed successfully before merging. Branch-protection configuration read returned 403; no branch-protection or workflow change, bypass or waiver is implied.

Main push CI at merge SHA `3de295cd93b2502f0350396369fc1a52cbd34bb8`: **PASS (4/4 jobs)**.

| Job | Run / job | Actual outcome |
|---|---|---|
| Build and runtime (windows-2025) | [48356862382 / 148492365946](https://github.com/chung6a8m/MyWHMS/actions/runs/48356862382/job/148492365946) | PASS |
| Build and runtime (ubuntu-24.04) | [48356862382 / 148492366662](https://github.com/chung6a8m/MyWHMS/actions/runs/48356862382/job/148492366662) | PASS |
| Verify source (ubuntu-latest) | [48356862437 / 148492365396](https://github.com/chung6a8m/MyWHMS/actions/runs/48356862437/job/148492365396) | PASS |
| Verify source (windows-latest) | [48356862437 / 148492365834](https://github.com/chung6a8m/MyWHMS/actions/runs/48356862437/job/148492365834) | PASS |

Main CI is separate from laptop and PR CI. All four merge-SHA job conclusions and both completed successful push workflow runs were independently verified before publishing this documentation-only closeout. No claim is made about CI at a subsequent documentation commit.

### Boundaries and next increment

- DEV-02B and C remain PLANNED: all 14 B/C acceptance cases remain NOT_VERIFIED. DEV-02B is the next local-efficiency increment; the next production increment remains WHMS-06B.1.
- G-DEV-EFFICIENCY and G-DEPLOY remain NOT_VERIFIED. No performance improvement, selected shared-cache qualification, historical rebuild under a new toolchain, trial recovery transition, production activation or change of previously accepted business gates is implied.
- This closeout changes status and provenance text only in the following Markdown files; it does not modify application, migrations, locks, vendor, generated assets, test harness or CI. The accepted original evidence remains applicable. The document delta requires consistency and provenance checks only; do not relabel tested SHAs.

- `README.md`
- `AGENTS.md`
- `docs/INDEX.md`
- `docs/acceptance/WHMS-DEV-02.md`
- `docs/acceptance/ACCEPTANCE_MATRIX.md`
- `docs/acceptance/ACCEPTANCE_GATES.md`
- `docs/acceptance/evidence/WHMS-DEV-02A-CLOSEOUT.md`
- `docs/decisions/DEV-02-SINGLE-TOOLCHAIN.md`
- `docs/engineering/WHMS-DEV-02.md`
- `docs/engineering/DEVELOPMENT_WORKFLOW.md`
- `docs/roadmap/ROADMAP.md`
- `docs/roadmap/INCREMENTS.md`
- `docs/roadmap/WHMS-DEV-02-ROADMAP.md`
- `docs/superpowers/plans/2026-12-09-whms-dev-02.md`
