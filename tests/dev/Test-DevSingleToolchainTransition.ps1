#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReportDirectory,
    [string]$Workspace,
    [string]$CacheRoot,
    [string]$ScratchRoot,
    [string]$NodeDirectory
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$dev = Join-Path $repo 'scripts/dev'
$prepare = Join-Path $dev 'Prepare-DevRecoveryRelease.ps1'
if (!(Test-Path -LiteralPath $prepare -PathType Leaf)) {
    throw 'Explicit trial recovery-rebuild preparation is unavailable.'
}
if (!$Workspace) { throw 'Use a fresh, disposable trial workspace outside the checkout.' }
$Workspace = [IO.Path]::GetFullPath($Workspace)
if ((Test-Path -LiteralPath $Workspace) -or (Test-Path -LiteralPath $ReportDirectory)) {
    throw 'Choose fresh disposable workspace and evidence paths.'
}
if (git -C $repo status --porcelain) { throw 'Commit qualification inputs before running the trial regression.' }
$null = New-Item -ItemType Directory -Path $ReportDirectory
$oldHead = '4dfd1d1f0932cdaaf45a4965bfc5cf0ff893708e'
$head = git -C $repo rev-parse HEAD
$instance = 'Trial_' + [guid]::NewGuid().ToString('N')
$uploadRelative = 'qualification/checkpoint.txt'
$uploadContents = 'DEV02B synthetic upload checkpoint'
$uploadHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($uploadContents)))
$marker = 'DEV02B-independent-SQL-checkpoint'
$checks = [Collections.Generic.List[string]]::new()
Import-Module "$dev/DevWorkspace.psm1" -Force
$module = Get-Module DevWorkspace

function Assert-Case($Condition, [string]$Label) {
    if (!$Condition) { throw $Label }
    $checks.Add($Label)
    Write-Host "PASS $Label"
}

function Assert-Refusal([scriptblock]$Action, [string]$Pattern, [string]$Label) {
    $caught = try { $null = & $Action } catch { $_.Exception.Message }
    Assert-Case ($caught -match $Pattern) "$Label (observed: $caught)"
}

function Invoke-TrialContext([scriptblock]$Action, $Argument) {
    & $module {
        param($root, $actionText, $value)
        $workspace = Enter-DevWorkspace $root
        try { & ([scriptblock]::Create($actionText)) $workspace $value }
        finally { $workspace.Lock.Dispose() }
    } $Workspace $Action.ToString() $Argument
}

$options = @{ Workspace = $Workspace; CacheRoot = $CacheRoot; ScratchRoot = $ScratchRoot; NodeDirectory = $NodeDirectory }
$receipt = [ordered]@{ status = 'FAIL'; candidate = $head; historicalSource = $oldHead; instance = $instance; checks = $checks
    dotnetPath = (Get-Command dotnet -CommandType Application -TotalCount 1).Source
    sharedRuntimes = @(& dotnet --list-runtimes)
    retained = [ordered]@{ workspace = $Workspace; mainLocalDb = $instance; proofWorkspaces = @(); proofLocalDb = @() } }
