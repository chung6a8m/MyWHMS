# WHMS-DEV-03C laptop evidence

## Implementation and executed identities

The implementation used the existing checkout on `codex/whms-dev-03c`. Reviewed base `acaed2dd4bbeb8b6230efeb66b47de4aafb3470b`. Implementation and paired comparison source `ba56d4c3d5567539a3d11a830465cfb7c9591c0f`. The Windows paths use the same `GetFullPath` evaluation before and after the Unix separator correction. ValidateOnly prepared zero artifacts or suites. [Initial impact plan](WHMS-DEV-03C-IMPACT.md) · [Implementation PR](https://github.com/chung6a8m/MyWHMS/pull/39)

| Plan inside the indexed ZIP | Candidate | Executed | Reused | Embedded plan SHA-256 |
| --- | --- | ---: | ---: | --- |
| Initial native plan, `earlier/native-21ee083/impact-plan.json` | `21ee083` | 3 | 0 | `4B73F4E6A2859C2908230E80EA8A003C343276CAC4CAAAA0AA16A92388018DAF` |
| Full execution plan before the Unix fix, `earlier/native-3c2fc05-final/impact-plan.json` | `3c2fc05` | 3 | 0 | `2E139CB4FE54EF8FB216F47D9A078299648B35472DCC53D7D79DB262DE1EFE64` |
| Final plan after the Unix fix, `qualification/impact-plan.json` | `ba56d4c` | 1 | 2 | `5D5C26779C909B354E25EB8386D32300469ACDE15FF8403FB2B221A3A4C34026` |

The final plan covers both the reviewed-base delta and the delta from the full Windows execution at `3c2fc05`. The 63 runtime assertions were newly executed at `ba56d4c`. The inventory and master-data/browser receipts were carried forward at their original tested SHA.

Windows x64, PowerShell 7.7, SDK 10.0.405, .NET and ASP.NET Core 10.0.16, Node v24.23.0, npm 11.21.3, LocalDB 15.0.4382.1, and Chrome 158.0.8127.108. The runtime fixture observed the x64 dotnet process and the HTTP application's exact shared CLR. The selected runs used disposable SQL databases and retained their raw cleanup receipts.

| Obligation | Tested SHA | Result and coverage |
| --- | --- | --- |
| Windows runtime | `ba56d4c3d5567539a3d11a830465cfb7c9591c0f` | 63 passing assertions. Provider routing and rejection, SQL Server fresh and repeat migrations, the four-migration upgrade fixture, authenticated HTTP, SkiaSharp PNG round trip, Magick.NET pixel flip and SQLite in-memory SQL. |
| Current inventory | `3c2fc05eb45800638da8b44b2bdb2b86a5619748` | 19 passing groups on the same LaptopWinX64 candidate as the original runtime and master-data/browser executions. Current-only, historical upgrade NOT_EXECUTED. |
| Current master-data and browser | `3c2fc05eb45800638da8b44b2bdb2b86a5619748` | 213 passing grouped SQL, HTTP, contract and Chrome checks. Current-only, historical upgrade NOT_EXECUTED. |
| Trial and recovery | `ba56d4c3d5567539a3d11a830465cfb7c9591c0f` | Both starts returned HTTP 200 from different process IDs on the same release and database. The release and backup metadata stayed byte-identical. Recovery verified a different release from the same profiled cache entry and reused its mapping on a second request. |
| Historical Default compatibility | Application `4609ccafcf424718c17a11169769c552f1392ed1`, fixture `ba56d4c3d5567539a3d11a830465cfb7c9591c0f` | 37 passing runtime assertions from the original context-v1/manifest-v2 cache entry. The bounded runtime check used its original artifact and provider scope. |

The final v2 receipt rehashed the original inventory and browser evidence and recorded their execution profile as LaptopWinX64. Across the old and final Windows publications, 510 of 512 file hashes were identical. The assembly and debug file differed. Comparison of the assemblies confirmed identical method bodies, embedded resources and managed metadata after normalizing the module ID and two source-path-derived generated names. The Windows SQL/browser harnesses, package assets and migration oracles are identical across this delta. Only the runtime suite was rerun for the final Windows candidate. Its normalized execution receipt SHA-256 is `DA0B134154AE495972B199EDDB6D3E2A6F3271FA116F4D11C4D76921DF9ECDA1`.

## Publication size and package evidence

| Profile | Files | Publication logical bytes | Cache-entry logical bytes | Comparison preparation |
| --- | ---: | ---: | ---: | --- |
| Default | 562 | 836,863,297 | 837,173,550 | MISS; explicit comparison exception |
| LaptopWinX64 | 512 | 195,203,327 | 195,502,492 | HIT; the selected runtime run prepared this key |

LaptopWinX64 saved **641,659,970 logical bytes (76.67%)** on the same source, build drivers and pinned toolchain. It retained the native x64 SkiaSharp, Magick.NET, SQLite and SqlClient assets. The larger Default inventory contains other architectures and platforms, including x86 and ARM64 SkiaSharp symbols and Linux Magick.NET binaries. The laptop x64 SkiaSharp PDB remains in the output. The individual file inventories record the removed and relocated paths.

Both locked targets and both application dependency inventories exclude the three removed FluentMigrator runners and their three unreachable dependencies, `FirebirdSql.Data.FirebirdClient`, `FluentMigrator.Extensions.MySql` and `FluentMigrator.Extensions.Oracle`. All 64 retained Default package versions/content hashes match the pre-cleanup graph. The laptop RID layer contains eight matching package entries with RID-specific asset selection. SqlServer, Postgres and SQLite runners remain in both outputs. The SQL Server assertions verify the retained migration path, including standard SQL Server aliases and dialect variants. The Postgres and SQLite routing assertions exercise registration. Provider-pruning bytes are unmeasured. The paired publication comparison isolates profile selection after provider cleanup.

Default manifest SHA-256 `9F1179616F090496659AA019189250A3E6A13DE3FEA67560A87D4144B0C189D7`. Laptop manifest SHA-256 `50FD430371A31219400B2B0AB6999F1E624729E96DA1786BE371A19243A34660`. Laptop application assembly SHA-256 `C7C66C8055FD82493D3A649C948D5495858DBDFBFBA2B8DC7431B73A425F51D1`.

## Pipeline and retained evidence

The Windows publication verified effective build, intermediate and assets paths, stable laptop locked restore state through npm, the compiler inputs, the generator failure probe, and both machine-local settings exclusions. The laptop Serenity payload regression passed all seven invocations, including cold and warm npm use, projection repair, rejection of a corrupted NuGet payload, and clean reuse after repair. The Default-to-laptop switches used separate assets files and the original package hashes. The script receipts also cover profile case validation, historical missing locks, cache identity changes, RID-less outputs, plan/receipt compatibility and mismatched provenance.

The Owner review archive is `%LOCALAPPDATA%\MyWHMS\Evidence\WHMS-DEV-03C\WHMS-DEV-03C-laptop.zip`. It contains 318 indexed payloads and is 4,798,758 bytes. ZIP SHA-256 `3E354BAE83E0F004F62F05B37099ED1815D52966E6756A71869733A3B7609027`. Its `index.json` records the payload hashes. The payload includes impact plans, raw and normalized receipts, provider and pipeline diagnostics, artifact inventories, runtime observations, trial/recovery proof, and before/after storage snapshots. Storage snapshots include the active checkout, shared caches and scratch, evidence and disposable trial directories. The trial, backup, recovery proof and verified publications remain available for review. Logical observations exclude filesystem links recorded in the snapshots. Allocated bytes, peak occupancy and SSD writes are unavailable.

## Review and hosted checks

Independent static review identified historical provider-test routing, unsupported provider names paired with SQL Server, legacy workload schema handling, v2 manifest lock correlation, missing copies of profile drivers in isolated fixtures and effective restore-path validation. The fixes retained the existing workflow definitions. On `3c2fc05` the Ubuntu CI build produced the expected content but the audit misread a mixed-separator MSBuild path. The correction normalized Unix paths and was exercised by the final Ubuntu build/runtime job. The laptop campaign retained the earlier attempts, the focused negative checks and the trial logging retry.

The four required jobs passed on the implementation head `ba56d4c3d5567539a3d11a830465cfb7c9591c0f`. The documentation delivery and any later authorized merge have separate identities. Owner acceptance is pending. [Source checks](https://github.com/chung6a8m/MyWHMS/actions/runs/48983363644) · [Build and runtime checks](https://github.com/chung6a8m/MyWHMS/actions/runs/48983363609)

The original documentation delivery at `9558b91` updated only `AGENTS.md`, `docs/INDEX.md`, `docs/acceptance/ACCEPTANCE_MATRIX.md`, `docs/acceptance/WHMS-DEV-03C.md`, this evidence record, `docs/engineering/LAPTOP_WORKFLOW.md`, `docs/engineering/WHMS-DEV-03C.md`, `docs/roadmap/INCREMENTS.md` and `docs/roadmap/ROADMAP.md`. The local runtime, publication, dependency and harness inputs keep their executed SHA. [Current PR checks](https://github.com/chung6a8m/MyWHMS/pull/39/checks)

### F39-PROFILE-GATE review fix

C06 now requires a v2 plan and a LaptopWinX64 candidate in the selected evidence suite. Reuse requires a v2 receipt and manifest for the original candidate role. The plan regression passed 47 cases, including rejection of a LaptopWinX64 baseline paired with a Default candidate. The validator rechecked all three archived plans and the original execution and reuse references. This was an evidence check, with zero new runtime or publication executions. The original ZIP and all 318 indexed payload hashes were rechecked. [Round 1 review](https://github.com/chung6a8m/MyWHMS/pull/39#pullrequestreview-6313556903)
