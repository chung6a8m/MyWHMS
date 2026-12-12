function Get-DevRecoveryMappingPath($Dev, [string]$BackupId, [string]$ReleaseId, [switch]$CreateParent) {
    Assert-Id $BackupId
    Assert-Id $ReleaseId
    Join-Path (Get-DevFolder $Dev "recovery-mappings/$BackupId" -Create:$CreateParent) "$ReleaseId.json"
}

function Get-DevRecoveryMapping($Dev, [string]$BackupId, [string]$ReleaseId) {
    $path = Get-DevRecoveryMappingPath $Dev $BackupId $ReleaseId
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) {
        throw 'Recovery is blocked: no verified mapping for this backup and rebuilt release.'
    }
    $mapping = Read-DevJson $path
    if ($mapping['Version'] -ne 1 -or $mapping['Result'] -cne 'VERIFIED' -or
        $mapping['WorkspaceId'] -cne $Dev.State.Id -or $mapping['BackupId'] -cne $BackupId -or
        $mapping['ReplacementRelease'] -cne $ReleaseId -or $mapping['OriginalRelease'] -ceq $ReleaseId) {
        throw 'Invalid trial recovery mapping identity.'
    }
    Assert-Id $mapping['OriginalRelease']
    $mapping
}

function Get-DevRecoveryMappings($Dev) {
    $root = Get-DevFolder $Dev 'recovery-mappings'
    if (!(Test-Path -LiteralPath $root)) { return }
    foreach ($folder in Get-ChildItem -LiteralPath $root -Directory -Force) {
        Assert-PlainPath $folder.FullName
        Assert-Id $folder.Name
        foreach ($file in Get-ChildItem -LiteralPath $folder.FullName -File -Filter '*.json' -Force) {
            Get-DevRecoveryMapping $Dev $folder.Name $file.BaseName
        }
    }
}

function Resolve-DevRecoveryRelease($Dev, [string]$BackupId, [string]$ReleaseId) {
    $mapping = Get-DevRecoveryMapping $Dev $BackupId $ReleaseId
    $backup = Get-BackupMetadata $Dev $BackupId
    $backupPath = Join-Path (Get-BackupFolder $Dev $BackupId) 'backup.json'
    $original = Get-Release $Dev $backup.Release
    $originalPath = Get-DevFolder $Dev "runtime/$($original.Id)/release.json"
    if ($backup.Release -cne $mapping.OriginalRelease -or $backup.Commit -cne $mapping.SourceCommit -or
        $original.Commit -cne $mapping.SourceCommit -or $backup.BackupSha256 -cne $mapping.SqlBackupSha256 -or
        (Get-FileHash -LiteralPath $backupPath).Hash -cne $mapping.BackupManifestSha256 -or
        (Get-FileHash -LiteralPath $originalPath).Hash -cne $mapping.OriginalReleaseManifestSha256) {
        throw 'Historical recovery source, backup or original release provenance changed.'
    }
    $replacementPath = Get-DevFolder $Dev "runtime/$ReleaseId/release.json"
    if (!(Test-Path -LiteralPath $replacementPath -PathType Leaf) -or
        (Get-FileHash -LiteralPath $replacementPath).Hash -cne $mapping.ReplacementReleaseManifestSha256) {
        throw 'The verified replacement release manifest is missing or changed.'
    }
    $release = Get-Release $Dev $ReleaseId -Verify
    $schema = $backup.Schema -join ','
    if ($release['Version'] -ne 2 -or $release.Commit -cne $original.Commit -or
        $release.Source.PublishManifestSha256 -cne $mapping.PublishManifestSha256 -or
        $release.BuildContext.key -cne $mapping.EffectiveBuildKey -or
        ($original.Migrations -join ',') -cne $schema -or ($release.Migrations -join ',') -cne $schema -or
        ($mapping.Schema -join ',') -cne $schema) {
        throw 'The rebuilt release source, effective context or migration schema is incompatible with the mapped backup.'
    }
    $pins = (Get-QualificationOverlay $script:Repository $release.Commit (Get-DevHead)).effective
    if ($release.Toolchain.Runtime -cne $pins.runtime -or $release.Toolchain.Sdk -cne $pins.sdk) {
        throw 'Recovery is blocked: prepare a fresh rebuild for the current exact toolchain.'
    }
    $proofPath = Get-DevFolder $Dev "recovery-proofs/$ReleaseId/recovery-proof.json"
    if (!(Test-Path -LiteralPath $proofPath -PathType Leaf) -or
        (Get-FileHash -LiteralPath $proofPath).Hash -cne $mapping.Proof.ReceiptSha256) {
        throw 'The isolated recovery proof receipt is missing or changed.'
    }
    $proof = Read-DevJson $proofPath
    if ($proof.Status -cne 'PASS' -or $proof.BackupId -cne $BackupId -or $proof.ReplacementRelease -cne $ReleaseId -or
        $proof.WorkspaceId -cne $mapping.Proof.WorkspaceId -or $proof.WorkspaceId -ceq $Dev.State.Id -or
        $proof.Instance -ceq $Dev.State.Instance -or $proof.Facts -cne $backup.Facts -or ($proof.Schema -join ',') -cne $schema) {
        throw 'The isolated recovery proof does not match the mapped backup and replacement.'
    }
    $release
}

