# WHMS-MAINT-01 — .NET 10 Servicing Update

Owner authorization: 2026-12-09, independent PR from main `4dfd1d1f0932cdaaf45a4965bfc5cf0ff893708e`, no automatic merge. Microsoft released SDK 10.0.405 and shared runtimes 10.0.16 on 2026-12-08 ([official .NET 10 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)). This is a servicing-only change within net10.0. **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED) — 2026-12-09.** See [closeout](evidence/WHMS-MAINT-01-CLOSEOUT.md) and [evidence index](evidence/WHMS-MAINT-01-EVIDENCE.md). No deployment PASS is claimed.

## Subsequent development policy — 2026-12-09

After this closeout, the Owner approved [OWN-WHMS-DEV02-01](../decisions/DEV-02-SINGLE-TOOLCHAIN.md): DEV-02 uses one current exact .NET 10 toolchain for preproduction builds and need not preserve every historical source's SDK/runtime. The selected-source pin rules and side-by-side installation steps below describe the **historical MAINT-01 qualification**, not a standing requirement for future DEV-02 cache design. Existing scripts still implement those earlier checks until DEV-02B adapts them. Original tested SHAs, versions, archive hashes, cross-runtime results and acceptance remain unchanged. General evidence reuse follows [Impact-based Incremental Requalification](../engineering/INCREMENTAL_REQUALIFICATION.md); future current-toolchain rebuilds need their own provenance and affected checks.

## Scope and source mapping

| Contract | Implementation |
|---|---|
| Exact non-preview SDK | [global.json](../../global.json): 10.0.405, disable roll-forward |
| Exact framework-dependent web runtime | [MyWHMS.Web.csproj](../../src/MyWHMS.Web/MyWHMS.Web.csproj): 10.0.16, Disable, net10.0 |
| Build and publish proof | [ToolchainPins](../../scripts/build/ToolchainPins.ps1), [build smoke](../../scripts/build/Invoke-BuildSmoke.ps1), [negative checks](../../tests/foundation/Test-ToolchainPins.ps1); check selected source pins, actual SDK, installed framework pair, build and publish runtimeOptions, retain toolchain-pins.json |
| Executed framework proof | [Runtime fixture](../../scripts/build/runtime/RuntimeFixture.cs), [runtime smoke](../../scripts/build/runtime/Invoke-RuntimeSmoke.ps1); run using the app runtimeconfig and depsfile, check observed Environment.Version and loaded ASP.NET Core shared framework directory |
| CI | [Existing Windows/Linux workflow](../../.github/workflows/whms-00b-smoke.yml) uses global.json, invokes negative checks and preserves logs/receipts; no new jobs or branch-policy change |
| DEV | [DevRuntime](../../scripts/dev/DevRuntime.ps1) derives SDK/runtime from selected Git snapshot, checks both installed frameworks, validates published runtimeconfig before recording candidate; Start and restore use retained release's runtime metadata |
| Deployment | [Architecture](../architecture/DEPLOYMENT_ARCHITECTURE.md), [runtime contract](../engineering/WHMS-06B-RUNTIME.md); framework-dependent host needs both exact shared runtimes, not SDK/Node |

No business code, migration, vendor snapshot, npm/NuGet package or lockfile change. Microsoft.Data.Sqlite 10.0.15 is an independently versioned NuGet dependency, not a shared-framework pin; it remains unchanged with the existing lockfile. Test fixtures targeting net10.0 execute with the published application's runtimeconfig/depsfile in the qualification harness; do not duplicate or replace historical pins in archived baselines. The new build checks read pins from the actual selected source (including historical archived sources). Historical receipts and owner-accepted gates are unchanged. No production deployment or production qualification is included.

## Acceptance and evidence

The six rows below define the qualification contract. The Owner-accepted result is PASS for MAINT-01–06 on the incremental evidence basis recorded in the closeout. Evidence reuse is bound to its actual tested SHA; do not relabel older receipts as fresh runtime proof.

