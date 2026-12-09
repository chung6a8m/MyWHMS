# Laptop trial commands

Run from PowerShell 7.4+ on Windows. Every command accepts `-Workspace`. The default is `%LOCALAPPDATA%\MyWHMS\Dev`. Use the same workspace value throughout a trial. Specify `-Instance`, `-Database` and `-Port` on first initialization to choose a separate private LocalDB instance and loopback URL.

| Command | Use |
|---|---|
| `Initialize-Dev.ps1` | Verify toolchain pins and copy a verified Release publish built from the committed source. Cache misses run locked restore, Release build, TypeScript checks and publish. Initialize applies migrations and tests readiness before selecting the release. Set `-NodeDirectory` for a separate pinned Node/npm installation. Repeat calls report the existing release. |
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
| `Get-DevArtifactInventory.ps1` | List exact release, backup and database generation identities, release references, recovery mappings and logical bytes. Proof workspace and log bytes are reported separately. |
| `Prepare-DevRecoveryRelease.ps1 -BackupId <id>` | Verify the retained backup source and rebuild it with the current exact .NET pins. Restore SQL and uploads and probe HTTP in a separate registered workspace and LocalDB instance. Returns the mapping and its `ReplacementRelease` after proof. |
| `Restore-Dev.ps1 -BackupId <id> -RebuiltReleaseId <replacement-id>` | Use an explicitly verified recovery mapping. Recheck the mapping, source, backup and release, then restore into a new generation. For a pending mapped recovery, repeat the same two IDs with `-Recover`. |
| `Reset-Dev.ps1 -WhatIf` | Show the active database affected by reset. |
| `Reset-Dev.ps1` | Retype the current database name to prepare and activate a fresh generation. Run seed separately if wanted. |
| `Clear-DevArtifacts.ps1 -Kind Backup -Id <id> -WhatIf` | Preview exact-ID pruning. Omit `-WhatIf` and retype the ID to remove the item. Release cleanup protects active releases, backup references and both releases named in a recovery mapping. Backup cleanup protects mapped backups and checks that an independently verified compatible backup remains. |

Persistent SQL, uploads and mail are under `data/<database-id>`; logs are in `logs`; `runtime/<release-id>/release.json` describes the publish. Each successful backup has a `backups/<backup-id>/backup.json` manifest. Keep recovery points that match each version you may need. The app and instance run only when used by a command or Start. Build toolchain details and Owner recovery steps are in the [laptop guide](../../docs/guides/LAPTOP-TRIAL-GUIDE.md).

For the current candidate, install the approved exact SDK and both shared runtimes before Update. [OWN-WHMS-DEV02-01](../../docs/decisions/DEV-02-SINGLE-TOOLCHAIN.md), approved 2026-12-09, replaces historical per-source toolchain retention as a standing preproduction requirement with one current exact .NET 10 toolchain.

Start uses the selected release's exact runtime and verifies the version-2 publish inventory for newly built releases. For a historical recovery point, run the inventory, prepare its replacement, and pass the returned replacement ID to Restore. Preparation keeps the old release and backup metadata and stores the independent proof under `recovery-proofs/<replacement-id>`. Its separate LocalDB instance is stopped after proof. Update across different runtime pins prepares the same proof for its safety backup before starting migrations. The pending-operation receipt contains the IDs needed if that update is interrupted.

Initialize and Prepare accept `-CacheRoot` and `-ScratchRoot`, which default to the dedicated `QualificationCache` and `Scratch` directories under `%LOCALAPPDATA%/MyWHMS`. Both paths must be separate from the trial workspace. Use the cache root provided to qualification to reuse a compatible publish. A trial release and its proof each store a separately verified copy. If the historical source cannot build or its recovery proof fails, inspect the task diagnostics, preserve the original backup, and retry preparation after resolving the reported failure.
