# WHMS-00B — Application foundation

## Scaffold and toolchain

The application was generated with Serene.Templates 10.12.1 from the signed NuGet.org package. The package SHA-256 is 42CA2585E058FD79EE8B8D5F1C850427990AECB7060CB90E4946801043518FD7. Generation used dotnet new serene -n MyWHMS --DemoModules false. The root solution is MyWHMS.slnx and its application project is src/MyWHMS.Web/MyWHMS.Web.csproj. The template has no generation post-actions.

| Component | Pin |
|---|---|
| .NET SDK | 10.0.404 in global.json |
| .NET and ASP.NET Core runtimes | 10.0.15 in the generated runtime configuration |
| Node and npm | 24.23.0 LTS and 11.21.3 |
| Serenity packages and Sergen | 10.12.1, with Serenity.Extensions 10.12.1.0 |
| TypeScript MSBuild package | 7.0.1, including the native compiler |

NuGet restore uses packages.lock.json in locked mode from the official feed. npm ci uses package-lock.json. The unused Northwind npm entry was removed in line with the template option. DOMPurify was updated from 3.4.18 to 3.5.1 for the reviewed advisory, and the follow-up npm audit reported zero vulnerabilities. [DOMPurify advisory](https://github.com/advisories/GHSA-hrxw-jjj6-2g2j)

## Repeatable build and publish

Run from the solution root using PowerShell 7 and the pinned SDK and Node distribution.

    pwsh -NoProfile -File ./scripts/build/Invoke-BuildSmoke.ps1 -ReportDirectory <new-local-report-directory>

The script restores locked packages and Sergen, runs the client and server generators, checks TypeScript with the bundled compiler, bundles the modules, builds Release, and publishes. The audited inputs and outputs record vendor isolation. The workflow in .github/workflows uses the same script for pull requests. Its GitHub run awaits a pushed candidate.

The generated npm TypeScript convenience script delegates to the restored native compiler through scripts/build/Test-TypeScript.ps1. Run npm run tsc from src/MyWHMS.Web after NuGet and npm restore.

## Database and login smoke

Use a dedicated development SQL Server or LocalDB database. For the Windows smoke, use a newly named LocalDB instance and override Data__Default__ConnectionString and Data__Default__ProviderName in the running process. Use integrated security for LocalDB. Keep connection information and login credentials out of Git. Bind test hosts to loopback and use the template account only for the isolated smoke.

Use dotnet MyWHMS.Web.dll migrate from the publish directory to run the native migration command. The fresh and upgrade checks use separate disposable databases and compare the VersionInfo rows to the expected migration versions. The upgrade fixture uses the native FluentMigrator service configuration with MigrateUp(20161029130000) before running the final app's migration command.

## Local acceptance evidence on 2026-12-07

The candidate is uncommitted in the WHMS-00B worktree based on 0c2878c233ae18fa41d5c467e1d14e2a6823d38e.

| Check | Observed result |
|---|---|
| Worktree with all three vendor trees present | Locked restore, npm ci, Sergen MVC/client/server generation, native TypeScript check, Release build and publish completed. The audit recorded 677 compile-associated inputs, 324 TypeScript build inputs, 151 native compiler file entries and 441 publish inputs with zero vendor paths. The 115 build outputs and 397 publish outputs contained zero vendor paths. The only project library was MyWHMS.Web, and publish contained 13 ES modules. |
| Published localhost login | Anonymous dashboard redirected to sign-in (302). Login returned 200 and issued the authentication cookie. The authenticated dashboard returned 200. |
| Fresh migration and repeat | SQL Server LocalDB 2019 (15.0.4382.1) recorded versions 20141103140000, 20141111113000, 20160515072600, 20161029130000 and 20261105120000. The first smoke assertion expected a truncated version string and was corrected to the 14-digit stored value. Running the native migrate command again preserved all five rows. |
| Upgrade fixture | The fixture applied the first four native migrations to a separate DB. The final app applied version 20261105120000, created the normalized username column and backfilled the existing fixture user. |
| Runtime metadata | Published MyWHMS.Web.runtimeconfig.json contains Microsoft.NETCore.App and Microsoft.AspNetCore.App at 10.0.15 with roll-forward disabled. |

SQL Server LocalDB 2019 was the exercised development engine. Docker's daemon was unavailable on the workstation. The minimum supported SQL Server version and container and Linux deployment qualifications require separate evidence. G-BOOT, G-MIG and G-VENDOR evidence is for the uncommitted candidate and needs a final HEAD before gate PASS.


The separate clean clone replayed 243 unstaged candidate source files, with only the public Serenity vendor snapshot present and no preexisting node_modules or obj directory. Re-running the CI smoke script succeeded with 663 compile-associated records, 324 TypeScript build paths, 151 native TypeScript file entries and 441 publish paths. All four lists contained zero vendor paths. Publishing produced 397 files and 13 ES modules. Starting that published build against a third, empty LocalDB database applied the same five migrations. Anonymous redirect, successful login, authenticated dashboard and the published login ES module returned the expected HTTP statuses. The separately captured upgrade fixture and the clean clone smoke used only named, isolated LocalDB data.

## Machine-local configuration review follow-up on 2026-12-07

The application places the bundled and optional machine-local JSON providers before the host environment and command-line providers. The supported priority from highest to lowest is command line, environment variables, machine-local JSON and bundled defaults. MSBuild sets both copy modes to Never for appsettings*.machine.json, including matching files in subdirectories. The build smoke script rejects machine-local configuration files in build or publish output. [ASP.NET Core configuration provider order](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/?view=aspnetcore-10.0#default-application-configuration-sources)

| Regression check | Observed result |
|---|---|
| Configuration precedence with a synthetic machine JSON file | Before the fix the marker from the file won over both CLI and environment markers. After the fix the harness exited 0 with CLI=args-marker, env=env-marker, and fallback=file-fallback. No database was opened by this harness. |
| MSBuild and artifact check with synthetic JSON files | Before the fix the root machine file evaluated to PreserveNewest for both copies. On the fixed clean clone the root appsettings.machine.json and nested config-fixture/appsettings.Regression.machine.json both evaluated to Never. Both remained present in source. Release build and publish exited 0 with zero machine-local JSON files in either output and zero matching publish inputs. Standard appsettings.json was present in both outputs. |
| Vendor regression | The isolated clone and the real WHMS-00B worktree passed the full build and publish smoke. The worktree had all three vendor trees present and recorded zero vendor paths in the 677 compile-associated, 324 TypeScript build, 151 TypeScript compiler and 441 publish records. |

The synthetic files were created in disposable test directories. The two changes and this evidence are uncommitted. Final-HEAD and hosted CI evidence remain pending.

## PR #2 review follow-up

WHMS-00B is an **IMPLEMENTED_CANDIDATE**. G-BOOT and G-MIG remain **NOT_VERIFIED** pending review of the final-head receipts. The local results above record earlier runs and retain their original revision context.

The project uses one OS-independent NuGet graph on Windows and Linux. The Linux SkiaSharp native package is pinned to `4.156.1` and recorded in `packages.lock.json`. Expect locked restore to leave the lockfile unchanged. Use the pinned Node and npm from `.node-version` and `package.json` for Release builds.

The build smoke runs required generation and bundling as failing build steps, checks for generated source and lockfile drift, and audits inputs and outputs for vendor paths. Run the smoke from a clean commit to use the drift check.

```powershell
$build = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-build-' + [guid]::NewGuid().ToString('N'))
$runtime = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-runtime-' + [guid]::NewGuid().ToString('N'))
dotnet restore MyWHMS.slnx --locked-mode
dotnet build MyWHMS.slnx -c Release --no-restore
./scripts/build/Invoke-BuildSmoke.ps1 -ReportDirectory $build
```

Use PowerShell 7. Run the LocalDB harness on Windows with SQL Server Express LocalDB installed. The container wrapper uses an isolated SQL Server 2022 Developer container and a one-time test credential on a loopback port. Use it on Linux for the Linux runtime check.

```powershell
# Windows with LocalDB
./scripts/build/runtime/Invoke-RuntimeSmoke.ps1 -PublishDirectory (Join-Path $build 'published') -ReportDirectory $runtime
# Linux with Docker
./scripts/build/Invoke-SqlContainerSmoke.ps1 -PublishDirectory (Join-Path $build 'published') -ReportDirectory $runtime
```

The runtime smoke exercises a fresh database, a repeated migration and an upgrade from the previous schema. It records migration and schema assertions, verifies the preserved and backfilled account data, and checks anonymous access, rejected login and authenticated access against the published app. On Linux it also checks that the published SkiaSharp library loads.

GitHub Actions runs from the exact PR head on Windows and Ubuntu. It uploads build/vendor and runtime/SQL receipts separately for seven days. The artifacts include audit files and bounded status and assertion data. The published application files and test credentials stay outside those artifacts. SQL Server minimum version and production container qualification remain open under Q-03 and the deployment increment.

### Structured SQL and machine settings receipts

The runtime receipt records the expected migration IDs and actual VersionInfo rows for the fresh, repeat, baseline and upgrade phases. AppliedOn uses a SQL timestamp without a time zone. Repeat and upgrade identify the earlier phase whose rows must be preserved. The SQL section also records expected and observed table counts, normalized column definitions, index keys and synthetic upgrade fixture fields. The harness retains observations up to the failing assertion and records cleanup separately. Connection strings, login credentials and password fields are excluded.

The build smoke creates synthetic root and nested machine-local JSON fixtures and records the evaluated copy settings and observed build/publish exclusions in machine-settings.json. The fixture checks also confirm that standard appsettings.json is present in both outputs. GitHub Actions uploads the receipt with the build/vendor audits from the same PR revision.
