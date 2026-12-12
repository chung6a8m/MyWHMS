function Assert-Initialized($Dev) {
    if (!$Dev.State.Database -or !$Dev.State.Release) { throw 'Run Initialize-Dev.ps1 before using this workspace.' }
}

function Assert-NoPending($Dev) {
    if ($Dev.State.Pending) { throw "Recovery required for $($Dev.State.Pending.Action). Run Get-DevStatus.ps1 and consult the recovery guide." }
}

function Set-DevPending($Dev, [string]$Action, $Candidate, $Release, [string]$BackupId = '', [string]$SourceBackupId = '',
    [switch]$RetainFailedUpdate, $RetainedUnavailable, $RecoveryMapping) {
    if ($Action -in @('Initialize', 'Reset', 'Restore')) {
        $Dev.State.Candidates = @($Dev.State['Candidates'] | Where-Object { $_ }) + @($Candidate)
    }
    $Dev.State.Pending = @{
        Action = $Action; Candidate = $Candidate; Release = $Release.Id
        SafetyBackup = $BackupId; SourceBackup = $SourceBackupId; RetainFailedUpdate = [bool]$RetainFailedUpdate
        RetainedUnavailable = $RetainedUnavailable
        StartedUtc = [DateTime]::UtcNow.ToString('o')
    }
    if ($RecoveryMapping) {
        $Dev.State.Pending.RecoveryMapping = @{
            BackupId = $RecoveryMapping.BackupId; OriginalRelease = $RecoveryMapping.OriginalRelease
            ReplacementRelease = $RecoveryMapping.ReplacementRelease
            SourceCommit = $RecoveryMapping.SourceCommit; ProofReceiptSha256 = $RecoveryMapping.Proof.ReceiptSha256
        }
    }
    Save-DevWorkspace $Dev
}

function Complete-DevTransition($Dev, $Database, $Release) {
    if ($Database.Id -notin @($Dev.State.Databases | ForEach-Object { $_.Id })) { $Dev.State.Databases += $Database }
    $Dev.State.Candidates = @($Dev.State['Candidates'] | Where-Object { $_ -and $_.Id -ne $Database.Id })
    $receipt = @{ AtUtc = [DateTime]::UtcNow.ToString('o'); PreviousDatabase = $Dev.State.Database
        PreviousRelease = $Dev.State.Release; Operation = $Dev.State.Pending; Database = $Database
        Release = $Release.Id; Commit = $Release.Commit; Migrations = $Release.Migrations }
    $Dev.State.Database = $Database
    $Dev.State.Release = $Release.Id
    $Dev.State.Last = 'STOPPED'
    $Dev.State.Transition = $receipt
    $Dev.State.Pending = $null
    Save-DevWorkspace $Dev
    Write-DevJson (Get-DevFolder $Dev 'state/last-transition.json') $receipt
}

function Initialize-DevWorkspaceState($Dev, [string]$Instance, [string]$Database, [int]$Port) {
    Assert-Name $Instance
    Assert-Name $Database
    Assert-PortFree $Port
    if ($Instance -in (Get-LocalInstances)) { throw 'LocalDB name already in use. Set a different -Instance.' }
    $Dev.State = [ordered]@{
        Version = $script:WorkspaceVersion; Root = $Dev.Root; Repository = $script:Repository
        Owner = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
        Id = [guid]::NewGuid().ToString('N'); Instance = $Instance; DatabaseBase = $Database
        Port = $Port; Registration = $null; Release = $null; Database = $null
        Databases = @(); Candidates = @(); Last = 'NOT_INITIALIZED'; Process = $null; Pending = $null
        Transition = $null; LastActionUtc = $null
    }
    Save-DevWorkspace $Dev
}

