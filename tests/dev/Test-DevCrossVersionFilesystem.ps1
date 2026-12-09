#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Workspace,
    [Parameter(Mandatory)][string]$Instance,
    [Parameter(Mandatory)][string]$BaselineHead,
    [Parameter(Mandatory)][string]$BaselineDotNetDirectory,
    [Parameter(Mandatory)][pscredential]$Credential,
    [Parameter(Mandatory)][string]$ReportDirectory
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$dev = Join-Path $repo 'scripts/dev'
. "$repo/scripts/build/QualificationProvenance.ps1"
$head = Assert-QualificationHead $repo
$report = [IO.Path]::GetFullPath($ReportDirectory)
$null = New-Item -ItemType Directory -Path $report
$originalPath = $env:PATH
$BaselineDotNetDirectory = (Resolve-Path -LiteralPath $BaselineDotNetDirectory).ProviderPath
Import-Module "$dev/DevWorkspace.psm1"
$module = Get-Module DevWorkspace
$status = & "$dev/Get-DevStatus.ps1" -Workspace $Workspace
if ($Instance -cnotmatch '^Trial_[0-9a-f]{32}$' -or $status.Instance -cne $Instance -or
    $BaselineHead -cnotmatch '^[0-9a-f]{40}$' -or $status.Status -cne 'STOPPED' -or
    $status.RuntimeCommit -cne $BaselineHead -or $status.RuntimeVersion -cne '10.0.15') {
    throw 'Use a freshly initialized and stopped disposable baseline with the expected instance and commit.'
}
$capture = [ordered]@{ head = $head; baselineHead = $BaselineHead; workspaceId = $status.WorkspaceId
    instance = $Instance; status = 'failed'; stage = 'T1'; durationMs = $null }
$timer = [Diagnostics.Stopwatch]::StartNew()
$f1 = 'qualification/T1.txt'
$f2 = 'qualification/T2.txt'
$expectedT1 = '1|80.000000|20.000000|800000.000000'
$expectedT2 = '1|60.000000|0.000000|600000.000000,2|30.000000|0.000000|300000.000000'

