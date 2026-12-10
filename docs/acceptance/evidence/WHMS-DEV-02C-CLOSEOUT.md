# WHMS-DEV-02C laptop closeout

**LOCAL VERIFIED — 2026-12-10 (UTC+07).** DEV02-C01–C06 passed at their scoped laptop revisions. Required hosted CI and Owner acceptance are tracked separately. G-DEV-EFFICIENCY and G-DEPLOY remain NOT_VERIFIED.

[Impact plan](WHMS-DEV-02C-IMPACT.md) · [Acceptance cases](../WHMS-DEV-02.md) · [Roadmap](../../roadmap/WHMS-DEV-02-ROADMAP.md)

## Tested revisions

| Evidence | Tested SHA | Git tree |
|---|---|---|
| Locked npm, qualification/cache and provenance guard executions | `fee7a75e4396082532c6977b6605cd755e5b49bc` | `761f13d71e888278ce4467e11698fe2136735c8a` |
| Controlled same-export incremental publish and independent physical inventory | `63406b31e13ce17424abb3fa095b4c1279efa6c4` | `455354ffe3ea0d080df5e5251ac1859a136233a8` |
| Final frontend behavior matrix, exact environment restoration regression and fixed comparison | `9ca821af1b792842cc327314e554299bb836fbce` | `0a4245e94b39611a264df18833b7977b88f2395c` |
| Final implementation candidate including the isolated quick-loop test harness | `c86e63c0b8d7356c2ba048edf5b0e1b7f7e28e56` | `f7293e099c8b7d19a7ef6d1f995cbd78915e2902` |

Windows 10.0.26300 x64, PowerShell 7.7.0, SDK 10.0.405, .NET and ASP.NET Core 10.0.16, Node 24.23.0, npm 11.21.3, LocalDB 15.0.4382.1 and Chrome 158.0.8127.108. The SQL and browser fixtures used disposable data and workspace paths. The external evidence preserves the original A/B observations and full binary/name-status deltas from each cited revision.

## Laptop verification

| Case | Observed evidence |
|---|---|
| DEV02-C01 | Cold locked install and unchanged reuse. Package, lockfile, project/user npm config, environment and mismatched tool/platform identity invalidate reuse. Removing a dependency or changing same-length installed content forces a locked reinstall. A bad npm pin and a failing npm lifecycle script leave the install stamp absent; a valid retry rebuilds it. The actual app no-op validates 1,942 files and 61,321,184 logical dependency bytes. |
| DEV02-C02 | The controlled Release build reused npm, MVC, server typings and TypeScript work when inputs and outputs matched. Adding a build import, editing an imported child and removing it reran the affected phases. Missing ESM output and tampered generated C# were repaired. The recovered no-op took 4.87 s. |
| DEV02-C03 | Added and renamed server enums were generated and used in the final browser bundle. Deleting the type and entry point removed generated source, JS and the manifest reference. Missing generator, bad C#, TypeScript `TS2322` and invalid generator config returned nonzero with the completed receipt absent. The 20-case matrix included the expected failures, custom Sergen config, successful retries and publish-only behavior. |
| DEV02-C04 | At `63406b3`, cold direct publish, incremental direct publish after a controlled edit/revert, and `--no-build` publish from the same export matched all 567 file hashes. A separate exact qualification export matched all 567 names and 565 file hashes. The two assembly/debug files differed across scratch paths. All generated and static assets matched, including 37 ESM entries, 114 ESM manifest files and six npm assets. The `c86e63c` selected Chrome and SQL fixture passed eight groups and 73 Chrome checks using the verified v2 candidate publish and its registered warehouse schema baseline. |
| DEV02-C05 | At `c86e63c`, two Debug builds produced different app assemblies and the modified quick runtime gave HTTP 200 with `DENY` against a distinct LocalDB with 28 migrations. The dirty update and a quick build missing qualified v2 provenance were rejected. The same verified 567-file trial release served HTTP 200 with `SAMEORIGIN` in two independent restarts, with different PIDs, identical full release hashes and no prepare log. The quick database files and owned LocalDB instance were removed. |
| DEV02-C06 | The corrected fixed comparison at `9ca821af` ran one cold and three warm observations with the compatible `1af98abf` source. Every observation passed the same 37 named SQL/runtime assertions on each of the two publishes. Warm observations reused both immutable publishes and all four validated Release phases. |

The applicable exact-pin, plan, metrics, cache/provenance, selection and cleanup guard commands passed. The concurrency invocation without the required report directory failed before execution. The corrected invocation passed 22 repetitions of same-key contention, failed-writer recovery and bounded wait cases. The actual migration/browser fixture and inventory, master-data and session consumer provenance negatives exercised the changed publication boundary. Candidate G-VENDOR verified 4,858 included files; the committed build audit separately checked vendor exclusion. Historical mapped recovery, session/business outcomes and their evidence limits stay with their original receipts.

## Fixed laptop comparison

Each total is the sum of recorded phases in seconds. Both cold publications used the existing external npm and NuGet download caches. The task-owned publish cache, Release state and scratch started empty. Every warm observation used the same immutable entries and Release state with fresh reports and scratch.