function Initialize-Workspace($Dev, $Options) {
    $profile = Get-WhmsBuildProfile ($Options['BuildProfile'] ?? 'Default')
    if ($Options.Specified.ContainsKey('BuildProfile') -and ($Options.Recover -or ($Dev.State -and $Dev.State.Release -and !$Options.Update))) {
        throw 'BuildProfile selects a new trial release. Use -Update to prepare a new release in an initialized workspace.'
    }
    if (!$Dev.State) {
        if ($Options.Recover) { throw 'There is no registered initialization to recover.' }
        Initialize-DevWorkspaceState $Dev $Options.Instance $Options.Database $Options.Port
    }
    foreach ($key in 'Instance','Database','Port') {
        $existing = if ($key -eq 'Database') { $Dev.State.DatabaseBase } else { $Dev.State[$key] }
        if ($Options.Specified.ContainsKey($key) -and $Options[$key] -ne $existing) {
            throw "Workspace already has a different $key. Choose another workspace."
        }
    }
    if ($Options.Recover) { return Resume-DevInitialization $Dev }
    Assert-NoPending $Dev
    if ($Dev.State.Release -and !$Options.Update) { return Get-WorkspaceStatus $Dev }
    if (Get-ManagedProcess $Dev) { throw 'Run Stop-Dev.ps1 before updating.' }
    Assert-PortFree $Dev.State.Port
    $node = $Options.NodeDirectory
    if (!$node -and $Dev.State.Release) { $node = (Get-Release $Dev $Dev.State.Release).Toolchain.NodeDirectory }
    $release = New-DevRelease $Dev $node -CacheRoot $Options['CacheRoot'] -ScratchRoot $Options['ScratchRoot'] -BuildProfile $profile.name
    if ($Dev.State.Database) {
        Invoke-WithLocalOwner $Dev {
            $database = $Dev.State.Database
            Assert-Database $Dev $database
            $previous = Get-Release $Dev $Dev.State.Release
            Assert-Schema $Dev $database $previous
            Assert-Schema $Dev $database $release -AllowSubset
            $backup = New-DevBackup $Dev 'BeforeUpdate'
            $mapping = if ($previous.Toolchain.Runtime -cne $release.Toolchain.Runtime) {
                Prepare-WorkspaceRecoveryRelease $Dev @{
                    BackupId = $backup.Id; NodeDirectory = $node; CacheRoot = $Options['CacheRoot']; ScratchRoot = $Options['ScratchRoot']
                }
            }
            Set-DevPending $Dev 'Update' $database $release $backup.Id -RecoveryMapping $mapping
            Publish-DevCandidate $Dev $database $release
        }
    } else {
        $database = New-DatabaseIdentity $Dev -Initial
        Set-DevPending $Dev 'Initialize' $database $release
        New-LocalOwner $Dev
        Invoke-WithLocalOwner $Dev {
            New-DevDatabase $Dev $database
            Publish-DevCandidate $Dev $database $release
        }
    }
    Get-WorkspaceStatus $Dev
}

function Publish-DevCandidate($Dev, $Database, $Release) {
    Invoke-DevMigration $Dev $database $release
    Test-DevCandidate $Dev $database $release
    Stop-LocalOwner $Dev
    Complete-DevTransition $Dev $database $release
}

function Resume-DevInitialization($Dev) {
    if (!$Dev.State.Pending -or $Dev.State.Pending.Action -ne 'Initialize' -or !$Dev.State.Registration) {
        throw 'No retryable initialization. Preserve this directory for diagnosis and choose a fresh workspace and instance if ownership was never established.'
    }
    Assert-NoMigrationProcess $Dev
    $release = Get-Release $Dev $Dev.State.Pending.Release -Verify
    $database = $Dev.State.Pending.Candidate
    Invoke-WithLocalOwner $Dev {
        Stop-TrialProcess $Dev
        if ((Invoke-DevSql $Dev master "SELECT COALESCE(DB_ID($(Quote-Sql $database.Name)), 0);") -eq '0') {
            New-DevDatabase $Dev $database
        }
        Publish-DevCandidate $Dev $database $release
    }
    Get-WorkspaceStatus $Dev
}

