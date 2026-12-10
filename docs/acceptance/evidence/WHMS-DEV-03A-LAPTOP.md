# WHMS-DEV-03A laptop verification

**LOCAL_VERIFIED on 2026-12-10 (UTC+07).** The original verification revision is `473ce7252ac20d0126c7306ba8d1fbcaad6921ed`, tree `7f31e21a97a45d6ff2ddd57e061a4a38effb3c50`. The checkout began clean on `codex/whms-dev-03a-laptop-workflow`. The same revision was the head of the draft pull request. [PR #34](https://github.com/chung6a8m/MyWHMS/pull/34)

## Impact and evidence used

The reviewed base was `5780473d7f13557de7cfe788c255d9ac7d5a348d`. The archive records the complete 27-path delta and each Git mode/blob transition. The v1 plan selects one `EXECUTE` obligation, `DEV03-A04`, using `selected-runtime-candidate` and the candidate Release artifact. Native path and synthetic routing tests exercise the changed resolver and orchestration, including explicit overrides, negative provenance, and the existing full, pair and browser routing. The Windows CI job exercises its added routing step. The unchanged application, migrations, generated sources, dependency locks, toolchain pins, Release build inputs, cache internals, raw runtime fixture and SQL oracle bound the runtime work to candidate selection. The plan calls for zero historical preparations and does not select a new business, browser, WHMS-06A, C04 or C06 execution.

The cloud-to-laptop delta from `02a96b6436ae1f96f985f1e7b80d5c3b69e406fd` has ten paths. It changes the acceptance, Owner decision and implementation-plan Markdown and adds cloud evidence Markdown, five logs and the verification index. Eight executable inputs and the five original log hashes were checked against the committed bytes. The prior independent implementation review reported no actionable finding. The cloud plan test retains its 41-check Linux scope and the routing output retains its synthetic platform simulation. The laptop coordinator verified the current native receipts and their provenance. Historical DEV-02 and business statuses retain their original acceptance, with no fresh historical payload rehash asserted here. [Cloud evidence](WHMS-DEV-03A-CLOUD.md)

The laptop used Windows `10.0.26300` x64, PowerShell `7.7.0`, .NET SDK `10.0.405`, .NET and ASP.NET Core `10.0.16`, and SQL Server Express LocalDB `15.0.4382.1`. The coordinator used the existing pinned Node `24.23.0` and npm `11.21.3` from the local toolchain directory with a process-scoped `PATH`. The native resolver selected `%LOCALAPPDATA%/MyWHMS/QualificationCache` and `%TEMP%/wq`; the report root was under `%LOCALAPPDATA%/MyWHMS/Evidence`. One coordinator performed all heavy work.

## Candidate execution

`Test-QualificationPaths.ps1` passed 11 checks. `Test-SelectedQualification.ps1` passed the synthetic routing regression on Windows, including fixtures that deliberately return preparation, assertion and cleanup failures. The first `ValidateOnly` attempt rejected the external plan because archived `.log`/`.json` files were classified as documentation. The coordinator classified them as harness evidence and the same validator accepted the corrected plan. The validation receipt shows zero executions and the before/after snapshots confirm no cache, scratch or SQL preparation. The tested checkout stayed at the recorded SHA for both actual runs.

| Run | Time (UTC+07) | Candidate acquisition | Real runtime and SQL |
|---|---|---|---|
| `run-1` | 10:47:40–10:50:22 | `MISS`, one candidate publish, cache absent at start | 37/37 named assertions passed |
| `run-2` | 10:50:24–10:51:12 | `HIT`, one candidate acquired by the same key, zero publishes | Same 37/37 named assertions passed independently |

Both runtime receipts identify the tested candidate and artifact source as `473ce7252ac20d0126c7306ba8d1fbcaad6921ed` and show zero failures or skips. The pre-existing runtime coverage includes configuration precedence, fresh/repeat/upgrade migrations, schema and identity backfill, HTTP authentication and disposable SQL cleanup. The copied manifest lists 567 files. The cache status inspection verified one `READY` entry and empty staging; the manifest and application DLL were rehashed. Neither run prepared a historical artifact.

| Identity | SHA-256 or effective key |
|---|---|
| External plan file | `d1a21ad8dd68a97fe281688da1041bffc9f59b8e1941afcbb369e7dbd59598a4` |
| Embedded plan in all three composite receipts | `65ed3eb3edd99d123c6e3bdbdbd3950fc17555c393e1a0a25f742385059dc068` |
| Effective build key | `326dd744062a5979b43e962df85eb9e8286b57b635c9f9a3ebafffa6f26e404d` |
| Publish manifest | `5069161d0fb92944163f6450a3070416c671b0dbb14fff465fb873e9d33ac4eb` |
| Application assembly | `6d7675c58a715bcd39ca7d4865e755a175c482ea69e3e7522e5ce58b8313ca36` |
| Run 1 raw runtime receipt | `1e2794d9d9dee064c2e14a84e053a75b37a1260fa592a795ed8f64c1241d9922` |
| Run 2 raw runtime receipt | `4dcd4abff9668a64d7d23279d673227cbf882fdcf9527f7fa2385865d8232501` |

## Cleanup and retained storage

Both runs restored `TEMP` and `TMP`, removed their owned scratch, dropped the two disposable databases and removed the disposable LocalDB instances and instance directories. Per-run snapshots were checked against the raw cleanup assertions. The MISS's source/build export was removed. The default scratch root remained empty. All 53 existing LocalDB registrations and existing instance directories were preserved, including a pre-existing unregistered smoke directory. The existing development/trial workspace default was absent. The inventory includes the active checkout, previous coordinator and reviewer evidence roots, named temporary test leftovers, toolchain and dependency caches, LocalDB/trial data and separately identified top-level SQL or backup files. The archive records per-root ownership, attribution limits and retention.

| Retained logical bytes | Before | After | Change |
|---|---:|---:|---:|
| Measured roots | 13,444,612,004 | 14,286,687,427 | +842,075,423 |
| Qualification cache, included above | 0 | 838,583,807 | +838,583,807 |
| Handoff report directory, included above | 49,151 | 3,505,753 | +3,456,602 |
| Shared npm cache, included above | 4,951,400,380 | 4,951,435,394 | +35,014 |
| Qualification scratch, included above | 0 | 0 | 0 |
| LocalDB instance directories, included above | 3,332,727,431 | 3,332,727,431 | 0 |
| SQL/backup files measured separately | 973,078,528 | 973,078,528 | 0 |

Snapshots started at 10:46:33 and 10:52:13 local time, before packaging and delivery. The initial report directory already contained the inventory scaffolding. The reported sizes sum logical file lengths within the identified non-overlapping roots, exclude reparse entries and can count hardlinks by filename. Cache growth is the retained verified publication and its metadata. Report growth is retained proof and diagnostics. Peak, allocated bytes and SSD writes were unmeasured. The Owner had already removed `C:\MyData\wd2c` and `C:\MyData\wd2r`. Those paths remained absent. Their retirement is not applicable, and their earlier contents and reclaimed bytes are unavailable for this measurement.

## Hosted CI

All four jobs passed at `473ce7252ac20d0126c7306ba8d1fbcaad6921ed`. Both workflows check out the PR head. The source and foundation workflows cover their own hosted environment. The Windows routing step and upload step passed, and 29 synthetic JSON reports were recovered from the uploaded routing artifact. Hosted CI is separate from the native candidate-only runs. [Windows and Linux source verification](https://github.com/chung6a8m/MyWHMS/actions/runs/48466073855) · [Windows and Linux foundation](https://github.com/chung6a8m/MyWHMS/actions/runs/48466073828)

The delivery commit changes `AGENTS.md`, `docs/INDEX.md`, `docs/acceptance/ACCEPTANCE_MATRIX.md`, `docs/acceptance/WHMS-DEV-03A.md`, this evidence record, `docs/roadmap/INCREMENTS.md` and `docs/roadmap/ROADMAP.md`. These status and evidence edits preserve the tested executable inputs. A later qualification uses its own source/key identity. The recorded CI jobs keep the original tested SHA, and the delivery-head CI attaches separately to the PR. Final delivery-head PR CI and the subsequent Owner acceptance, merge and main CI are recorded separately in the [closeout](#owner-accepted-closeout). [PR checks](https://github.com/chung6a8m/MyWHMS/pull/34/checks)

## Evidence archive

The local archive is `%LOCALAPPDATA%/MyWHMS/Evidence/WHMS-DEV-03A/WHMS-DEV-03A-laptop-20261210.zip` (491,538 bytes). Its SHA-256 is `18bfe7280369c7973864c903f578f7af97d1dd6502973ac1ed73b0abf15ef5d8`. ZIP CRC and SHA-256 checks passed for all 148 payload files. The archive contains the plan, SHA-bound input and delta records, test logs, validation and runtime receipts, complete assertion lists, manifest and assembly hashes, CI metadata, cleanup snapshots and storage inventory. The cache and publish trees stay on the laptop.

## Owner-accepted closeout

**CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED) — 2026-12-10 (UTC+07).** The Owner explicitly accepted the DEV-03A results, authorized [PR #34](https://github.com/chung6a8m/MyWHMS/pull/34) to merge, and requested main CI verification and closeout with each evidence's original SHA.

DEV03-A01–A05 are **5/5 accepted within their documented scopes**. This accepts the coordinated workflow, shared defaults, selected candidate execution, verified cache reuse, evidence provenance and measured cleanup/storage observations. The original workflow-policy approval and this implementation acceptance are separate decisions. The acceptance includes the disclosed resource tradeoffs and measurement limits; it does not assert a disk-saving percentage or SSD-endurance improvement.

### Evidence identities retained

| Evidence | Actual source SHA | Git tree / scope |
|---|---|---|
| Cloud script verification | `02a96b6436ae1f96f985f1e7b80d5c3b69e406fd` | Tree `3b3bb06f85bd28e95e855084cfa3623966299f03`; 11 path checks, synthetic routing and 41 plan/provenance checks on Linux/PowerShell. Routing's platform flag remains a fixture simulation. |
| Native laptop execution and its PR CI | `473ce7252ac20d0126c7306ba8d1fbcaad6921ed` | Tree `7f31e21a97a45d6ff2ddd57e061a4a38effb3c50`; two actual Windows/LocalDB runs, 37/37 assertions each, one candidate MISS followed by same-key HIT; separate hosted PR CI 4/4. |
| Final reviewed PR delivery and PR CI | `a0956c26d7f0ca4a3ea4d7889568e3314ff5ac27` | Tree `04264ee2cdf41b386e93ba43d7f5b28b3871d565`; the seven-file Markdown delta enumerated above, with unchanged tested executable inputs; PR CI 4/4. |
| Implementation merge and main push CI | `0c285c915c480b636eb8e0cbe95f34632415b918` | Tree `04264ee2cdf41b386e93ba43d7f5b28b3871d565`; identical to the reviewed delivery tree; main CI 4/4. |

The merge parents are `5780473d7f13557de7cfe788c255d9ac7d5a348d` and `a0956c26d7f0ca4a3ea4d7889568e3314ff5ac27`. The reviewed-head-to-merge comparison contains zero changed paths. This establishes Git source equivalence, not a new laptop execution or independently rehashed binary equivalence. The expected-head merge preserved the reviewed candidate; no workflow, branch-control bypass or qualification waiver was introduced.

Independent runtime, provenance and storage review of the supplied ZIP found no blocking issue. The review checked all 148 listed payload hashes, raw/normalized/composite receipt references, source/build identity and the declared input hashes. It inspected the recorded native results without re-executing Windows/LocalDB or independently rehashing the unpublished laptop binaries. The archive retains SHA-256 `18bfe7280369c7973864c903f578f7af97d1dd6502973ac1ed73b0abf15ef5d8` and size 491,538 bytes. The initial rejected-plan error remains a preserved transcription; its label is not upgraded to original raw console output.

### PR CI and main CI

The laptop-tested SHA's PR CI passed four jobs in [source run 48466073855](https://github.com/chung6a8m/MyWHMS/actions/runs/48466073855) and [foundation run 48466073828](https://github.com/chung6a8m/MyWHMS/actions/runs/48466073828).

Required PR CI at the final reviewed SHA `a0956c26d7f0ca4a3ea4d7889568e3314ff5ac27` passed four jobs in [source run 48467940532](https://github.com/chung6a8m/MyWHMS/actions/runs/48467940532) and [foundation run 48467940541](https://github.com/chung6a8m/MyWHMS/actions/runs/48467940541).

Main CI was independently observed as **PASS (4/4 jobs)** at exact implementation merge `0c285c915c480b636eb8e0cbe95f34632415b918`. Both workflows were `push` runs on `main` and reported that `head_sha`.

| Main job | Run / job | Outcome |
|---|---|---|
| Verify source (ubuntu-latest) | [48472112048 / 148898654563](https://github.com/chung6a8m/MyWHMS/actions/runs/48472112048/job/148898654563) | PASS |
| Verify source (windows-latest) | [48472112048 / 148898654722](https://github.com/chung6a8m/MyWHMS/actions/runs/48472112048/job/148898654722) | PASS |
| Build and runtime (ubuntu-24.04) | [48472112112 / 148898654975](https://github.com/chung6a8m/MyWHMS/actions/runs/48472112112/job/148898654975) | PASS |
| Build and runtime (windows-2025) | [48472112112 / 148898655259](https://github.com/chung6a8m/MyWHMS/actions/runs/48472112112/job/148898655259) | PASS |

The Windows routing, runtime SQL and migration/scaffold steps succeeded. Linux runtime SQL succeeded; Windows-only routing/scaffold steps were skipped by their declared platform conditions. Hosted verification inspected live workflow, job and step outcomes; it did not download or independently rehash a new set of CI artifacts. This hosted evidence is distinct from the earlier review of the 148 laptop archive payloads.

### Accepted limits and follow-up

The observed retained logical increase was 842,075,423 bytes (about 803.07 MiB), chiefly the reusable cache and evidence. Snapshots cover identified roots before packaging/delivery, exclude reparse entries and can count hardlinks by filename. Allocated storage, peak use, host writes and SSD-endurance effects remain unmeasured. A cache HIT still performs runtime scratch copies, fixture compilation and disposable SQL work. The Owner-deleted wd2c/wd2r roots remain outside the new measurement; their manual removal is not attributed to DEV-03A.

Earlier DEV-02 20/20 and G-DEV-EFFICIENCY acceptance retain their original evidence. DEV-03B current-business/history separation remains PLANNED. This closeout does not supply a new full business qualification, historical application execution, G-DEPLOY PASS or production go-live authorization.

This follow-up changes only `AGENTS.md` and Markdown under `docs`: status/acceptance records, Owner decisions, roadmap/index, this closeout and the implementation-plan completion note. Application, harness, dependencies, generated assets and workflow inputs are unchanged. No runtime receipt is relabeled to the closeout documentation commit, and no CI outcome is asserted here for that later commit. Any later qualification or CI execution retains its own source/key and tested SHA.
