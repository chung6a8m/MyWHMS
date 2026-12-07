# WHMS-00C — Main CI verification and closeout

## Decision and provenance

**CLOSED — 2026-12-07.** Owner authorized closeout after the main checks and raw evidence passed. Independent review and post-merge evidence verification are complete for WHMS-00C only.

- Implementation [PR #3](https://github.com/chung6a8m/MyWHMS/pull/3): reviewed HEAD `7b72b1b74058bed6c1ba38693e12d64f7715c7cb`, merge `e1cff3527896942b06347a5fb3f6cfd848c056c6`, [review round 2](https://github.com/chung6a8m/MyWHMS/pull/3#pullrequestreview-6214411058). F3-CLEANUP and F3-EVIDENCE resolved.
- Main CI follow-up [PR #4](https://github.com/chung6a8m/MyWHMS/pull/4): reviewed HEAD `00becb4c403f2c0de4b12eca511b2452a75f74bf`, [review](https://github.com/chung6a8m/MyWHMS/pull/4#pullrequestreview-6214529852), zero findings; PR CI passed 4/4.
- Tested main merge revision: [`e167784e782948ee49aaa2e533c777655d5f03a8`](https://github.com/chung6a8m/MyWHMS/commit/e167784e782948ee49aaa2e533c777655d5f03a8). Both workflows executed on a **push** to main, not a reused PR run. All four checkout logs and the practice, runtime, machine-settings and toolchain receipts identify this revision. The prior no-trigger blocker is resolved. See [historical merge record](WHMS-00C-MERGE.md).
- Verification performed by the independent assistant reviewer on 2026-12-07: checked GitHub run/job outcomes and raw job logs, downloaded and opened all five foundation run ZIP artifacts, checked archive integrity and SHA provenance, recomputed fingerprints below, and compared actual and expected SQL values. This record captures the tested revision; the subsequent documentation-only closeout commit is not represented as a fresh CI run.

## Main jobs (4/4 PASS)

| Workflow | Job | Result |
|---|---|---|
| [47729680267](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680267) | [146335936783 — Windows 2025 build/runtime and practice](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680267/job/146335936783) | PASS |
| [47729680267](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680267) | [146335937213 — Ubuntu 24.04 build/runtime](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680267/job/146335937213) | PASS |
| [47729680292](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680292) | [146335936489 — Ubuntu vendor](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680292/job/146335936489) | PASS |
| [47729680292](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680292) | [146335937104 — Windows vendor](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680292/job/146335937104) | PASS |

Environment: SDK 10.0.404, .NET 10.0.15, Sergen 10.12.1, Node v24.23.0, npm 11.21.3; runtime PowerShell 7.6.10, X64 on both OSes. Windows LocalDB 17.0.4025.3; Ubuntu SQL Server 16.0.4305.5 (SQL Server 2022 pinned container); container receipt confirms removal.

## Acceptance results

| Test | Expected | Actual on main | Result |
|---|---|---|---|
| 00C-BOOT-01 | Reject missing FoundationProbe before fixture migration | Exit 1, SQL 51000, FoundationProbe table is missing | PASS |
| 00C-BOOT-02 | Fresh and upgrade create schema, repeat preserves history/data | Upgrade, fresh and repeat each pass independent SQL oracle; probe version 20261207000000 alongside five baseline versions; schema and sentinel assertions pass | PASS |
| 00C-BOOT-03 | Pinned scaffold, static server permission wiring, generated client types and build | 13 distinct scaffold files, permissionAttributes and buildAndTypes passed; runner requires all four ServerTypes; Release and native TS check passed | PASS |
| 00C-BOOT-04 | Clean build/publish, generated code/lock consistency, isolated published SQL/login runtime | Both OSes pass build and publish, 13 ES modules each, no vendor paths, generated sources and dependency locks match checkout, 37/37 distinct runtime assertions per OS, errors empty | PASS |

Foundation receipt: status passed; inputsMatchHead=true; five input file fingerprints recorded. Cleanup fault log: 3/3 scenarios passed. Actual cleanup: FoundationFresh, FoundationUpgrade, stop, delete, verifyInstanceAbsent, diagnostics, scratch all passed; incomplete=[]; real job log confirms stop and deletion.

Independent runtime SQL check: baseline version rows 4, fresh/repeat/upgrade 5 each; exact versions match expected, repeat preserves all migration timestamps/descriptions, upgrade preserves all four baseline records. All four schema phases per OS match expected tables/count (8), normalized columns and index keys; before/after synthetic user fields match expected including normalized values. Empty database count 0. HTTP results match expected anonymous redirect 302, public sign-in and ES module 200, rejected login 400 and protected redirect 302, successful login and authenticated dashboard 200. Both runtime JSON receipts report 37 distinct passing assertions, 74 total, errors=[].

Vendor regression: each job passes 4 tests and verifies 4,858 committed Serenity files, blobs and modes against the tested SHA; required snapshots and local-only references verified under the existing policy. Build audit raw lists independently counted on each OS: compiler 665, TypeScript 326, native TypeScript compiler 151, publish 454; zero vendor paths in all eight lists. Both builds report 128 output files, 410 published files and 13 ES modules. Machine settings fixtures excluded from build/publish; normal appsettings retained. These are scoped regression results, not proof of the presence of private local-only reference checkouts on hosted runners.

## Raw artifacts and fingerprints

Artifacts: [foundation practice 16021785297](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680267/artifacts/16021785297), [Windows build 16020243882](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680267/artifacts/16020243882), [Windows runtime 16021151747](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680267/artifacts/16021151747), [Linux build 16021267712](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680267/artifacts/16021267712), [Linux runtime 16020823218](https://github.com/chung6a8m/MyWHMS/actions/runs/47729680267/artifacts/16020823218). All five archives opened successfully with no ZIP CRC errors. Upload retention is seven days; this summary and the SHA-256 manifest of all 26 archived files are durable. Raw ZIP bytes are not committed.

| Artifact ID | Raw file | SHA-256 |
|---|---|---|
| 16021785297 | `cleanup-faults.log` | `bb8620e6ae6f0f77bc91894a4719bb553767ba26eb277a90b122f4719ea901a7` |
| 16021785297 | `foundation-practice.json` | `24b6c3fa57f3143d062a7b96a3d9ee785aeabcc0c4100135f49ce1423b607e83` |
| 16021785297 | `practice.log` | `b2e64f1fa3ad0fe1dfd5006c76a832f20c91bd40b592acea62e851b8a45ff034` |
| 16020243882 | `build-outputs.txt` | `c86b1231e1f31b98e9c6d96556e3776975543bca8df744af7e4ba4b447e61f55` |
| 16020243882 | `build-smoke.log` | `0a6d32f972228ff69510434e21b0c27f951c26bdeb8ccf2f7b665570e41a6af8` |
| 16020243882 | `compiler.txt` | `129ae5f19c3772644e5a1a65e69ac331ab6a6822f551b78687d81ebebc576440` |
| 16020243882 | `evaluated-inputs.json` | `65fb96bba8ca16f40cb18a4a166af5f64e1efd9bf6c53f4000e128bc94b8b0c7` |
| 16020243882 | `machine-settings.json` | `b0a50fa03fadc13deb2284c839bd1520f3d17593981837d8f868dec8b6fda8b3` |
| 16020243882 | `publish-outputs.txt` | `9ee30dbfa2d6b31840fc2797533fd2447a12120f54fefcd7b8385ee6197e4e35` |
| 16020243882 | `publish.txt` | `6ff49ed4ec08659775c9b2c8eedc024a6025e407288ed12685933cd6aad54b5c` |
| 16020243882 | `toolchain.txt` | `7585c12288275a49a24ede70db0bdefc2acfabaee037315266185fc9a0e6f5f9` |
| 16020243882 | `typescript-compiler.txt` | `e48e0b19f918ebd84833c8263766e859374313027e81b353ffdc919c1386c73f` |
| 16020243882 | `typescript.txt` | `e226e22bcf9b7b57fe0dca1228838df5d48b7b9c6ba1cfae417494a8f7485e27` |
| 16021151747 | `runtime-smoke.json` | `6178db12b04c9c0e59e02329c8806989c6e1cb1688bb634eb073cb23d5d5917e` |
| 16021267712 | `build-outputs.txt` | `90799dc82dc26b575a8668ee085c42f4f811b0b20c5fd9c9762d3b1e67a5f899` |
| 16021267712 | `build-smoke.log` | `9a2cfc104139eb561a4893159f4a6ca0f9cb019575568a6ebbba95df1608c58d` |
| 16021267712 | `compiler.txt` | `750afcabd88b308aa7a0ad89806403d7a17a7166d27ff468dbf4dd7ce1fd6716` |
| 16021267712 | `evaluated-inputs.json` | `6ded338b39ea561bd693300e78dc7e102d5e90a1ebba9625da4132ef4d4ae9f0` |
| 16021267712 | `machine-settings.json` | `a6a9a9b2b15b6fab0b02523cbb631a76d2959693155b6220fc7e7e03ecbbf8b0` |
| 16021267712 | `publish-outputs.txt` | `57e908f92c1ab884bc43e15e531ed67528d91f0756afdda5e265d577dcdb75f1` |
| 16021267712 | `publish.txt` | `bb9395fb8968114078822f4bcfdd09930a24aeb9c1090558be7addd77195c89b` |
| 16021267712 | `toolchain.txt` | `ebdb05a92d69a8185c66bafbef792d90e7e3a7a7e035d5a8afd55f91bdd13fa2` |
| 16021267712 | `typescript-compiler.txt` | `5241917e9e691017f91bd3333150c469a4606456d4b97dc2df81bd5d2094d13f` |
| 16021267712 | `typescript.txt` | `1c059f08cde193f75e075be53a2f954fce7f435633be9a84f741a86fa616efe1` |
| 16020823218 | `runtime-smoke.json` | `114040ebfa513e85dc9fe62b551c8026a7a12f6514dd02d7224c56337f9e8bcc` |
| 16020823218 | `sql-container.json` | `0020657e946307d98e15e9958f2787bbe68a16fd0811cec702e76998e8084e57` |

## Boundary and next increment

G-BOOT for WHMS-00C: PASS, main verified; owner accepted the increment and closeout. Earlier applicable vendor/build/migration tests remain regression requirements. No broader gate promotion: business migration qualification, warehouse permission behavior, transaction safety, rollback, production SQL minimum and deployment remain unverified at their respective gates. No Indotalent feature was ported. `whms-port-feature` remains DRAFT until a real mapped use case is ported. WHMS-01A can begin source inventory and mapping; verify the owner-approved local-only pins before consulting those sources, and route unresolved business policies to the owner. No functional parity PASS from mapping alone.