| Observation | A / B / C total (s) | A / B / C Release (s) | C preparations / hits | C retained logical bytes |
|---|---:|---:|---:|---:|
| Cold | 224.41 / 292.99 / 283.62 | 13.11 / 17.52 / 33.56 | 2 / 0 | 2,572,035,151 |
| Warm 1 | 78.08 / 122.42 / 129.57 | 10.09 / 12.10 / 5.22 | 0 / 2 | 2,568,527,678 |
| Warm 2 | 76.70 / 129.00 / 101.71 | 10.16 / 11.55 / 3.86 | 0 / 2 | 2,568,527,677 |
| Warm 3 | 79.46 / 128.88 / 104.72 | 10.17 / 11.61 / 3.81 | 0 / 2 | 2,568,527,677 |

The Release no-op control saved repeated work on every warm observation. The cold Release was slower than both controls and included installation, generation, compilation and the new TypeScript validation. C's first warm paired workload was slower than B's, with 20.92 s spent acquiring the compatible historical artifact. All paired totals remained above A's observations. Other laptop qualification work overlapped some observations. Keep the change for the verified warm skips and stronger invalidation, and retain actual cold and paired costs in the comparison. Scratch retained zero logical bytes after cleanup and the two-entry publish inventory remained stable across all warm observations. Allocated bytes, disk I/O, transient LocalDB storage and peaks were unmeasured.

## Source mapping

| Capability | Implementation and verification |
|---|---|
| Locked dependency reuse | [RestoreLockedNpm.mjs](../../../scripts/build/RestoreLockedNpm.mjs) fingerprints effective package, lock, tool, platform and npm settings and validates the installed tree, including Serenity's local package links. [Locked npm regression](../../../tests/qualification/Test-LockedNpm.mjs). |
| MVC, server typings and TypeScript | [App project](../../../src/MyWHMS.Web/MyWHMS.Web.csproj) imports [targets](../../../scripts/build/IncrementalBuild.targets) and [phase inventory validation](../../../scripts/build/IncrementalBuild.mjs). Actual nested MSBuild imports contribute to inputs. TypeScript inputs are enumerated after server generation. The [regression](../../../tests/qualification/Test-IncrementalBuild.ps1) uses disposable exports and real tools. |
| Qualified and mutable build paths | [Build smoke](../../../scripts/build/Invoke-BuildSmoke.ps1) scopes npm preferences to committed project inputs, retains phase reports and audits exact committed inputs before writing publish provenance. [Build identity](../../../scripts/build/QualificationBuildIdentity.ps1) identifies the isolated configuration. [Quick-loop test](../../../tests/dev/Test-DevQuickLoop.ps1) exercises the existing immutable DEV release and a separate Debug build/runtime. |

## Failed attempts and corrections

- The baseline no-op regression at `f4ba80b` ran the generation phases again. An exploratory candidate then captured the per-invocation .NET telemetry ID as an npm input. Removing this volatile correlation ID preserved a stable locked install identity across repeated MSBuild invocations.
- The `73f284e` imports task failed compilation with the inline task's default reference assemblies. The corrected task reads the exact host engine's evaluated import list. The nested import mutation exercises this difference.
- Independent review caught missing compile-item exclusions, incomplete transitive import tracking, missing TypeScript compiler identity, arbitrary Sergen output paths and build work invoked by `publish --no-build`. The final regression exercises conservative custom generator handling and verifies `--no-build` preserves the completed build receipt. The actual Sergen 10.12.1 executable rejects a JSON comment at document start. The final regression expects that error to fail MSBuild.
- The interrupted `fee7a75e` comparison uncovered empty `NPM_CONFIG_USERCONFIG` and `NPM_CONFIG_GLOBALCONFIG` keys left by the cold qualification process on PowerShell 7.7. The next warm build correctly saw different npm inputs and installed again. Explicit environment removal restored the original presence and values. Warm 2 then reused the stamps, but observed external cache additions during that diagnostic run. The corrected fixed comparison uses an exclusive cache and preserves the earlier reports as failed or superseded attempts.
- The first C04 supplementary audit treated the application Vendor module as a vendor snapshot. The corrected audit checks the repository vendor root. The initial selected browser execution reached SQL and Chrome assertions at `63406b3` and failed the clean-input gate after a transient concurrent quick-loop harness edit. Its normalized receipt stays FAIL. The final browser run has its own exact candidate receipt.
- A quick-loop rehearsal exposed LocalDB's shared default physical database filenames across disposable instances. The harness now assigns explicit MDF/LDF paths inside its owned workspace and verifies them before cleanup. The earlier SQL creation failure remains in the archive.

## Composite evidence and delivery delta

Independent review verified the controlled C04 publish comparison and confirmed the environment-removal change against the reproduced PowerShell behavior. The final physical comparison rehashed the 567-file v2 payloads for `63406b3`, `9ca821af` and `c86e63c`. Each later publish had 565 byte-identical files, including every static asset. The assembly and PDB differences have distinct scratch CodeView paths. All 7,723 managed method names and IL digests matched. The v2 contexts keep their own committed source, archive, toolchain and build-key identities. C04's incremental assertion stays on `63406b3`, the corrected workload and controlled matrix stay on `9ca821af`, and the selected browser and trial receipts stay on `c86e63c`.