function Start-Workspace($Dev, [switch]$NoBrowser) {
    Assert-NoPending $Dev
    Assert-Initialized $Dev
    $release = Get-Release $Dev $Dev.State.Release -Verify
    $app = Get-ManagedProcess $Dev
    if (!$app) { Assert-PortFree $Dev.State.Port }
    Start-LocalOwner $Dev
    try {
        if ($app) {
            Assert-Database $Dev $Dev.State.Database
            Assert-Schema $Dev $Dev.State.Database $release
            if (!(Test-DevHttp $Dev $app $Dev.State.Port)) { throw 'Existing application is not ready. Inspect logs and Stop before retrying.' }
        } else { Start-TrialProcess $Dev $Dev.State.Database $release $Dev.State.Port }
        $Dev.State.Last = 'READY'
        $Dev.State.LastActionUtc = [DateTime]::UtcNow.ToString('o')
        Save-DevWorkspace $Dev
    } catch {
        $cause = $_
        if (!$app) {
            try { Stop-TrialProcess $Dev; Stop-LocalOwner $Dev }
            catch { Write-Warning "Could not stop failed trial start: $($_.Exception.Message)" }
        }
        $Dev.State.Last = 'FAILED'
        Save-DevWorkspace $Dev
        throw $cause
    }
    if (!$NoBrowser) { Start-Process (Get-TrialUrl $Dev) }
    Get-WorkspaceStatus $Dev
}

function Get-WorkspaceStatus($Dev) {
    if (!$Dev) { return [pscustomobject]@{ Status = 'NOT_INITIALIZED' } }
    $state = $Dev.State
    $app = Get-ManagedProcess $Dev
    $sql = Get-LocalRunning $Dev
    $status = 'NOT_INITIALIZED'
    $release = $null
    $schema = $null
    $connectivity = if ($sql) { 'UNKNOWN' } else { 'STOPPED' }
    $size = $null
    $problem = $null
    if ($state.Release) {
        $status = 'STOPPED'
        try { $release = Get-Release $Dev $state.Release }
        catch { $status = 'FAILED'; $problem = $_.Exception.Message }
    }
    if ($state.Database) {
        try {
            $paths = Get-DatabasePaths $Dev $state.Database
            $size = [long]((Get-Item -LiteralPath @($paths.Mdf,$paths.Ldf) | Measure-Object Length -Sum).Sum)
            if ($sql) {
                Assert-Database $Dev $state.Database
                $connectivity = 'CONNECTED'
                if ($release) { Assert-Schema $Dev $state.Database $release; $schema = 'CURRENT' }
            }
        } catch {
            $problem = $_.Exception.Message
            $status = 'DEGRADED'
        }
    }
    if ($app) {
        if ($schema -eq 'CURRENT' -and (Test-DevHttp $Dev $app $state.Port)) { $status = 'READY' }
        elseif ($state.Last -eq 'STARTING') { $status = 'STARTING' }
        else { $status = 'DEGRADED' }
    } elseif ($state.Last -in @('READY', 'STARTING', 'FAILED')) {
        $status = 'FAILED'
        if (!$problem) { $problem = 'Last start failed or its recorded process has exited. Inspect logs.' }
    }
    if ($state.Pending) { $status = 'RECOVERY_REQUIRED' }
    $backup = Get-DevBackups $Dev | Sort-Object Utc -Descending | Select-Object -First 1
    [pscustomobject]@{
        Status = $status; Workspace = $Dev.Root; WorkspaceId = $state.Id
        Url = Get-TrialUrl $Dev; Release = $state.Release; RuntimeCommit = if ($release) { $release.Commit }
        RepositoryHead = Get-DevHead; RuntimeVersion = if ($release) { $release.Toolchain.Runtime }
        Pid = if ($app) { $app.Id }; StartedUtc = if ($app) { $app.StartTime.ToUniversalTime().ToString('o') }
        Instance = $state.Instance; LocalDbRunning = $sql; Database = if ($state.Database) { $state.Database.Name }
        DatabaseId = if ($state.Database) { $state.Database.Id }; SqlConnectivity = $connectivity; Schema = $schema
        DatabaseBytes = $size; RuntimeBytes = Get-DevDiskBytes (Get-DevFolder $Dev 'runtime')
        LogBytes = Get-DevDiskBytes (Get-DevFolder $Dev 'logs'); BackupBytes = Get-DevDiskBytes (Get-DevFolder $Dev 'backups')
        LatestBackup = if ($backup) { $backup.Id }; LatestBackupUtc = if ($backup) { $backup.Utc }
        Pending = $state.Pending; LastActionUtc = $state.LastActionUtc; Problem = $problem; Logs = Get-DevFolder $Dev 'logs'
    }
}