try {
    $port = & $module { Get-ProbePort }
    $initial = & "$dev/Initialize-Dev.ps1" @options -Instance $instance -Port $port
    # Exercise SQL and uploads under the historical registration without installing the old host.
    # The chosen source predates servicing; its migration set must also match the candidate.
    $original = Invoke-TrialContext {
        param($w, $fixture)
        $active = Get-Release $w $w.State.Release -Verify
        $legacyId = [guid]::NewGuid().ToString('N')
        $legacyFolder = Get-DevFolder $w "runtime/$legacyId" -Create
        $legacy = @{
            Id = $legacyId; WorkspaceId = $w.State.Id; Commit = $fixture.Head
            Toolchain = @{ Sdk = '10.0.404'; Runtime = '10.0.15'; NodeDirectory = $fixture.NodeDirectory }
            Migrations = @(Get-DevSourceMigrations $fixture.Head); Files = @()
        }
        if (($legacy.Migrations -join ',') -cne ($active.Migrations -join ',')) { throw 'The fixture requires the historical schema.' }
        Write-DevJson (Join-Path $legacyFolder 'release.json') $legacy
        $w.State.Release = $legacyId
        Save-DevWorkspace $w
        Start-LocalOwner $w
        try {
            Assert-Database $w $w.State.Database
            $null = Invoke-DevSql $w $w.State.Database.Name @"
CREATE TABLE dbo.Dev02BFixture (Marker nvarchar(80) NOT NULL PRIMARY KEY);
INSERT dbo.Dev02BFixture VALUES ($(Quote-Sql $fixture.Marker));
"@
        } finally { Stop-LocalOwner $w }
        $upload = Join-Path (Get-DatabasePaths $w $w.State.Database).Upload $fixture.UploadRelative
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($upload))
        [IO.File]::WriteAllText($upload, $fixture.UploadContents)
        $legacy
    } @{ Head = $oldHead; NodeDirectory = $NodeDirectory; Marker = $marker
        UploadRelative = $uploadRelative; UploadContents = $uploadContents }
    $backup = & "$dev/Backup-Dev.ps1" -Workspace $Workspace
    $backupRoot = Join-Path $Workspace "backups/$($backup.Id)"
    $backupManifest = Join-Path $backupRoot 'backup.json'
    $originalManifest = Join-Path $Workspace "runtime/$($original.Id)/release.json"
    $originalHash = (Get-FileHash -LiteralPath $originalManifest).Hash
    $backupHash = (Get-FileHash -LiteralPath $backupManifest).Hash
    $sqlBackupHash = (Get-FileHash -LiteralPath (Join-Path $backupRoot 'database.bak')).Hash
    Assert-Case ($backup.Release -ceq $original.Id -and $backup.Commit -ceq $oldHead) 'Backup identifies the historical release and source'
    $unknown = [guid]::NewGuid().ToString('N')
    Assert-Refusal { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $backup.Id -RebuiltReleaseId $unknown } 'mapping|blocked' 'An unverified replacement cannot activate'

    $mapping = & $prepare @options -BackupId $backup.Id
    $unchanged = & "$dev/Get-DevStatus.ps1" -Workspace $Workspace
    Assert-Case ($unchanged.Release -ceq $original.Id -and $unchanged.DatabaseId -ceq $initial.DatabaseId) 'The isolated proof preserves the active trial identities'
    Assert-Case ($mapping.OriginalRelease -ceq $original.Id -and $mapping.SourceCommit -ceq $oldHead -and
        $mapping.ReplacementRelease -cne $original.Id -and $mapping.Proof.WorkspaceId -cne $initial.WorkspaceId -and
        $mapping.Proof.Instance -cne $instance -and $mapping.Proof.Database.Id -cne $initial.DatabaseId -and
        $mapping.Proof.Uploads[0].Sha256 -ceq $uploadHash) 'Mapping binds a separate SQL, workspace and upload proof'
    $proofRoot = Join-Path $Workspace "recovery-proofs/$($mapping.ReplacementRelease)"
    $proofState = Get-Content -Raw -LiteralPath (Join-Path $proofRoot 'workspace.json') | ConvertFrom-Json -AsHashtable
    Assert-Case ($proofState.Id -ceq $mapping.Proof.WorkspaceId) 'Recorded isolated workspace is retained'
    $releaseRoot = Join-Path $Workspace "runtime/$($mapping.ReplacementRelease)"
    $releaseManifest = Join-Path $releaseRoot 'release.json'
    $releaseBytes = [IO.File]::ReadAllBytes($releaseManifest)
    try {
        $bad = Get-Content -Raw -LiteralPath $releaseManifest | ConvertFrom-Json -AsHashtable
        $bad.Migrations = @('20200101000000')
        $bad | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $releaseManifest
        Assert-Refusal { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $backup.Id -RebuiltReleaseId $mapping.ReplacementRelease } 'schema|migration|changed' 'Changed replacement schema blocks recovery'
        $bad.Migrations = $mapping.Schema
        $bad.Commit = $head
        $bad | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $releaseManifest
        Assert-Refusal { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $backup.Id -RebuiltReleaseId $mapping.ReplacementRelease } 'provenance|source|HEAD|changed' 'A different source cannot replace the historical release'
    } finally { [IO.File]::WriteAllBytes($releaseManifest, $releaseBytes) }
    Assert-Refusal { & "$dev/Clear-DevArtifacts.ps1" -Workspace $Workspace -Kind Release -Id $mapping.ReplacementRelease -WhatIf } 'referenced' 'The mapped release is protected before activation'
    Assert-Refusal { & "$dev/Clear-DevArtifacts.ps1" -Workspace $Workspace -Kind Release -Id $original.Id -WhatIf } 'active|referenced' 'The historical release remains protected'
    $inventory = & "$dev/Get-DevArtifactInventory.ps1" -Workspace $Workspace
    Assert-Case ($inventory.RecoveryMappings.Count -eq 1 -and $inventory.Releases.Count -ge 3 -and $inventory.Backups.Count -eq 1) 'Artifact inventory records releases, backups and proof references'
    $receipt.inventory = $inventory
    $same = & $prepare @options -BackupId $backup.Id
    Assert-Case ($same.ReplacementRelease -ceq $mapping.ReplacementRelease -and
        $same.Proof.ReceiptSha256 -ceq $mapping.Proof.ReceiptSha256) 'Repeated preparation returns the existing verified proof'
    $sqlBackupFile = Join-Path $backupRoot 'database.bak'
    $backupLength = (Get-Item -LiteralPath $sqlBackupFile).Length
    try {
        [IO.File]::AppendAllText($sqlBackupFile, 'synthetic mutation')
        Assert-Refusal { & $prepare @options -BackupId $backup.Id } 'SHA-256' 'Preparation rechecks physical backup bytes before returning an existing proof'
    } finally {
        $stream = [IO.File]::OpenWrite($sqlBackupFile)
        try { $stream.SetLength($backupLength) } finally { $stream.Dispose() }
    }

    $start = [Diagnostics.ProcessStartInfo]::new((Get-Command pwsh).Source)
    $start.UseShellExecute = $true
    $start.WindowStyle = 'Hidden'
    foreach ($arg in @('-NoProfile','-File',"$dev/Restore-Dev.ps1",'-Workspace',$Workspace,'-BackupId',$backup.Id,
        '-RebuiltReleaseId',$mapping.ReplacementRelease)) { $start.ArgumentList.Add($arg) }
    $process = [Diagnostics.Process]::Start($start)
    $stateFile = Join-Path $Workspace 'workspace.json'
    try {
        $deadline = [Diagnostics.Stopwatch]::StartNew()
        do {
            $staged = Get-Content -Raw -LiteralPath $stateFile | ConvertFrom-Json -AsHashtable
            if ($staged.Pending) { break }
            if ($process.HasExited) { throw "Mapped restore exited before journaling ($($process.ExitCode))." }
            Start-Sleep -Milliseconds 25
        } while ($deadline.Elapsed.TotalSeconds -lt 60)
        Assert-Case ($staged.Pending.Action -ceq 'Restore' -and
            $staged.Pending.RecoveryMapping.ReplacementRelease -ceq $mapping.ReplacementRelease) 'Mapped restore journals both identities before activation'
        $receipt.interrupted = $staged.Pending
    } finally {
        if (!$process.HasExited) { $process.Kill(); $null = $process.WaitForExit(10000) }
        $process.Dispose()
    }
    $interrupted = Get-Content -Raw -LiteralPath $stateFile | ConvertFrom-Json -AsHashtable
    Assert-Case ($interrupted.Database.Id -ceq $initial.DatabaseId -and $interrupted.Release -ceq $original.Id) 'Interrupted restore preserved the active release and generation'
    Assert-Refusal { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $backup.Id -RebuiltReleaseId $mapping.ReplacementRelease } 'Recovery required' 'A normal restore cannot supersede an interrupted restore'
    Assert-Refusal { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $backup.Id -Recover } 'same|mapping|replacement' 'A retry cannot silently change the selected replacement'
    $interruptedBytes = [IO.File]::ReadAllBytes($stateFile)
    try {
        $interrupted.Pending.RecoveryMapping.ProofReceiptSha256 = '0' * 64
        $interrupted | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $stateFile
        Assert-Refusal { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $backup.Id -RebuiltReleaseId $mapping.ReplacementRelease -Recover } 'differs from the pending operation' 'Retry validates the proof fingerprint already in the journal'
    } finally { [IO.File]::WriteAllBytes($stateFile, $interruptedBytes) }
    $restored = & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $backup.Id -RebuiltReleaseId $mapping.ReplacementRelease -Recover
    Assert-Case ($restored.Release -ceq $mapping.ReplacementRelease -and $restored.DatabaseId -cne $initial.DatabaseId -and
        !$restored.Pending -and $restored.RuntimeCommit -ceq $oldHead) 'Retry activates a fresh restored generation with the rebuilt release'
    $after = Invoke-TrialContext {
        param($w, $relative)
        Start-LocalOwner $w
        try {
            $database = $w.State.Database
            @{ Marker = Invoke-DevSql $w $database.Name 'SELECT Marker FROM dbo.Dev02BFixture;'
                Facts = Get-DevBusinessFacts $w $database; Schema = @(Get-DevSchema $w $database)
                UploadSha256 = (Get-FileHash -LiteralPath (Join-Path (Get-DatabasePaths $w $database).Upload $relative)).Hash
                RetainedDatabaseIds = @($w.State.Databases.Id); Transition = $w.State.Transition }
        } finally { Stop-LocalOwner $w }
    } $uploadRelative
    Assert-Case ($after.Marker -ceq $marker -and $after.Facts -ceq '0|0|0|0|0|0|0|0|0|0|0' -and
        ($after.Schema -join ',') -ceq ($backup.Schema -join ',') -and $after.UploadSha256 -ceq $uploadHash -and
        $initial.DatabaseId -in $after.RetainedDatabaseIds) 'Direct SQL, reconciliation, retained database and upload bytes match'
    Assert-Case ($after.Transition.Operation.RecoveryMapping.OriginalRelease -ceq $original.Id -and
        $after.Transition.Operation.RecoveryMapping.ReplacementRelease -ceq $mapping.ReplacementRelease) 'Activation receipt records both release IDs'
    Assert-Case ((Get-FileHash -LiteralPath $originalManifest).Hash -ceq $originalHash -and
        (Get-FileHash -LiteralPath $backupManifest).Hash -ceq $backupHash -and
        (Get-FileHash -LiteralPath (Join-Path $backupRoot 'database.bak')).Hash -ceq $sqlBackupHash) 'Historical manifest and backup bytes remain unchanged'
    $initialReleasePath = Join-Path $Workspace "runtime/$($initial.Release)"
    $preview = & "$dev/Clear-DevArtifacts.ps1" -Workspace $Workspace -Kind Release -Id $initial.Release -WhatIf
    Assert-Case ($preview.Contains($initialReleasePath) -and (Test-Path -LiteralPath $initialReleasePath)) 'Release cleanup preview reports the exact inactive release and bytes'
    & "$dev/Clear-DevArtifacts.ps1" -Workspace $Workspace -Kind Release -Id $initial.Release -ConfirmId $initial.Release
    $afterCleanup = & "$dev/Get-DevArtifactInventory.ps1" -Workspace $Workspace
    Assert-Case (!(Test-Path -LiteralPath $initialReleasePath) -and (Test-Path -LiteralPath $backupManifest) -and
        (Test-Path -LiteralPath $originalManifest) -and $afterCleanup.Generations.Count -ge 2) 'Exact cleanup preserves mapped releases, backups and SQL generations'
    $receipt.afterCleanup = $afterCleanup
    $receipt.retained.proofWorkspaces = @($proofRoot)
    $receipt.retained.proofLocalDb = @($mapping.Proof.Instance)
    $receipt.retained.databaseGenerationIds = @($afterCleanup.Generations | ForEach-Object Id)
    $receipt.retained.backupIds = @($afterCleanup.Backups | ForEach-Object Id)
    $receipt.retained.releaseIds = @($afterCleanup.Releases | ForEach-Object Id)
    $receipt.mapping = $mapping
    $receipt.activation = $after
    $receipt.status = 'PASS'
} catch {
    $receipt.error = $_.Exception.Message
    throw
} finally {
    $receipt | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'trial-transition.json')
    if (Test-Path -LiteralPath (Join-Path $Workspace 'workspace.json')) {
        & "$dev/Stop-Dev.ps1" -Workspace $Workspace | Out-Null
    }
}