function Invoke-DevRecoveryProof($Dev, $Backup, $Replacement) {
    $backupWorkspace = $Dev
    $proofRoot = Get-DevFolder $Dev 'recovery-proofs' -Create
    $proofPath = Join-Path $proofRoot $Replacement.Id
    $proof = Enter-DevWorkspace $proofPath -Create
    try {
        if ($proof.State) { throw 'The isolated proof workspace is already registered.' }
        $instance = 'TrialProof_' + [guid]::NewGuid().ToString('N')
        Initialize-DevWorkspaceState $proof $instance 'TrialProof' (Get-ProbePort)
        $copy = [ordered]@{} + $Replacement
        $copy.WorkspaceId = $proof.State.Id
        $releaseRoot = Get-DevFolder $proof "runtime/$($copy.Id)" -Create
        $publish = Get-ReleaseFolder $Dev $Replacement
        $null = Copy-QualifiedPublish $publish (Join-Path $releaseRoot 'published') $copy.Commit $copy.BuildContext
        [IO.File]::Copy((Get-DevFolder $Dev "runtime/$($copy.Id)/publish-provenance.json"),
            (Join-Path $releaseRoot 'publish-provenance.json'))
        Write-DevJson (Join-Path $releaseRoot 'release.json') $copy
        $copy = Get-Release $proof $copy.Id -Verify
        $database = New-DatabaseIdentity $proof -Initial
        Set-DevPending $proof 'Restore' $database $copy -SourceBackupId $Backup.Id
        New-LocalOwner $proof
        $receipt = Invoke-WithLocalOwner $proof {
            $verified = Read-VerifiedBackup $backupWorkspace $Backup.Id $copy -SqlWorkspace $proof
            Restore-DevCandidate $proof $verified $database $copy -BackupWorkspace $backupWorkspace
            Test-DevCandidate $proof $database $copy
            $result = [ordered]@{
                Version = 1; Status = 'PASS'; VerifiedUtc = [DateTime]::UtcNow.ToString('o')
                BackupId = $Backup.Id; ReplacementRelease = $Replacement.Id; WorkspaceId = $proof.State.Id
                Instance = $proof.State.Instance; Database = $database
                SqlVersion = (Invoke-DevSql $proof master "SELECT CONVERT(varchar(30), SERVERPROPERTY('ProductVersion'));")
                Schema = @(Get-DevSchema $proof $database); Facts = Get-DevBusinessFacts $proof $database
                Uploads = @(Get-DevInventory (Get-DatabasePaths $proof $database).Upload)
            }
            Stop-LocalOwner $proof
            Complete-DevTransition $proof $database $copy
            $result
        }
        $receiptPath = Get-DevFolder $proof 'recovery-proof.json'
        Write-DevJson $receiptPath $receipt
        $receipt.ReceiptSha256 = (Get-FileHash -LiteralPath $receiptPath).Hash
        $receipt
    } finally {
        try {
            if ($proof.State -and $proof.State.Registration -and (Get-LocalRunning $proof)) {
                Stop-TrialProcess $proof
                Stop-LocalOwner $proof
            }
        } catch { Write-Warning "Isolated recovery proof cleanup needs attention: $($_.Exception.Message)" }
        finally { $proof.Lock.Dispose() }
    }
}