| ID | Required qualification | Evidence |
|---|---|---|
| MAINT-01 | Strict SDK/runtime config, negative tests reject drift | Source review; Test-ToolchainPins log, toolchain-pins.json with exact SDK and both frameworks |
| MAINT-02 | Locked restore, Release build, Serenity generation, TypeScript, publish, unchanged package locks, no vendor or machine settings | Windows and Linux CI raw build/audit receipts |
| MAINT-03 | Executed .NET and ASP.NET Core 10.0.16, fresh/repeat/legacy-upgrade migration and HTTP smoke | Windows LocalDB and Linux disposable SQL container runtime-smoke.json, actual shared frameworks, SQL receipt and HEAD |
| MAINT-04 | Full business/security, concurrency, rollback, recovery, Golden Business Scenario, browser and session regression | Reuse WHMS-06A qualification and WHMS-UX-01 candidate harness; independent persisted SQL, browser receipts and exact provenance |
| MAINT-05 | Existing 10.0.15 trial upgraded to 10.0.16, preserved data and restart/recovery | Windows disposable cross-version workspace: prior and new release IDs, same database ID and independent SQL facts, verified safety backup, migration set, upload SHA-256, Stop/Start, continue documents and actual staged restore |
| MAINT-06 | Linux published artifact and native smoke; no production activation | Linux CI raw receipts; production native systemd/Caddy and actual target qualification remain NOT_VERIFIED |

## Requalification runbook

**Historical MAINT-01 procedure.** For future DEV-02 work apply the subsequent-policy notice above and its implementation boundary.

Install SDK 10.0.405 with both shared runtimes 10.0.16 **alongside** SDK 10.0.404 and shared runtimes 10.0.15 for historical baseline builds and retained trial releases. Check `dotnet --list-sdks`, `dotnet --list-runtimes`, then `dotnet --version` in the candidate root. No preview or roll-forward override. Keep the existing Node/npm, Serenity and SQL pins. Use clean committed sources and fresh external evidence directories. Do not run destructive or failure-injection scenarios against the Owner's real trial workspace.

Run `./tests/foundation/Test-ToolchainPins.ps1`, then the existing `./scripts/build/Invoke-BuildSmoke.ps1 -Qualification -ReportDirectory <fresh-directory>`. Use that publish for `./scripts/build/runtime/Invoke-RuntimeSmoke.ps1 -PublishDirectory <publish> -ReportDirectory <fresh-directory>` on Windows or `./scripts/build/Invoke-SqlContainerSmoke.ps1` with the same arguments on Linux. Record exact HEAD, version receipts, hashes and failures before cleanup. Reuse `./tests/qualification/Invoke-Whms05R.ps1 -Increment WHMS-06A -ReportDirectory <fresh-directory>` on Windows; it uses exact pinned archived baseline builds and independent business/browser checks. Run `./tests/session/Invoke-SessionHttp.ps1 -ApplicationDirectory <candidate-publish> -ReportDirectory <fresh-directory> -ExpectedHead <candidate-sha> -Browser` and the session provenance checks. Do not silently skip failed or missing suites.

### Cross-version trial evidence

In an isolated checkout/workspace, initialize the committed pre-maintenance base with 10.0.404/10.0.15 and a unique LocalDB instance/port. Use explicit `-Workspace` on every DEV command. Seed synthetic ReadyToOperate, create and save Draft and Confirmed documents, a posted transaction and attachment, and record their identities/revisions plus SQL ledger, balance, valuation, reservations, migration versions and upload SHA-256. Stop, create verified backup and retain its ID. Switch the same clean checkout to the candidate commit (repository path unchanged). Confirm exact new SDK/runtime pair; run `Initialize-Dev.ps1 -Workspace <disposable> -Update` and verify the automatic BeforeUpdate backup, unchanged database identity and new release/toolchain. Start, inspect persisted SQL and application/HTTP/browser results, finish the saved documents without duplicate effects. Stop and start from a fresh PowerShell process, verify unchanged committed data and new facts. Use separate disposable failure scenarios to verify update rejection when prerequisites are missing and build/migration fails, and actual staged restore of the pre-update backup with its retained compatible release (keep distinct newer generation). Reuse Test-DevLifecycle, Test-DevBusiness, Test-DevOfflineRecovery and Test-DevBuildProvenance where their disposable-target preconditions apply. No Reset/Seed on the existing workspace. Do not replace its database or delete old backups; keep both framework versions. Record actual evidence, not just commands or assertions without execution.

## PR #29 remediation and evidence reuse