The delta from `fee7a75e` covers the phase receipt and no-build/configuration handling, build-driver environment restoration and targeted regression fixtures. The npm helper and relevant guard implementations are identical to their tested versions. The actual selected candidate publish reruns qualified preparation after those changes. The delta from `9ca821af` to `c86e63c` only changes the SQL isolation of the separate C05 test harness. It changes Git source provenance while leaving the fixed benchmark commands, their application/lock inputs and the counted assertions equivalent. The new C05 and selected browser executions use the `c86e63c` candidate.

The post-test delivery delta updates `README.md`, `AGENTS.md` and Markdown under `docs`. It changes no build logic, code, generated source, locks, toolchain, tests or workflow files. The root Markdown enters archived source inventories, so a later qualified publish receives its own source/key identity. Laptop builds, browser and runtime checks retain the tested SHAs above. Required PR CI attaches separately to the delivery revision. Owner and production acceptance remain separate from this closeout.

## Raw laptop evidence

The external archive is `%LOCALAPPDATA%/MyWHMS/Evidence/WHMS-DEV-02C/WHMS-DEV-02C-laptop-20261210-final.zip`. Its SHA-256 is `574afbdd019f6b9f9c39dc665a6355ec3eebb7f5620a573f458c1496320ee75c`. ZIP CRC and all 1,773 manifest entries were verified. The payload contains raw logs, checked inventories, reports, toolchain, commands, failure evidence, and source deltas. Physical publish binaries remain in their task-owned cache roots.

| Receipt | Archive path | SHA-256 |
|---|---|---|
| Release generation and invalidation matrix | `incremental-9ca821af/incremental-build.json` | `7d225053319a6ec92e0e055fb72f3c26adf864d38b0b8ba10e8c53ac5e2fc409` |
| Exact same-export incremental publish | `publish/63406b31/incremental-publish.json` | `68229dd2e48cb51ede9f851949466c8de4fe079a5fa0402e81172a4cb5e45adf` |
| Cross-revision physical payloads | `payload-equivalence.json` | `30c590d7e4df74cb32ec5797b615a6b716e79935cbf872f6ea94fd1d16a10d72` |
| Selected browser composite | `selected-browser-c86e63c/result/requalification.json` | `834c0d920b9c88f71ea8213d8b06974dc4ac09235474522725b302370d03fbc9` |
| Quick loop and immutable trial restart | `quick-loop-c86e63c0/quick-loop.json` | `aaff15a2a54464082a96373491e5c3c34d7a0dc7552364bc98d051a564a813cb` |
| Fixed A/B/C comparison | `benchmark/measurement-comparison-9ca821af.json` | `d4bbee0cbd072154f2c7b12532798689e39a44431d7eb5768f795b60be29532a` |
| Original A/B archive and receipt verification | `benchmark/historical-originals-verified.json` | `0f1ebf5f5379445dcc9a69d3b4897e6073e01e5738b1aa742289147c6c7cf055` |

## PR #33 Windows scaffold remediation

At PR head `655444ec1a0e72d96f3fe9f4bd9d5e9978ed30c7`, both source jobs and the Linux build/runtime job passed. Windows passed build, publish and runtime smoke, then failed the separate WHMS-00C scaffold step on the missing imported MSBuild targets (`MSB4019`). [Original Windows job](https://github.com/chung6a8m/MyWHMS/actions/runs/48440691321/job/148791255462)

The fixture-only remediation at `738298aead36f7f7c2ed4a8a3e8cdf29b36d3f97` (tree `6c37d5add835c617f1dca8319ea53a5433239d5d`) includes the four build files in the committed source export and invokes its archived type checker. Independent review found this fixture was the only selective app export. Local cleanup passed all three fault-path scenarios. Windows LocalDB practice passed the expected baseline rejection, then fresh, upgrade and repeat SQL checks, the 13-file scaffold with authorization attributes, final C#/TypeScript build and isolated cleanup. The fixture receipt reported `inputsMatchHead=true`. The [remediation impact](WHMS-DEV-02C-IMPACT.md#pr-33-windows-scaffold-fixture) preserves DEV02-C01–C06 at their original tested revisions.

The supplemental archive `%LOCALAPPDATA%/MyWHMS/Evidence/WHMS-DEV-02C/WHMS-DEV-02C-CI-remediation-20261210.zip` has SHA-256 `72b7300d06dcfdc2006bbd506f632712c3b2b7228ddb7a2f7f602104bc86a48f` and 10 verified entries. Its `foundation-practice.json` SHA-256 is `afca42e87c392b6f0b5e1df3902211ce5ed8bbc86002869238c85ff55c5fa2c3`. The original laptop archive retains the original hashes and all seven laptop anchors. Required PR jobs at the final delivery SHA are tracked on [PR #33](https://github.com/chung6a8m/MyWHMS/pull/33/checks).