function Save-Receipt([string]$Name, $Data) {
    $Data | ConvertTo-Json -Depth 25 | Set-Content -LiteralPath (Join-Path $report "$Name.json")
}
function Invoke-Context([scriptblock]$Action, $Argument) {
    & $module {
        param($root, $actionBlock, $value)
        $workspace = Enter-DevWorkspace $root
        try { & ([scriptblock]::Create($actionBlock.ToString())) $workspace $value } finally { $workspace.Lock.Dispose() }
    } $Workspace $Action $Argument
}
function Start-ProcessSession {
    $started = pwsh -NoProfile -NonInteractive -CommandWithArgs '& $args[0] -Workspace $args[1] -NoBrowser | ConvertTo-Json -Depth 12 -Compress' "$dev/Start-Dev.ps1" $Workspace
    if ($LASTEXITCODE -ne 0) { throw 'Start failed in a fresh PowerShell process.' }
    $current = $started | ConvertFrom-Json
    if ($current.Status -cne 'READY' -or $current.Schema -cne 'CURRENT') { throw 'Application readiness failed.' }
    $current
}
function Stop-Trial { & "$dev/Stop-Dev.ps1" -Workspace $Workspace | Out-Null }
function New-FilesystemFixture([string]$RelativePath, [string]$Content) {
    Invoke-Context {
        param($w, $fixture)
        $root = (Get-DatabasePaths $w $w.State.Database).Upload
        $file = Join-Path $root $fixture.Path
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file))
        $stream = [IO.File]::Open($file, [IO.FileMode]::CreateNew)
        try { $stream.Write([Text.Encoding]::UTF8.GetBytes($fixture.Content)) } finally { $stream.Dispose() }
    } @{ Path = $RelativePath; Content = $Content }
}
function Read-Checkpoint([string]$Name, $Activation, [string]$ExpectedBalance, [string]$DatabaseId = $Activation.DatabaseId) {
    $snapshot = Invoke-Context {
        param($w, $id)
        $database = $w.State.Databases | Where-Object Id -CEQ $id
        if (!$database) { throw 'Database is not registered.' }
        Assert-Database $w $database
        $root = (Get-DatabasePaths $w $database).Upload
        $balance = @(Invoke-DevSql $w $database.Name @'
SELECT CONCAT(b.WarehouseId, '|', b.OnHandQuantity, '|', b.ReservedQuantity, '|', b.InventoryValue)
FROM dbo.InventoryBalance b JOIN dbo.Product p ON p.Id=b.ProductId
WHERE p.Name=N'Nước suối 350 ml' AND (b.OnHandQuantity <> 0 OR b.ReservedQuantity <> 0 OR b.InventoryValue <> 0)
ORDER BY b.WarehouseId;
'@)
        [ordered]@{
            database = $database; uploadRoot = $root; inventory = @(Get-DevInventory $root)
            reconciliation = Get-DevBusinessFacts $w $database; balance = $balance
            schema = @(Get-DevSchema $w $database)
        }
    } $DatabaseId
    $snapshot.head = $head
    $snapshot.activation = $Activation
    $snapshot.expectedBalance = $ExpectedBalance
    Save-Receipt $Name $snapshot
    if (($snapshot.balance -join ',') -cne $ExpectedBalance) { throw "Independent SQL totals differ at $Name." }
    $snapshot
}
function Assert-InventoryMatch($Actual, $Expected, [string]$Checkpoint) {
    $actualFiles = @($Actual | Sort-Object { $_.Path })
    $expectedFiles = @($Expected | Sort-Object { $_.Path })
    if ($actualFiles.Count -ne $expectedFiles.Count) { throw "Unexpected file count at $Checkpoint." }
    for ($i = 0; $i -lt $actualFiles.Count; $i++) {
        $actualFile = $actualFiles[$i]
        $expectedFile = $expectedFiles[$i]
        if ($actualFile.Path -cne $expectedFile.Path -or $actualFile.Bytes -ne $expectedFile.Bytes -or
            $actualFile.Sha256 -cne $expectedFile.Sha256) {
            throw "Unexpected file $($actualFile.Path) at $Checkpoint. Expected $($expectedFile.Path)."
        }
    }
}
function Assert-SqlMatch($Actual, $Expected, [string]$Checkpoint) {
    if ($Actual.reconciliation -cne $Expected.reconciliation -or
        ($Actual.balance -join ',') -cne ($Expected.balance -join ',') -or
        ($Actual.schema -join ',') -cne ($Expected.schema -join ',')) { throw "SQL facts changed at $Checkpoint." }
}
function Assert-Activation($Actual, [string]$Commit, [string]$Runtime, [string]$DatabaseId) {
    if ($Actual.RuntimeCommit -cne $Commit -or $Actual.RuntimeVersion -cne $Runtime -or
        $Actual.DatabaseId -cne $DatabaseId) { throw 'Unexpected release or database generation at activation.' }
    $releaseRoot = Join-Path $Workspace "runtime/$($Actual.Release)"
    $manifest = Get-Content -LiteralPath "$releaseRoot/publish-provenance.json" -Raw | ConvertFrom-Json
    if ($manifest.head -cne $Commit) { throw 'Release publish provenance does not match.' }
    Assert-PublishInventory "$releaseRoot/published" $manifest.files
    Save-Receipt "release-$($Actual.Release)" @{
        head = $head; provenance = $manifest; manifestSha256 = (Get-FileHash "$releaseRoot/publish-provenance.json").Hash
        release = (Get-Content -LiteralPath "$releaseRoot/release.json" -Raw | ConvertFrom-Json)
    }
}
function Post($Session, [string]$Route, $Data) {
    & $module {
        param($client,$url,$path,$payload)
        Invoke-TrialHttp $client $url "Services/$path" $payload
    } $Session $status.Url $Route $Data
}

try {
    $env:PATH = "$BaselineDotNetDirectory;$originalPath"
    $seed = & "$dev/Seed-Demo.ps1" -Workspace $Workspace -Credential $Credential -Profile ReadyToOperate
    if (!$seed.SalesOrder -or !$seed.Transfer) { throw 'Expected a new synthetic dataset.' }
    $old = Start-ProcessSession
    Assert-Activation $old $BaselineHead '10.0.15' $status.DatabaseId
    New-FilesystemFixture $f1 'Synthetic baseline filesystem content for WHMS-MAINT-01.'
    $t1 = Read-Checkpoint 'T1' $old $expectedT1
    $file = @($t1.inventory | Where-Object { $_.Path.Replace('\','/') -ceq $f1 -and $_.Bytes -gt 0 })
    if ($file.Count -ne 1) { throw 'Missing nonempty filesystem fixture.' }
    Stop-Trial

    $capture.stage = 'Update'
    $env:PATH = $originalPath
    $null = & "$dev/Initialize-Dev.ps1" -Workspace $Workspace -Update
    $transition = Get-Content -LiteralPath (Join-Path $Workspace 'state/last-transition.json') -Raw | ConvertFrom-Json
    $backupRoot = Join-Path $Workspace "backups/$($transition.Operation.SafetyBackup)"
    $manifest = Get-Content -LiteralPath "$backupRoot/backup.json" -Raw | ConvertFrom-Json
    $backupInventory = @(Invoke-Context {
        param($w,$folder)
        Get-DevInventory (Join-Path $folder 'upload')
    } $backupRoot)
    Save-Receipt 'BeforeUpdate' @{ head = $head; transition = $transition; manifest = $manifest; inventory = $backupInventory
        manifestSha256 = (Get-FileHash "$backupRoot/backup.json").Hash; actualBackupSha256 = (Get-FileHash "$backupRoot/database.bak").Hash }
    if ($manifest.Reason -cne 'BeforeUpdate' -or $manifest.Database.Id -cne $old.DatabaseId -or
        $manifest.Release -cne $old.Release -or $manifest.Commit -cne $BaselineHead -or
        $manifest.BackupSha256 -cne (Get-FileHash "$backupRoot/database.bak").Hash) { throw 'Unexpected safety backup.' }
    Assert-InventoryMatch $backupInventory $manifest.Uploads 'backup manifest'
    Assert-InventoryMatch $backupInventory $t1.inventory 'BeforeUpdate'

    $active = Start-ProcessSession
    Assert-Activation $active $head '10.0.16' $old.DatabaseId
    $after = Read-Checkpoint 'Update' $active $expectedT1
    Assert-InventoryMatch $after.inventory $t1.inventory 'Update'
    Assert-SqlMatch $after $t1 'Update'
    Stop-Trial
    $updatedRelease = $active.Release
    $active = Start-ProcessSession
    if ($active.Release -cne $updatedRelease -or $active.DatabaseId -cne $old.DatabaseId) {
        throw 'Stop/Resume changed the active release or database identity.'
    }
    $resume = Read-Checkpoint 'Resume' $active $expectedT1
    Assert-InventoryMatch $resume.inventory $t1.inventory 'Stop/Resume'
    Assert-SqlMatch $resume $t1 'Stop/Resume'

    $capture.stage = 'T2'
    $session = & $module { param($url,$cred) Connect-TrialUser $url $cred } $active.Url $Credential
    $delivery = Post $session 'Sales/SalesDelivery/Create' @{
        SalesOrderId = $seed.SalesOrder; DocumentDate = [DateTime]::Today.ToString('yyyy-MM-dd')
        Lines = @(@{ LineId = '1'; SalesOrderLineId = '1'; UnitMeasureId = $seed.Units[2]; Quantity = '2' })
    }
    $delivery = Post $session 'Sales/SalesDelivery/Confirm' @{ Id = $delivery.Id; Revision = $delivery.Revision }
    $post = @{ Id = $delivery.Id; Revision = $delivery.Revision; OperationId = [guid]::NewGuid() }
    $null = Post $session 'Sales/SalesDelivery/Post' $post
    $transfer = Post $session 'Transfers/WarehouseTransfer/Retrieve' @{ Id = $seed.Transfer }
    $null = Post $session 'Transfers/WarehouseTransfer/Receive' @{
        Id = $seed.Transfer; Revision = [string]$transfer.Entity.Revision; OperationId = [guid]::NewGuid()
    }
    New-FilesystemFixture $f2 'Synthetic content created only after update.'
    $t2 = Read-Checkpoint 'T2' $active $expectedT2
    $t2Only = @($t2.inventory | Where-Object { $_.Path.Replace('\','/') -ceq $f2 -and $_.Bytes -gt 0 })
    if ($t2Only.Count -ne 1) { throw 'Missing T2-only filesystem fixture.' }
    Assert-InventoryMatch $t2.inventory ($t1.inventory + $t2Only) 'T2'
    $null = Post $session 'Sales/SalesDelivery/Post' $post
    $replay = Read-Checkpoint 'T2-Replay' $active $expectedT2
    Assert-SqlMatch $replay $t2 'idempotent posting replay'
    Stop-Trial

    $capture.stage = 'Restore'
    $env:PATH = "$BaselineDotNetDirectory;$originalPath"
    $restore = & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $manifest.Id -UseBackupRelease
    if ($restore.DatabaseId -ceq $old.DatabaseId) { throw 'Restore reused the retained generation.' }
    $restored = Start-ProcessSession
    Assert-Activation $restored $BaselineHead '10.0.15' $restore.DatabaseId
    $copy = Read-Checkpoint 'Restored' $restored $expectedT1
    Assert-InventoryMatch $copy.inventory $t1.inventory 'staged restore'
    Assert-SqlMatch $copy $t1 'staged restore'
    $retained = Read-Checkpoint 'Retained-T2' $restored $expectedT2 $old.DatabaseId
    Assert-InventoryMatch $retained.inventory $t2.inventory 'retained T2'
    Assert-SqlMatch $retained $t2 'retained T2'
    Stop-Trial

    $capture.stage = 'Forward-Update'
    $env:PATH = $originalPath
    $null = & "$dev/Initialize-Dev.ps1" -Workspace $Workspace -Update
    $forward = Start-ProcessSession
    Assert-Activation $forward $head '10.0.16' $restored.DatabaseId
    $final = Read-Checkpoint 'Forward-Update' $forward $expectedT1
    Assert-InventoryMatch $final.inventory $t1.inventory 'forward update'
    Assert-SqlMatch $final $t1 'forward update'
    $retained = Read-Checkpoint 'Final-Retained-T2' $forward $expectedT2 $old.DatabaseId
    Assert-InventoryMatch $retained.inventory $t2.inventory 'final retained T2'
    Assert-SqlMatch $retained $t2 'final retained T2'
    $capture.status = 'passed'
    $capture.stage = 'complete'
} catch {
    $capture.error = $_.Exception.Message
    throw
} finally {
    try { Stop-Trial } finally {
        $env:PATH = $originalPath
        $capture.durationMs = $timer.ElapsedMilliseconds
        Save-Receipt 'journey' $capture
    }
}