function Stop-Workspace($Dev, [switch]$Force) {
    Stop-TrialProcess $Dev -Force:$Force
    if ($Dev.State.Registration) { Stop-LocalOwner $Dev }
    $Dev.State.Last = 'STOPPED'
    $Dev.State.LastActionUtc = [DateTime]::UtcNow.ToString('o')
    Save-DevWorkspace $Dev
    Get-WorkspaceStatus $Dev
}

function Invoke-WithLocalOwner($Dev, [scriptblock]$Action) {
    $wasRunning = Get-LocalRunning $Dev
    $previousToken = if ($Dev.State.Process) { $Dev.State.Process.Token }
    try {
        Start-LocalOwner $Dev
        & $Action
    } catch {
        $failure = $_
        try {
            if ($Dev.State.Process -and $Dev.State.Process.Token -cne $previousToken) { Stop-TrialProcess $Dev }
            if (!$wasRunning -and !(Get-ManagedProcess $Dev)) { Stop-LocalOwner $Dev }
        } catch { Write-Warning "Trial cleanup after failure needs attention: $($_.Exception.Message)" }
        throw $failure
    }
}

function Invoke-WorkspaceRestore($Dev, $Options) {
    Assert-Initialized $Dev
    Assert-NoMigrationProcess $Dev
    if ($Options.RetainUnavailableDatabase -and !$Options.Recover) {
        throw 'Use -Recover with -RetainUnavailableDatabase to authorize retaining the inaccessible generation.'
    }
    if ($Dev.State.Pending -and !$Options.Recover) { Assert-NoPending $Dev }
    $rebuilt = $Options['RebuiltReleaseId']
    if ($Options.UseBackupRelease -and $rebuilt) { throw 'Select one of -UseBackupRelease and -RebuiltReleaseId.' }
    $pending = $Dev.State.Pending
    $pendingMapping = if ($pending) { $pending['RecoveryMapping'] }
    if ($pendingMapping -and ($pending.Action -eq 'Restore' -or $Options.BackupId -ceq $pendingMapping.BackupId) -and
        ($Options.BackupId -cne $pendingMapping.BackupId -or $rebuilt -cne $pendingMapping.ReplacementRelease)) {
        throw 'Recovery retry must use the same backup and rebuilt replacement recorded in the pending mapping.'
    }
    $metadata = Get-BackupMetadata $Dev $Options.BackupId
    $releaseId = if ($Options.UseBackupRelease) { $metadata.Release } else { $Dev.State.Release }
    $mapping = if ($rebuilt) { Get-DevRecoveryMapping $Dev $metadata.Id $rebuilt }
    if ($pendingMapping -and $mapping -and $pendingMapping.BackupId -ceq $mapping.BackupId -and
        ($pendingMapping.OriginalRelease -cne $mapping.OriginalRelease -or
        $pendingMapping.SourceCommit -cne $mapping.SourceCommit -or
        $pendingMapping.ProofReceiptSha256 -cne $mapping.Proof.ReceiptSha256)) {
        throw 'The rebuilt recovery mapping provenance differs from the pending operation.'
    }
    $release = if ($rebuilt) { Resolve-DevRecoveryRelease $Dev $metadata.Id $rebuilt } else { Get-Release $Dev $releaseId -Verify }
    if ($Options.UseBackupRelease -and $release.Commit -cne $metadata.Commit) { throw 'Backup release provenance does not match.' }
    $null = Assert-DotNetRuntime $release.Toolchain.Runtime (Get-DevReleaseBuildProfile $release).name
    Invoke-WithLocalOwner $Dev {
        $backup = Read-VerifiedBackup $Dev $Options.BackupId $release
        Stop-TrialProcess $Dev
        $pending = $Dev.State.Pending
        $retainFailedUpdate = $Options.Recover -and $pending -and $Options.BackupId -ceq $pending.SafetyBackup -and
            ($pending.Action -eq 'Update' -or ($pending.Action -eq 'Restore' -and $pending['RetainFailedUpdate'] -and
                $pending.SourceBackup -ceq $Options.BackupId))
        $active = $Dev.State.Database
        $generation = Get-RegisteredRecoveryGeneration $Dev $active
        $activeState = $generation.SqlState
        $retained = $null
        if ($activeState -ne 'ONLINE') {
            $previousRetention = if ($pending -and $pending.Action -eq 'Restore') { $pending['RetainedUnavailable'] }
            $retry = $Options.Recover -and $previousRetention -and $pending.SourceBackup -ceq $backup.Id -and
                $previousRetention.Database.Id -ceq $active.Id -and $previousRetention.Database.Name -ceq $active.Name
            if ($activeState -notin @('OFFLINE', 'RECOVERY_PENDING', 'SUSPECT', 'RESTORING', 'EMERGENCY')) {
                throw "The registered database is $activeState. Wait for LocalDB to finish recovery and retry."
            }
            if (!$retainFailedUpdate -and !$retry -and !$Options.RetainUnavailableDatabase) {
                throw "The active database is $activeState. Use -Recover -RetainUnavailableDatabase to retain it and restore a verified backup separately."
            }
            $retained = $generation
            $retained.PreviousOperation = if ($retry) {
                $previousRetention.PreviousOperation
            } elseif ($pending) { $pending.Action }
            if (!$retainFailedUpdate) {
                Write-Warning "The active database is $activeState. Retaining its existing files and uploads without a new safety backup."
            }
        }
        $safetyId = if ($retainFailedUpdate) {
            if ($activeState -eq 'ONLINE') { Assert-Database $Dev $active }
            Write-Warning 'Using the verified pre-update backup. The interrupted database generation will be retained.'
            $Options.BackupId
        } elseif (!$retained) { (New-DevBackup $Dev 'BeforeRestore').Id } else { '' }
        $database = New-DatabaseIdentity $Dev
        Set-DevPending $Dev 'Restore' $database $release $safetyId $backup.Id -RetainFailedUpdate:$retainFailedUpdate `
            -RetainedUnavailable $retained -RecoveryMapping $mapping
        Restore-DevCandidate $Dev $backup $database $release
        Test-DevCandidate $Dev $database $release
        Stop-LocalOwner $Dev
        Complete-DevTransition $Dev $database $release
    }
    if ($Options.Start) { Start-Workspace $Dev -NoBrowser }
    else { Get-WorkspaceStatus $Dev }
}

function Invoke-WorkspaceReset($Dev, $Options) {
    Assert-NoPending $Dev
    Assert-Initialized $Dev
    $database = $Dev.State.Database
    $paths = Get-DatabasePaths $Dev $database
    $description = "Prepare an empty migrated database on '$($Dev.State.Instance)'. Preserve '$($database.Name)', '$($paths.Mdf)', '$($paths.Ldf)', '$($paths.Upload)' and all backups in '$($Dev.Root)'."
    if ($Options.DryRun) { return $description }
    Write-Host $description
    $confirm = $Options.ConfirmDatabase
    if (!$confirm) { $confirm = Read-Host "Type $($database.Name) to continue" }
    if ($confirm -cne $database.Name) { throw 'Reset cancelled: database name did not match.' }
    $release = Get-Release $Dev $Dev.State.Release -Verify
    Invoke-WithLocalOwner $Dev {
        Stop-TrialProcess $Dev
        $backup = New-DevBackup $Dev 'BeforeReset'
        $candidate = New-DatabaseIdentity $Dev
        Set-DevPending $Dev 'Reset' $candidate $release $backup.Id
        Assert-FreeSpace $Dev 256MB
        New-DevDatabase $Dev $candidate
        Invoke-DevMigration $Dev $candidate $release
        Test-DevCandidate $Dev $candidate $release
        Stop-LocalOwner $Dev
        Complete-DevTransition $Dev $candidate $release
    }
    Get-WorkspaceStatus $Dev
}

function Get-WorkspaceArtifactInventory($Dev) {
    Assert-Initialized $Dev
    $mappings = @(Get-DevRecoveryMappings $Dev)
    $backups = @(Get-DevBackups $Dev -Strict | ForEach-Object {
        [ordered]@{ Id = $_.Id; Release = $_.Release; Commit = $_.Commit; Schema = $_.Schema
            Bytes = Get-DevDiskBytes (Get-BackupFolder $Dev $_.Id); Utc = $_.Utc
            Mapped = $_.Id -in @($mappings | ForEach-Object BackupId) }
    })
    $runtime = Get-DevFolder $Dev 'runtime'
    $releases = @(foreach ($folder in Get-ChildItem -LiteralPath $runtime -Directory -Force) {
        Assert-PlainPath $folder.FullName
        if ($folder.Name -cnotmatch '^[0-9a-f]{32}$') { continue }
        $release = if (Test-Path -LiteralPath (Join-Path $folder.FullName 'release.json')) { Get-Release $Dev $folder.Name }
        [ordered]@{ Id = $folder.Name; Bytes = Get-DevDiskBytes $folder.FullName
            State = if ($release) { 'PUBLISHED' } else { 'STAGED' }; Commit = if ($release) { $release.Commit }
            Runtime = if ($release) { $release.Toolchain.Runtime }; Active = $folder.Name -ceq $Dev.State.Release
            BackupIds = @($backups | Where-Object Release -CEQ $folder.Name | ForEach-Object Id)
            MappedBackupIds = @($mappings | Where-Object ReplacementRelease -CEQ $folder.Name | ForEach-Object BackupId) }
    })
    $generations = @(foreach ($database in @($Dev.State.Databases) + @($Dev.State['Candidates'] | Where-Object { $_ })) {
        $paths = Get-DatabasePaths $Dev $database
        [long]$sql = 0
        foreach ($path in $paths.Mdf, $paths.Ldf) {
            if (Test-Path -LiteralPath $path -PathType Leaf) { $sql += (Get-Item -LiteralPath $path).Length }
        }
        [ordered]@{ Id = $database.Id; Name = $database.Name; Active = $database.Id -ceq $Dev.State.Database.Id
            SqlFileBytes = $sql; UploadBytes = Get-DevDiskBytes $paths.Upload }
    })
    [ordered]@{ Status = 'INVENTORIED'; Workspace = $Dev.Root; WorkspaceId = $Dev.State.Id; ByteUnit = 'logical file length'
        Releases = $releases; Backups = $backups; Generations = $generations; RecoveryMappings = $mappings
        LogBytes = Get-DevDiskBytes (Get-DevFolder $Dev 'logs')
        RecoveryProofBytes = Get-DevDiskBytes (Get-DevFolder $Dev 'recovery-proofs')
        RecoveryMappingBytes = Get-DevDiskBytes (Get-DevFolder $Dev 'recovery-mappings') }
}

function Clear-WorkspaceArtifacts($Dev, $Options) {
    Assert-NoPending $Dev
    Assert-Initialized $Dev
    Assert-Id $Options.Id
    $inventory = @(Get-DevBackups $Dev -Strict)
    $mappings = @(Get-DevRecoveryMappings $Dev)
    if ($Options.Kind -eq 'Release') {
        if ($Options.Id -eq $Dev.State.Release -or $Options.Id -in @($inventory | ForEach-Object { $_.Release }) -or
            $Options.Id -in @($mappings | ForEach-Object { $_.ReplacementRelease; $_.OriginalRelease })) {
            throw 'The release is active or referenced by a retained backup.'
        }
        $folder = Get-DevFolder $Dev "runtime/$($Options.Id)"
        $releaseFile = Join-Path $folder 'release.json'
        if (Test-Path -LiteralPath $releaseFile) { $null = Get-Release $Dev $Options.Id }
        else {
            $stage = Read-DevJson (Join-Path $folder 'build.json')
            if ($stage.Id -cne $Options.Id -or $stage.WorkspaceId -cne $Dev.State.Id) { throw 'Unregistered build stage.' }
        }
    } else {
        if ($Options.Id -in @($mappings | ForEach-Object BackupId)) {
            throw 'The backup is referenced by a verified trial recovery mapping.'
        }
        $target = @($inventory | Where-Object Id -ceq $Options.Id)
        if ($target.Count -ne 1 -or $inventory.Count -lt 2) { throw 'Cannot remove an unregistered or sole backup.' }
        $folder = Get-BackupFolder $Dev $Options.Id
    }
    $null = @(Get-DevInventory $folder)
    $description = "Remove $folder ($(Get-DevDiskBytes $folder) bytes)."
    if ($Options.DryRun) { return $description }
    Write-Host $description
    $confirmation = $Options.ConfirmId
    if (!$confirmation) { $confirmation = Read-Host 'Retype the artifact ID to confirm' }
    if ($confirmation -cne $Options.Id) { throw 'Cleanup cancelled.' }
    if ($Options.Kind -eq 'Backup') {
        # Prove a remaining compatible backup is intact before deleting this one.
        $release = Get-Release $Dev $Dev.State.Release
        $kept = $inventory | Where-Object { $_.Id -ne $Options.Id -and
            ($_.Schema -join ',') -ceq ($release.Migrations -join ',') } | Sort-Object Utc -Descending | Select-Object -First 1
        if (!$kept) { throw 'No other compatible backup will remain.' }
        $wasRunning = Get-LocalRunning $Dev
        Start-LocalOwner $Dev
        try { $null = Read-VerifiedBackup $Dev $kept.Id $release }
        finally { if (!$wasRunning) { Stop-LocalOwner $Dev } }
    }
    Remove-Item -LiteralPath $folder -Recurse -Force
}

function Invoke-DevCommand {
    param([string]$Command, [string]$Workspace, [hashtable]$Options = @{})
    $dev = Enter-DevWorkspace $Workspace -Create:($Command -eq 'Initialize')
    if (!$dev) {
        if ($Command -in @('Status','Stop')) { return Get-WorkspaceStatus }
        throw 'Workspace is not initialized. Run Initialize-Dev.ps1.'
    }
    try {
        switch ($Command) {
            'Initialize' { Initialize-Workspace $dev $Options }
            'Start' { Start-Workspace $dev -NoBrowser:$Options.NoBrowser }
            'Stop' { Stop-Workspace $dev -Force:$Options.Force }
            'Status' { Get-WorkspaceStatus $dev }
            'Inventory' { Get-WorkspaceArtifactInventory $dev }
            'Backup' {
                Assert-NoPending $dev
                Assert-Initialized $dev
                if (Get-ManagedProcess $dev) { throw 'Run Stop-Dev.ps1 before Backup-Dev.ps1 to quiesce database and uploads.' }
                Start-LocalOwner $dev
                try { New-DevBackup $dev 'Manual' } finally { Stop-LocalOwner $dev }
            }
            'Restore' { Invoke-WorkspaceRestore $dev $Options }
            'PrepareRecovery' { Prepare-WorkspaceRecoveryRelease $dev $Options }
            'Reset' { Invoke-WorkspaceReset $dev $Options }
            'Seed' { Invoke-WorkspaceSeed $dev $Options }
            'Cleanup' { Clear-WorkspaceArtifacts $dev $Options }
            default { throw 'Unknown trial command.' }
        }
    } finally { $dev.Lock.Dispose() }
}
