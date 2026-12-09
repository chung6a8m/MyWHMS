# WHMS-DEV-02B laptop closeout

**CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED) — 2026-12-10 (UTC+07).** DEV02-B01–B08: eight scoped laptop obligations PASS / OWNER ACCEPTED. Main push CI at the implementation merge passed 4/4; see [Owner-accepted closeout](#owner-accepted-closeout). [Impact plan](WHMS-DEV-02B-IMPACT.md) · [Acceptance cases](../WHMS-DEV-02.md) · [Roadmap](../../roadmap/WHMS-DEV-02-ROADMAP.md)

| Evidence identity | SHA |
|---|---|
| Reviewed main | `3754837d62f97e76a6a16b9ab5f0c52e7a9f5c42` |
| Fixed workload tested SHA | `106948e2c3b02dadce2088da9fff4265822280f0` |
| Selected, browser, session, laptop regressions, and ordinary trial tested SHA | `552c7326c5d05dd6cf17fb059bee51a90da2e8fd` |
| Mapped recovery and DEV release provenance tested SHA | `6a4af98ab98b5273a6f376bc3b771e3d711a0b55` |
| Final implementation tree | `5a157a2a63bc81efda4a6c8b401076a43b3b704c` |

Windows 10.0.26300 x64, PowerShell 7.7.0, selected `C:/Program Files/dotnet/dotnet.exe`, SDK 10.0.405, both .NET 10 shared frameworks 10.0.16, Node 24.23.0, npm 11.21.3, SQL Server Express LocalDB 15.0.4382.1 and Chrome 158.0.8127.108. The selected host exposed one .NET 10 SDK and one version of each .NET 10 shared framework. SQL and file fixtures used task-owned disposable resources. The Owner’s trial workspace was outside the test scope.

## Laptop execution

| Cases | Observed verification |
|---|---|
| DEV02-B01 | The compatible runtime-pair selection ran 74 real SQL/runtime assertions with two cache hits. The second plan ran the historical pair (74 assertions) and master-data browser (eight required groups and 73 counted Chrome checks). It used two cache hits and one new warehouse SQL baseline build. Both receipts report PASS and zero scratch bytes. The candidate publish was built once at this effective input and reused between selected, session and trial invocations. Full-runner routing exercised all 15 artifact requests and each dependency failure in the synthetic fixture. |
| DEV02-B02/B03 | The historical sources `4dfd1d1` and `05896fed` retained their original source SHA/tree and declared SDK 10.0.404 and runtime 10.0.15. Their new publishes recorded the allowed overlay, locked build inputs, executable and exact observed pins, runtime configurations and complete output hashes. Runtime smoke used the independent 28-version fixture; master-data checked its older warehouse schema against the existing negative oracle and upgrade, fresh and repeat checks. The exact pin, toolchain and build timing regressions passed. |
| DEV02-B04/B05 | Tested context and source mismatch, altered or missing output, extra files, hardlinks, v1 execution rejection, documentation-only active-policy change, cross-process shared acquisition, isolated copies, incomplete publication and lease enforcement. The separate session run passed on Chrome against a verified candidate copy, with 19 browser checks and 211 PASS-marked raw HTTP/SQL log lines. These are separate counts. Inventory, session and master-data provenance guards rejected wrong contexts before SQL setup. |
| DEV02-B06 | Verified process TEMP/TMP restoration, owned scratch on success, simulated command and cleanup failures, interrupted staging, artifact links and reported retained bytes. Selected and session runs cleaned their own scratch. Failed build diagnostics remain in the laptop evidence. |
| DEV02-B07 | An isolated LocalDB proof restored the actual SQL backup and upload bytes using rebuilt historical source under .NET 10.0.16. The 23-check mapped transition exercised invalid source/schema, changed payload, pending proof identity, interrupted restore, exact retry and preserved historical manifests. A separate real interrupted `Initialize-Dev -Update` prepared the automatic safety-backup mapping, preserved the prior release and generation at interruption, and recovered the exact backup into a distinct generation. DEV release provenance passed concurrent checkout mutation and wrong/missing v2 context checks. |
| DEV02-B08 | Previewed and evicted one verified task-owned benchmark cache entry. Its 838,579,956 logical bytes fell to zero and the immediate cache snapshot recorded 3,103,839,182 bytes. The eviction regression preserved leased, foreign and interrupted entries and a protected archive fixture. The real trial inventory proved exact-ID cleanup and preserved original backup, release and SQL generation references. |

Candidate regressions at `552c7326` passed 10/10 scripts. The plan fixture reported 41 PASS lines, metrics 31 assertions, toolchain 22 PASS lines, cache cleanup 13 checks and session provenance 10 cases. A native trial lifecycle passed two cycles. Its separate business run passed 25 checks including T1/T2, linked files, 11 Chrome screenshots across two checkpoints and zero console/page errors. The missing-LDF offline run passed 25 independent checks, including interrupted restore and retry. The full qualification entry point was exercised through its synthetic routing fixture. The real laptop executions used the two selected plans and the session, trial and recovery suites listed above.

## Review and failed attempts

Independent review found an implicit pre-servicing warehouse SQL baseline in the master-data runner. The fix makes it a registered prerequisite in the selected browser and full runners and gives standalone master-data the same verified cache path. The observed baseline migration and SQL oracle were preserved. Trial review led to a full pending mapping identity comparison and a physical backup/upload recheck before returning prior proof. The first real mapped recovery then exposed PowerShell’s dynamically scoped workspace parameter. The correction captures the original backup workspace for verify and restore inside the isolated SQL owner and checks ownership on cleanup. The first isolated proof was stopped and its failure remains in the evidence.

The initial historical export had Git line-ending conversion and stopped before applying the overlay. The corrected committed-byte export passed locked build and publish. The failed Start-Job cache test was replaced with a bounded native PowerShell reader and passed on the laptop. The first DEV business invocation supplied the wrong synthetic credential and stopped before journaling. The corrected invocation passed in the same disposable workspace with a separate receipt.

## Tested revision and evidence disposition

The measured candidate `106948e` to selected candidate `552c7326` delta contains two engineering/evidence Markdown updates, the master-data runner and its regression, the selected and full dispatchers, the registry, and the cache/selection regression files. The measured runtime-pair registry entries, timed build and runtime driver, exact pins, application, dependency locks and independent SQL oracle remain byte-identical. The selected runner validates and executes the amended browser prerequisites at `552c7326`. The only intervening implementation file up to `6a4af98` is `scripts/dev/DevRecoveryTransition.ps1`, which adds the isolated source-workspace and cleanup fix. The selected runtime, browser, session, benchmark and ordinary lifecycle/offline inputs are unaffected by that transition path change. Mapped recovery and DEV provenance run at the latter SHA.

The complete name/status deltas from main, each cited tested SHA, the DEV-02A workload source and MAINT-01 business and recovery sources are in the laptop evidence. The original DEV-02A observations are a comparison control with their original identities. MAINT-01 and WHMS-06A accepted receipts remain historical evidence. The delivery changes only README and documentation Markdown. The root README contributes to the archived source identity, and its revised status wording is outside the compiled and test inputs. Required hosted CI and Owner acceptance remain separate. G-DEV-EFFICIENCY and G-DEPLOY remain NOT_VERIFIED.

## Source mapping

| Capability | Implementation |
|---|---|
| Overlay, effective inputs and shared publish | [Build identity](../../../scripts/build/QualificationBuildIdentity.ps1), [build driver](../../../scripts/build/Invoke-BuildSmoke.ps1), [v2 manifest](../../../scripts/build/QualificationProvenance.ps1), and [cache](../../../scripts/build/QualificationCache.ps1) |
| Selected and full qualification | [Suite registry](../../../tests/qualification/suite-registry.json), [selected adapter](../../../tests/qualification/Invoke-Requalification.ps1), and [full runner](../../../tests/qualification/Invoke-Whms05R.ps1) |
| Trial recovery and inventory | [Recovery transition](../../../scripts/dev/DevRecoveryTransition.ps1), [trial commands](../../../scripts/dev/DevCommands.ps1), and [cache eviction](../../../scripts/build/Clear-QualificationCache.ps1) |

## Bounded laptop comparison

The fixed workload used the same laptop and active toolchain, the committed application and lock inputs, the same compatible historical source, and the same 37 named runtime assertions for each of two publishes. The cache, Release build state and scratch started empty for the cold observation. The existing npm and NuGet caches were retained. Warm observations used the same publish cache and Release build state with fresh report and scratch paths. The four original DEV-02A metrics SHA-256 hashes and all 16 raw runtime receipt hashes were checked against the comparison records.

Seconds are measured phases. The total is the sum of timed phases. Acquisition includes preparation when required and verification. DEV-02B also verifies the isolated copy before runtime execution. File bytes are logical lengths after cleanup.

| Observation | DEV-02A total | DEV-02B total | DEV-02A Release | DEV-02B Release | DEV-02B new builds / hits | DEV-02B retained total bytes |
|---|---:|---:|---:|---:|---:|---:|
| Cold | 224.41 | 292.99 | 13.11 | 17.52 | 2 / 0 | 2,571,928,936 |
| Warm 1 | 78.08 | 122.42 | 10.09 | 12.10 | 0 / 2 | 2,568,563,998 |
| Warm 2 | 76.70 | 129.00 | 10.16 | 11.55 | 0 / 2 | 2,568,563,997 |
| Warm 3 | 79.46 | 128.88 | 10.17 | 11.61 | 0 / 2 | 2,568,563,998 |

Candidate acquisition took 86.34 s cold and 4.74–5.11 s warm. Compatible historical acquisition took 79.93 s cold and 3.58–3.84 s warm. Both real runtime checks together took 104.89 s cold and 99.53–106.25 s warm. Each cleanup left zero scratch bytes. The benchmark retained about 1.63 million fewer logical bytes on warm runs. Diagnostics moved from the cache to durable reports, so the total is the comparable storage figure. Allocated bytes, disk I/O, sampled peaks and transient LocalDB storage were unmeasured.

The fixed pair was slower on all four observations. DEV-02A already reused both publishes between its manually coordinated observations. DEV-02B adds verified copy and cache checks and shares publishes across independent selected and trial invocations. The actual selected runs and trial receipts show that reuse. The timings include both verification cost and laptop variation. DEV-02B acceptance rests on bounded preparation, provenance and recovery. DEV-02C retains the build-phase efficiency work.

## Raw laptop evidence

The private archive is `%LOCALAPPDATA%/MyWHMS/Evidence/WHMS-DEV-02B/WHMS-DEV-02B-laptop-20261210.zip`. SHA-256 `3c2d5d5f4561562b522bb6b4fbe06a1c18cb6bab427fd18682b0d08ae82200fe`. Archive CRC and all 917 manifest-listed entries were verified. The raw execution logs include observed SQL, Chrome, toolchain and build input checks, both sides of the cache eviction, and retained synthetic trial workspace artifacts. The proof, updated and retained LocalDB instances were recorded as stopped. SQL and publish binaries remain in the task-owned workspaces and cache. The verification was performed on this Windows laptop.

| Receipt | Archive path | SHA-256 |
|---|---|---|
| Measurement comparison | `measurement-comparison.json` | `3269cd9137b98dcf65d1723a60f6b6ae46d660a292fc7341488798af3a3fcd02` |
| Compatible selected runtime composite | `selection-final1-current/result/requalification.json` | `a6b370108267afc0c0b69ceee47fcbfb6e414353a47718a659acd30ae8c83d17` |
| Historical runtime and master-data browser composite | `selection-final1-transition/result/requalification.json` | `5f9cd97ecbefafedb7e2024d0fd295425b05c1a42e5f82d0ec089d49bb26a2d6` |
| Laptop regressions | `regressions-final1/regressions.json` | `76055d3ad566209f666dd921e113d9dff3a1df1cccc7e7a0caa73c6e0203d749` |
| Session HTTP/SQL/browser | `session-real/http/session-qualification.json` | `f7282ff9ff881ff16a561e487f1277b2f0bad5f5f1674a763b2b541d4e39d219` |
| Verified cache eviction | `real-cache-eviction/eviction.json` | `512dde1aacaf9042d85abac9729ad29a1f862dde18f76c2c09289bd3d9bbb255` |
| Mapped trial restore | `trial/transition-retry/trial-transition.json` | `b49b34669b984a4ec8264a2e115fc50ecda17cd09ee9c2e65d7cfceec8327629` |
| Interrupted mapped Update and recovery | `trial/mapped-update-interruption/update-retry.json` | `724e7cfd80df49548f982707c09bf1276ec4bdbb0cde314d91c49ffdd5cf27d8` |
| DEV release provenance | `trial/build-provenance/provenance.json` | `8381cb5ae0b691780ba5bfc526771cad723b4ae534e3fa6d12d9e3eac2ee9ce3` |
| Missing-LDF offline recovery | `trial/offline-recovery/recovery.json` | `77ee638d1439b8fa45b2547d300ad13e2989bd8320d7d4e67bb9cd91f82deef4` |

## PR #32 remediation

**F32-EVIDENCE-01.** The compatible-runtime composite hash was transcribed incorrectly. The corrected value comes from the original ZIP member above. The closeout verifier checks the immutable archive hash, ZIP CRC, all 917 manifest entries and the ten explicit paths against the file bytes.

**F32-CACHE-01.** The four immediate writer election attempts could expire while another cold caller held a shared read lease. The cache now releases its read lease before writer election and retries only actual lock contention, with bounded waits and a fresh read of completed state. The cross-process fixture covers simultaneous cold misses, an active writer, isolation, failed writer recovery and a bounded timeout. See the [remediation impact plan](WHMS-DEV-02B-IMPACT.md#pr-32-remediation-plan) for the candidate checks and retained historical scope.

Remediation receipts and required CI are bound to the delivery SHA in [PR #32](https://github.com/chung6a8m/MyWHMS/pull/32). Independent review round 2 and Owner acceptance are recorded below. G-DEV-EFFICIENCY and G-DEPLOY remain NOT_VERIFIED.

Coverage limits include PowerShell 7.7 and the Windows/LocalDB laptop configuration. The historical trial release registration was synthetic and used the original historical source identity. Its old runtime was unavailable to the selected host. The proof used actual rebuilt historical binaries and a real SQL backup with upload bytes and independent reconciliation. The missing-LDF route is the exercised offline variation. The separate old-runtime MAINT-01 test and production/offsite recovery retain their original evidence boundaries.

## Owner-accepted closeout

- On 2026-12-10 (UTC+07), the Owner explicitly accepted independent review round 2 and the laptop evidence, authorized merge of [PR #32](https://github.com/chung6a8m/MyWHMS/pull/32) at exact HEAD `30a71c5e30307c2c4eb8f6379eeb1ebac04ffeb1`, and requested main CI verification, DEV-02B closeout and DEV-02C preparation.
- [Independent review round 2](https://github.com/chung6a8m/MyWHMS/pull/32#pullrequestreview-6267035507) records F32-EVIDENCE-01 and F32-CACHE-01 FIXED, no new actionable findings and scoped incremental requalification accepted. It is a COMMENT review, not a separate GitHub approval identity.
- The PR was moved from draft to ready-for-review and merged with expected HEAD. [Merge commit `aed32c98b9b8891533f559ab32c6f526216032a8`](https://github.com/chung6a8m/MyWHMS/commit/aed32c98b9b8891533f559ab32c6f526216032a8) has parents `3754837d62f97e76a6a16b9ab5f0c52e7a9f5c42` and `30a71c5e30307c2c4eb8f6379eeb1ebac04ffeb1`. Both Git commit objects were fetched and share tree `a7b9b652aecb306de1295afeb68a1693cced6bbb`; compare reports zero changed paths. Main ref was checked at that merge before this documentation update. Source equivalence is not a new execution.
- Original archive SHA-256 `3c2d5d5f4561562b522bb6b4fbe06a1c18cb6bab427fd18682b0d08ae82200fe` retained. The accepted review verified CRC and 917/917 manifest entries, all 10/10 corrected closeout receipt hashes and six verifier cases. Supplemental `WHMS-DEV-02B-REMEDIATION-laptop-20261210.zip` SHA-256 `80347c253d1ce613168407f19b003d48b192a8eab390097b18d50c22c81eed8a`, 2,968,630 bytes; CRC and 1102/1102 manifest entries verified in round 2. See [remediation report](https://github.com/chung6a8m/MyWHMS/pull/32#issuecomment-7561957534).
- At `30a71c5e30307c2c4eb8f6379eeb1ebac04ffeb1`: 12/12 scripted commands PASS; red reproduction at `01dd5e46`; 22 native PowerShell concurrency repetitions (A 10/10, B 10/10, C 20 nested copy/lease checks, D 1/1, E 1/1). One preparation per successful A/B repetition, same manifests, failed stage retained and waiting caller recovered, bounded timeout verified. Real selected cold and warm LocalDB pairs each 74/74 assertions, cold 2 MISS, warm 2 HIT / zero preparations, identical verified v2 manifests (567 files per artifact), zero reported retained owned scratch. Original tested SHAs and effective keys remain unchanged.
- Accepted incremental scope retains original historical runtime/browser/session/recovery evidence on its original tested SHAs. Independent review rehashed eight anchor receipts and 18 raw references. Full historical WHMS-06A archives were unavailable and contribute no new inherited PASS to the remediation aggregate; prior Owner acceptance is not revoked. No new full business qualification or fixed comparison is claimed.
- Four DEV-02A and four DEV-02B workload observations remain historical. DEV-02B was slower in all four comparisons; it qualifies bounded preparation and correctness, not a speedup. DEV-02C must retain correctness and evaluate measured benefit or explicitly disposition non-improvement.

### Hosted CI and merge provenance

Required PR CI at `30a71c5e30307c2c4eb8f6379eeb1ebac04ffeb1`: **PASS (4/4 jobs)**. [Source verification 48376280989](https://github.com/chung6a8m/MyWHMS/actions/runs/48376280989) (jobs 148561758957, 148561759492); [foundation build/runtime 48376280980](https://github.com/chung6a8m/MyWHMS/actions/runs/48376280980) (jobs 148561759027, 148561759526). Both workflows completed successfully before merge. No branch-protection or workflow change, bypass or waiver was performed.

Main push CI at implementation merge SHA `aed32c98b9b8891533f559ab32c6f526216032a8`: **PASS (4/4 jobs)**.

| Job | Run / job | Actual outcome |
|---|---|---|
| Verify source (windows-latest) | [48378970435 / 148571416014](https://github.com/chung6a8m/MyWHMS/actions/runs/48378970435/job/148571416014) | PASS |
| Verify source (ubuntu-latest) | [48378970435 / 148571416502](https://github.com/chung6a8m/MyWHMS/actions/runs/48378970435/job/148571416502) | PASS |
| Build and runtime (windows-2025) | [48378970372 / 148571416955](https://github.com/chung6a8m/MyWHMS/actions/runs/48378970372/job/148571416955) | PASS |
| Build and runtime (ubuntu-24.04) | [48378970372 / 148571417634](https://github.com/chung6a8m/MyWHMS/actions/runs/48378970372/job/148571417634) | PASS |

Both main push workflow runs and all four job conclusions were independently verified before the documentation-only closeout. Main CI is separate from PR CI and local execution. No CI result is asserted for the later documentation commit.

### Boundaries and next increment

- DEV02-B01–B08: PASS (LOCAL VERIFIED / OWNER ACCEPTED), with review/evidence limits preserved: no independent Windows/LocalDB/Chrome rerun, physical published/SQL payload rehash, native Linux cache-concurrency qualification, or independent rehash of unavailable older archives. Existing accepted business-gate history remains unchanged.
- DEV-02C is NEXT / PLANNED; [implementation entry](../../engineering/WHMS-DEV-02C-ENTRY.md), [acceptance](../WHMS-DEV-02.md) and [roadmap](../../roadmap/WHMS-DEV-02-ROADMAP.md) define its scope. C01–C06, G-DEV-EFFICIENCY and G-DEPLOY remain NOT_VERIFIED. No production activation; WHMS-06B.1 remains the next production increment.
- This post-merge closeout changes only README, agent guidance and Markdown under docs; no application, migrations, locks, vendor, generated assets, test harness or CI changes. README and AGENTS.md may change archived source identity and a later qualification key. Compute new identities for the next candidate; do not relabel merged candidate receipts.