The shared build, runtime smoke and DEV publish guard requires `Disable` in `runtimeOptions` and permits an explicit `Disable` on each exact framework reference. .NET 10 applies framework-level settings after the configuration defaults and rejects mixing modern `rollForward` with `applyPatches` or `rollForwardOnNoCandidateFx`, even when the properties occur on different framework references. [Pinned host implementation](https://github.com/dotnet/runtime/blob/v10.0.16/src/native/corehost/runtime_config.cpp)

For MAINT-05, run [Test-DevCrossVersionFilesystem](../../tests/dev/Test-DevCrossVersionFilesystem.ps1) with a new disposable baseline workspace, its unique `Trial_<guid>` instance, the baseline SHA and host directory, a synthetic admin credential, and a fresh external report directory. Run it from the committed candidate checkout with the candidate SDK and exact Node/npm on `PATH`. The test seeds once on 10.0.15, creates two synthetic persistent upload files at different points, and uses ordinary DEV Update, Stop, Start and Restore commands. Compare the independently read filesystem bytes, direct SQL balances, ledger reconciliation and release provenance at each checkpoint. This establishes filesystem persistence and recovery for DEV-managed uploads. The fixture writes directly under the registered upload root.

| Changed paths or reviewed area since `7b9c53dbc883` | Behavioral impact | Gates and qualification |
|---|---|---|
| `scripts/build/ToolchainPins.ps1` | Shared guard now rejects per-framework roll-forward and incompatible legacy properties. Build, runtime smoke and DEV preparation consume it. | MAINT-01–03, MAINT-05–06. Rerun pin and PATH regressions, build/publish, runtime smoke, DEV release preparation and provenance. |
| `tests/foundation/Test-ToolchainPins.ps1`, `tests/dev/Test-DevCrossVersionFilesystem.ps1` | Added targeted guard regressions and a disposable filesystem and SQL qualification journey. | MAINT-01 and MAINT-05. Execute negative cases and the cross-version journey on the final revision. |
| `docs/acceptance/WHMS-MAINT-01.md` | Documents the guard policy, test mapping and evidence reuse. | MAINT-01–06. Bind supplemental evidence and CI to the final SHA. |
| Application and business sources, authorization, domain invariants, migrations, generated sources | No changes in these paths. | MAINT-04. Reuse the reviewed WHMS-06A groups, Golden Business Scenario and session evidence by their recorded SHA and artifact fingerprints. |
| Backup, restore, update implementation | No changes in these paths. | MAINT-05. Reuse reviewed offline recovery and update/restore fault cases. Rerun the filesystem scenario and reconcile its SQL independently. |
| CI workflows, dependency locks and vendor snapshots | No changes in these paths. | MAINT-02, MAINT-03 and MAINT-06. Rerun all four existing hosted jobs on the final SHA. Reuse historical publishes only after validating their source and inventory. |

The reviewed archive is `WHMS-MAINT-01-7b9c53dbc883-raw-evidence.zip` (SHA-256 `c81f9b74da14b2a7bfc99baec0832ebf9fa1993f168e17ca585b373d9a0e0e5e`). The [independent review](https://github.com/chung6a8m/MyWHMS/pull/29#pullrequestreview-6258457236) records the two-run provenance for WHMS-06A and the reviewed-HEAD CI results. The remediation supplement indexes these receipts separately from final-HEAD executions.

## Closeout boundary

Independent review round 2 and explicit Owner acceptance completed on 2026-12-09. Merge `1af98abf1d0dd4c6066697f10efdf1e033a1c1c3` matches the reviewed Git tree `837209e1ecf8c0f6e277c98e3b32c38edd3a6677` at `7de5454f9e2b3f513945d3224264dc0717c3089c`. MAINT-01/02/03/06 and targeted MAINT-05 executed on final HEAD; MAINT-04 and unaffected DEV receipts reused from `7b9c53dbc88338d3a964f0567f9044978a9d1cd8` on the documented impact basis. PR CI 4/4 PASS. Main CI PASS (4/4 hosted jobs at merge commit). See [closeout](evidence/WHMS-MAINT-01-CLOSEOUT.md) and [evidence index](evidence/WHMS-MAINT-01-EVIDENCE.md) for limitations, archive digests and test execution boundaries. No full WHMS-06A rerun. G-DEPLOY stays NOT_VERIFIED.