function Prepare-WorkspaceRecoveryRelease($Dev, $Options) {
    $profile = Get-WhmsBuildProfile ($Options['BuildProfile'] ?? 'Default')
    Assert-Initialized $Dev
    Assert-NoMigrationProcess $Dev
    if (Get-ManagedProcess $Dev) { throw 'Stop the trial application before preparing a recovery replacement.' }
    $inventory = Get-WorkspaceArtifactInventory $Dev
    $backup = Get-BackupMetadata $Dev $Options.BackupId
    $null = Assert-DevBackupFileInventory $Dev $backup
    $original = Get-Release $Dev $backup.Release
    $null = Get-WhmsProfileLockIdentity $script:Repository $backup.Commit $profile
    $migrations = @(Get-DevSourceMigrations $backup.Commit)
    if ($original.Commit -cne $backup.Commit -or ($original.Migrations -join ',') -cne ($backup.Schema -join ',') -or
        ($migrations -join ',') -cne ($backup.Schema -join ',')) {
        throw 'Recovery is blocked: historical source, release and backup migration schema do not agree.'
    }
    $existing = @($inventory.RecoveryMappings | Where-Object BackupId -CEQ $backup.Id | Sort-Object VerifiedUtc -Descending)
    foreach ($mapping in $existing) {
        try {
            $retained = Get-Release $Dev $mapping.ReplacementRelease
            if ((Get-DevReleaseBuildProfile $retained).name -ceq $profile.name) {
                $null = Resolve-DevRecoveryRelease $Dev $backup.Id $mapping.ReplacementRelease
                return $mapping
            }
        } catch { Write-Warning $_.Exception.Message }
    }
    $node = if ($Options.NodeDirectory) { $Options.NodeDirectory } else { $original.Toolchain.NodeDirectory }
    $backupHash = (Get-FileHash -LiteralPath (Join-Path (Get-BackupFolder $Dev $backup.Id) 'backup.json')).Hash
    $originalHash = (Get-FileHash -LiteralPath (Get-DevFolder $Dev "runtime/$($original.Id)/release.json")).Hash
    $replacement = New-DevRelease $Dev $node $backup.Commit $Options.CacheRoot $Options.ScratchRoot -BuildProfile $profile.name
    $proof = Invoke-DevRecoveryProof $Dev $backup $replacement
    if ((Get-FileHash -LiteralPath (Join-Path (Get-BackupFolder $Dev $backup.Id) 'backup.json')).Hash -cne $backupHash -or
        (Get-FileHash -LiteralPath (Get-DevFolder $Dev "runtime/$($original.Id)/release.json")).Hash -cne $originalHash) {
        throw 'Historical backup or release manifest changed during recovery proof.'
    }
    $mapping = [ordered]@{
        Version = 1; Result = 'VERIFIED'; VerifiedUtc = $proof.VerifiedUtc
        WorkspaceId = $Dev.State.Id; BackupId = $backup.Id; BackupManifestSha256 = $backupHash
        SqlBackupSha256 = $backup.BackupSha256; OriginalRelease = $backup.Release; OriginalReleaseManifestSha256 = $originalHash
        ReplacementRelease = $replacement.Id; SourceCommit = $backup.Commit; Schema = $backup.Schema
        ReplacementReleaseManifestSha256 = (Get-FileHash -LiteralPath (Get-DevFolder $Dev "runtime/$($replacement.Id)/release.json")).Hash
        PublishManifestSha256 = $replacement.Source.PublishManifestSha256; EffectiveBuildKey = $replacement.BuildContext.key
        Toolchain = $replacement.Toolchain; Proof = $proof
    }
    Write-DevJson (Get-DevRecoveryMappingPath $Dev $backup.Id $replacement.Id -CreateParent) $mapping
    $mapping
}
