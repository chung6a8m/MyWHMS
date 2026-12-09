# Laptop trial commands

Run from PowerShell 7.4+ on Windows. Every command accepts `-Workspace`. The default is `%LOCALAPPDATA%\MyWHMS\Dev`. Use the same workspace value throughout a trial. Specify `-Instance`, `-Database` and `-Port` on first initialization to choose a separate private LocalDB instance and loopback URL.

| Command | Use |
|---|---|
| `Initialize-Dev.ps1` | Verify toolchain pins and build from a temporary Git snapshot of the selected commit. Run locked restore, Release build, TypeScript check, publish, migrate and smoke. Set `-NodeDirectory` to select a separate pinned `node.exe` and `npm.cmd`. Repeat calls report the existing release. |
| `Initialize-Dev.ps1 -Update` | Build the current clean, committed checkout and verify a safety backup before migrating. Run after Stop. |
| `Initialize-Dev.ps1 -Recover` | Retry an interrupted first migration after the instance and candidate database ownership can be verified. |
| `Start-Dev.ps1 [-NoBrowser]` | Start or resume the selected release and database. Open the browser after readiness. |
| `Get-DevStatus.ps1` | Check the selected Git SHA, SQL, schema, process, sizes, pending operation and backup ID. |
| `Stop-Dev.ps1 [-Force]` | Drain the app, then stop the private LocalDB instance when safe. Use `-Force` only after graceful shutdown fails. This can interrupt active transactions. |
| `Seed-Demo.ps1 -Profile ReadyToOperate` | Populate a fresh, stopped database. Enter its administrator credential when prompted. Alternate profiles are `MasterDataOnly` and `GoldenScenario`. Use `-CreateScopedUsers` to set passwords for two synthetic warehouse accounts. |
| `Backup-Dev.ps1` | Create a verified SQL and upload checkpoint after Stop. Returns the backup ID. |
| `Restore-Dev.ps1 -BackupId <id>` | Protect current data in a safety backup, restore into a new database, validate and activate. Use `-Start` to start after validation. |
| `Restore-Dev.ps1 -BackupId <id> -Recover` | Explicitly replace an interrupted operation with a compatible recovery point. Inspect Pending and use its SafetyBackup where appropriate. |
| `Restore-Dev.ps1 -BackupId <id> -Recover -RetainUnavailableDatabase` | Authorize restoring while the registered active SQL generation is unavailable. LocalDB must recognize the generation and its registered MDF and LDF paths. Recovery records missing paths and preserves existing files and uploads, then validates and activates a separate generation. If interrupted, retry the same backup ID with `-Recover`. |
| `Restore-Dev.ps1 -BackupId <id> -UseBackupRelease` | Explicitly restore with the retained source release. Use this for a pre-update backup whose schema differs from the current release. |
| `Reset-Dev.ps1 -WhatIf` | Show the active database affected by reset. |
| `Reset-Dev.ps1` | Retype the current database name to prepare and activate a fresh generation. Run seed separately if wanted. |
| `Clear-DevArtifacts.ps1 -Kind Backup -Id <id> -WhatIf` | Preview exact-ID pruning. Omit `-WhatIf` and retype the ID to remove the item. Use `-Kind Release` for an inactive publish with no retained backup referencing it. |

Persistent SQL, uploads and mail are under `data/<database-id>`; logs are in `logs`; `runtime/<release-id>/release.json` describes the publish. Each successful backup has a `backups/<backup-id>/backup.json` manifest. Keep recovery points that match each version you may need. The app and instance run only when used by a command or Start. Build toolchain details and Owner recovery steps are in the [laptop guide](../../docs/guides/LAPTOP-TRIAL-GUIDE.md).

For servicing updates, install the exact SDK and both shared runtimes declared by the selected source before Update. Keep the old runtime pair and SDK while old releases/recovery points or historical qualification builds need them. Start uses the selected release manifest, not the current checkout pin. Do not edit old release metadata, reseed or reset to upgrade. See [WHMS-MAINT-01](../../docs/acceptance/WHMS-MAINT-01.md).
