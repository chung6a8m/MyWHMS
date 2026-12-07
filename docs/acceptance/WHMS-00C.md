# WHMS-00C — Foundation skill practice

WHMS-00C builds on the Serene.Templates 10.12.1 application merged in [PR #2](https://github.com/chung6a8m/MyWHMS/pull/2). The exercise uses a synthetic `FoundationProbe` table in an isolated LocalDB instance and scaffolds into a temporary export of committed application files. The production application carries only its WHMS-00B schema and modules. No Indotalent business workflow is part of this increment.

## Source mapping

Serenity tag `10.12.1` resolves to commit [`1ff34a2e903ae8c06a76a7d2699fe62137633873`](https://github.com/serenity-is/Serenity/tree/1ff34a2e903ae8c06a76a7d2699fe62137633873). The paths below have matching Git blob IDs at that release and in the pinned Serenity vendor snapshot `73606a9739c2dd93298fcb658233842421c6c0a4`. The exercise runs the restored NuGet tool and application assemblies.

| Source path at the release | Use in MyWHMS |
|---|---|
| `src/codegenerator/Commands/GenerateCommand.cs`, `src/codegenerator/Commands/GenerateCommand.Shared.cs` | `dotnet sergen g` takes an explicit connection, table, module, permission, and non-interactive overwrite mode. Sergen reads the isolated project configuration. |
| `src/codegenerator/Generator/EntityCodeGenerator.cs` | `RSU` generates the C# artifacts, modular TypeScript declarations, `.tsx` entry points, and navigation. |
| `src/codegenerator/Templates/Endpoint.scriban`, `src/web/Mvc/Authorization/ServiceAuthorizeAttribute.cs` | The generated service takes its controller permission from the Row and decorates the CRUD actions. The fixture uses the existing `Administration:General` permission. |
| `serene/src/Serene.Web/Modules/Common/AppServices/DataMigrations.cs` | The generated MyWHMS `DataMigrations` registers FluentMigrator and runs tagged `Default` migrations. |
| `common-features/src/extensions/Modules/MigrationUtils/HostMigrationExtensions.cs`, `MigrationAttributeBase.cs` in the same directory | `migrate` accepts a single argument. The 12-digit `MigrationKey` is normalized to a 14-digit SQL version. |

## Reproduce

Use PowerShell 7 on Windows with SQL Server Express LocalDB, ODBC `sqlcmd`, and the pinned SDK and Node/npm versions. From the repository root run the committed tests against a clean HEAD.

```powershell
$report = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-00c-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $report | Out-Null
./tests/foundation/Test-FoundationCleanup.ps1
./tests/foundation/Invoke-FoundationPractice.ps1 -ReportDirectory $report 2>&1 |
    Tee-Object -FilePath (Join-Path $report 'practice.log')
```

The Windows foundation smoke job runs both tests and publishes `cleanup-faults.log`, `foundation-practice.json`, and `practice.log` in the `foundation-practice-windows` artifact. The practice receipt records the exported application HEAD and the SHA-256 of the fixture, runner, cleanup helper, and TypeScript checker. It reports the outcome of each database drop, instance stop and deletion, registration check, and directory cleanup. CI requires the receipt and its inputs to match the selected revision. Build and published runtime regressions run on Windows and Linux and record the tested revision in their artifacts.

## Acceptance checks

The local practice run on 2026-12-07 exported application source from `51e207e155c95681ff1594ff5c795fbe46ffd144` and used the WHMS-00C test candidate. It ran with .NET SDK 10.0.404, .NET and ASP.NET Core 10.0.15, Sergen 10.12.1, Node 24.23.0, npm 11.21.3, and SQL Server LocalDB 2019 (15.0.4382.1). The test command exited 0. The named LocalDB instance and temporary export were removed.

| Test | Expected | Local observation |
|---|---|---|
| `00C-BOOT-01` | An oracle for the new table rejects WHMS-00B before the fixture migration. | `sqlcmd` exited 1 with SQL error 51000, `FoundationProbe table is missing.` |
| `00C-BOOT-02` | Fresh and upgrade migrations create the required schema. A repeat preserves the probe data and the same migration IDs. | All three checks passed. The upgrade kept the synthetic language row. The repeat kept the synthetic probe row. `VersionInfo` contained the five WHMS-00B IDs plus `20261207000000`. The oracle checked an `int` identity primary key and a required `nvarchar(80)` label. |
| `00C-BOOT-03` | The pinned Sergen emits a module with server permissions and generated client types that can be built. | The script found all 13 scaffold files, the Row permission attributes and the controller and CRUD action attributes. Release build finished with 0 errors. The four foundation ServerTypes files existed and the explicit TypeScript check exited 0. |
| `00C-BOOT-04` | The unmodified application still restores, generates, builds, publishes and runs the published SQL/login smoke. | The Windows smoke at `51e207e` passed. The build reported 13 published ES modules, zero vendor paths in all four audits, and no generated source or dependency lock drift. The runtime receipt contained 37 passing assertions, including login and fresh, repeat and upgrade SQL. The PR workflow rechecks this test on its own HEAD. |

The native migration command rejected extra CLI arguments with exit 2, so the fixture uses the process environment. The initial scaffold assertion expected `.ts`. The replay checked the actual 10.12.1 `.tsx` output and generated ServerTypes before bundling. npm emitted a warning about `esbuild` install-script coverage. The pinned build and TypeScript check completed.

## Skill evidence and review

| Skill | Demonstrated scope and lesson |
|---|---|
| `serenity-research` | Versioned API and source comparison above, backed by the observed Sergen and native migration commands. Compare the relevant snapshot blobs to the release before relying on them. |
| `serenity-module` | `00C-BOOT-03` exercises native scaffolding. Compile and generate ServerTypes before the first bundle of a newly scaffolded module. |
| `serenity-migrations` | `00C-BOOT-01` and `00C-BOOT-02` exercise forward migrations. Check `VersionInfo`, actual SQL schema and preserved data together. |
| `serenity-review` | An independent reviewer inspected the fixture and CI diff, compared source blobs with the release, and checked the raw local receipts. Review tightened the singleton primary-key assertion, took migration history from the exercised baseline, added input hashes and a CI revision check, and extended cleanup to the named SQL databases and diagnostic directory. |
| `vendor-refresh` | The initial import exercise is recorded in [WHMS-00A](WHMS-00A.md). The existing source verification workflow supplies regression evidence. |
| `whms-port-feature` | DRAFT until an approved, mapped business use case is ported. The next increment, WHMS-01A, establishes the source mapping. |

The fixture checks static authorization wiring. Warehouse permission behavior, business workflows, migration rollback, and minimum production SQL Server qualification belong to later gates. See the [review follow-up CI receipt](evidence/WHMS-00C-CI.md) for the tested revision, observed results, and artifact hashes. Owner authorized merge of PR #3 at `7b72b1b`; the merge commit is `e1cff3527896942b06347a5fb3f6cfd848c056c6`. See [merge verification record](evidence/WHMS-00C-MERGE.md). [PR #4](https://github.com/chung6a8m/MyWHMS/pull/4) resolved the main CI trigger blocker. The increment is **CLOSED** as of 2026-12-07, with owner acceptance and independent main verification at `e167784e782948ee49aaa2e533c777655d5f03a8`. See [main closeout evidence](evidence/WHMS-00C-MAIN.md) (4/4 jobs, 4/4 scoped acceptance tests, 74/74 runtime assertions, 5/5 ZIP artifacts). Historical local and PR observations above are preserved.
