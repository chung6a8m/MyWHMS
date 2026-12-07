# WHMS-00C CI evidence after review

Verified on 2026-12-07 at implementation commit `c80f3813765becdbfc37f2f8c5708555a27e7579` in [PR #3](https://github.com/chung6a8m/MyWHMS/pull/3). All four jobs passed in the [foundation smoke run](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973) and [vendor verification run](https://github.com/chung6a8m/MyWHMS/actions/runs/47725863088). This evidence is **CI_VERIFIED** for the WHMS-00C portion of G-BOOT.

The evidence commit records its tested implementation parent. The PR checks record the subsequent documentation-only HEAD. Owner acceptance and verification of the merged revision remain open.

## Jobs and environment

| Job | Result | Job ID |
|---|---|---|
| Build and runtime (windows-2025) | success | [146323922101](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/job/146323922101) |
| Build and runtime (ubuntu-24.04) | success | [146323922406](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/job/146323922406) |
| Verify source (windows-latest) | success | [146323886609](https://github.com/chung6a8m/MyWHMS/actions/runs/47725863088/job/146323886609) |
| Verify source (ubuntu-latest) | success | [146323886942](https://github.com/chung6a8m/MyWHMS/actions/runs/47725863088/job/146323886942) |

Serene.Templates and Serenity/Sergen 10.12.1, .NET SDK 10.0.404, TypeScript MSBuild 7.0.1, Node v24.23.0, and npm 11.21.3. The isolated Windows practice used SQL Server Express LocalDB 17.0.4025.3.

| Published runtime job | Architecture | PowerShell | Framework | SQL engine version | Passing assertions |
|---|---|---|---|---|---|
| windows-2025 | X64 | 7.6.10 | .NET 10.0.15 | 17.0.4025.3 | 37 |
| ubuntu-24.04 | X64 | 7.6.10 | .NET 10.0.15 | 16.0.4305.5 | 37 |

The Windows published runtime uses LocalDB. The Ubuntu published runtime uses a disposable SQL Server 2022 container.

## Results

| Test | Expected | Observed on the tested revision | Result |
|---|---|---|---|
| 00C-BOOT-01 | The schema oracle rejects the baseline before the practice migration. | SQLCMD exited 1 with error 51000, `FoundationProbe table is missing.` | PASS |
| 00C-BOOT-02 | Fresh and upgrade each apply the migration. Repeat preserves history and data. | All three SQL runs passed the schema, history, and data assertions. The schema had a required `nvarchar(80)` label and a single-column int identity primary key. The upgrade kept the language sentinel and the repeat kept the probe sentinel. Migration version `20261207000000` was present exactly once alongside the baseline versions. | PASS |
| 00C-BOOT-03 | Sergen emits the scaffold, server authorization attributes, and client types. Release and the native TypeScript check succeed. | Sergen 10.12.1 emitted 13 module files. The Row, endpoint, and CRUD action attributes matched the fixture, all four ServerTypes existed, and Release and TypeScript succeeded. | PASS |
| 00C-BOOT-04 | The published application builds and runs on Windows and Linux. | Both runners reported 13 published ES modules, zero vendor paths in all four audits, and no generated source or lockfile drift. Both runtime receipts recorded 37 passing assertions covering published login and SQL. | PASS |

Baseline migration versions observed by the practice were `20141103140000`, `20141111113000`, `20160515072600`, `20161029130000`, `20261105120000`.

## Review follow-up

The [independent PR review](https://github.com/chung6a8m/MyWHMS/pull/3#pullrequestreview-6214296322) recorded F3-CLEANUP and F3-EVIDENCE against `f045b92`. The follow-up review checked the cleanup flow and the local SQL receipt. The strict-warning replay exposed an error-masking edge and verified its correction. The original and reported startup error both retained the injected exit 61 with PowerShell `-WarningAction Stop`. Cleanup recorded separate stop and delete failures and left diagnostics in place when registration could not be cleared.

The hosted fault test passed all three scenarios. A failed first drop still reached the second database, a failed stop still reached deletion, and missing proof of deletion blocked diagnostic removal. The hosted real-SQL receipt reported all seven cleanup steps passed and an empty incomplete list. The files below were downloaded and checked against the implementation SHA. This record addresses F3-EVIDENCE.

The fixture covers static server authorization wiring. Warehouse authorization, business workflows, rollback, and minimum production SQL Server qualification are tracked under their respective gates.

## Raw evidence fingerprints

The artifact column records the upload ID. The file paths are relative to the artifact. GitHub retains the uploads for seven days. The observations and file hashes below are the durable record.

| Artifact | File | SHA-256 |
|---|---|---|
| [build-vendor-ubuntu-24.04 (16019777154)](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/artifacts/16019777154) | `build-smoke.log` | `601dbb81013a02c149c2ff61c939e6fc45043baa635462c51cb0b6c9c0b301f7` |
| [build-vendor-ubuntu-24.04 (16019777154)](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/artifacts/16019777154) | `machine-settings.json` | `490a00dd17a40538ca4a8482eeb67808b70bfa17ba1a41371414fdb3266c813c` |
| [build-vendor-windows-2025 (16019269979)](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/artifacts/16019269979) | `build-smoke.log` | `3db933d52af39061b5339bd45ae5463a36b19a3bd9550d26488a9cecade5108f` |
| [build-vendor-windows-2025 (16019269979)](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/artifacts/16019269979) | `machine-settings.json` | `4c12d5afbce731f7f155610cb2aeaaa6fe51cfa483de3cfff4610033586bafc8` |
| [foundation-practice-windows (16019822375)](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/artifacts/16019822375) | `cleanup-faults.log` | `bb8620e6ae6f0f77bc91894a4719bb553767ba26eb277a90b122f4719ea901a7` |
| [foundation-practice-windows (16019822375)](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/artifacts/16019822375) | `foundation-practice.json` | `c71730997e6dbf9cb866d76bc2e6ee125ef2ded3df984aec0ff6749a7ac63cac` |
| [foundation-practice-windows (16019822375)](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/artifacts/16019822375) | `practice.log` | `d2cad39bbcac4461ccc9c010ade51910c5edd99b616c43f43d09035a4dfb29dc` |
| [runtime-sql-ubuntu-24.04 (16020000268)](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/artifacts/16020000268) | `runtime-smoke.json` | `e0445c9f5634881dee0215b6eee8e408257a92a8699fa208d722227fbffecda9` |
| [runtime-sql-windows-2025 (16020055296)](https://github.com/chung6a8m/MyWHMS/actions/runs/47725862973/artifacts/16020055296) | `runtime-smoke.json` | `f7b93b11355410715ea630a0490ab4b46deac792c795e3e135fba3400e121f6d` |
