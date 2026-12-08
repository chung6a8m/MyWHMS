#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Workspace,
    [Parameter(Mandatory)][pscredential]$Credential
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$dev = Join-Path $repo 'scripts/dev'
Import-Module "$dev/DevWorkspace.psm1"
$module = Get-Module DevWorkspace
$status = & "$dev/Get-DevStatus.ps1" -Workspace $Workspace
if ($status.Instance -cnotmatch '^Trial_[0-9a-f]{32}$' -or $status.Status -ne 'STOPPED') {
    throw 'Use a stopped, disposable workspace from Test-DevLifecycle.ps1.'
}
$receipts = [ordered]@{}
function Assert($condition, $label) {
    if (!$condition) { throw $label }
    $receipts[$label] = 'PASS'
}
function Invoke-Context([scriptblock]$Action, $Argument) {
    & $module {
        param($root, $actionBlock, $value)
        $workspace = Enter-DevWorkspace $root
        try { & $actionBlock $workspace $value } finally { $workspace.Lock.Dispose() }
    } $Workspace $Action $Argument
}
function Start-Session {
    pwsh -NoProfile -File "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Start failed in a separate PowerShell process.' }
    & $module { param($url, $cred) Connect-TrialUser $url $cred } $status.Url $Credential
}
function Post($Session, $Route, $Data) {
    & $module {
        param($client,$url,$path,$payload)
        Invoke-TrialHttp $client $url "Services/$path" $payload
    } $Session $status.Url $Route $Data
}
function Stop-Trial { & "$dev/Stop-Dev.ps1" -Workspace $Workspace | Out-Null }
function Read-Facts([string]$Database) {
    $sql = @'
SELECT CONCAT(b.WarehouseId, '|', b.OnHandQuantity, '|', b.ReservedQuantity, '|', b.InventoryValue)
FROM dbo.InventoryBalance b JOIN dbo.Product p ON p.Id=b.ProductId
WHERE p.Name=N'Nước suối 350 ml' ORDER BY b.WarehouseId;
'@
    Invoke-Context {
        param($w,$query)
        Invoke-DevSql $w $query.Database $query.Sql
    } @{ Database = $Database; Sql = $sql }
}
function Expect-Rejection([scriptblock]$Action, [string]$Pattern) {
    try { & $Action | Out-Null }
    catch {
        if ($_.Exception.Message -match $Pattern) { return $true }
        throw
    }
    $false
}

try {
    $seed = & "$dev/Seed-Demo.ps1" -Workspace $Workspace -Credential $Credential -Profile ReadyToOperate
    Assert ($seed.Warehouses.Count -eq 3 -and $seed.Products.Count -eq 25 -and $seed.Customers.Count -eq 15) 'Ready profile dataset'
    $repeat = & "$dev/Seed-Demo.ps1" -Workspace $Workspace -Credential $Credential -Profile ReadyToOperate
    Assert ($repeat.Status -eq 'ALREADY_SEEDED') 'Seed replay'

    $initial = Start-Session
    $order = Post $initial 'Sales/SalesOrder/Retrieve' @{ Id = $seed.SalesOrder }
    $draft = Post $initial 'Sales/SalesOrder/Retrieve' @{ Id = $seed.DraftSalesOrder }
    $transfer = Post $initial 'Transfers/WarehouseTransfer/Retrieve' @{ Id = $seed.Transfer }
    $t1 = @(Read-Facts $status.Database)
    Assert ($t1[0] -ceq '1|80.000000|20.000000|800000.000000') 'Independent T1 valuation and reservation'
    $uploadFile = Invoke-Context { param($w) Join-Path (Get-DatabasePaths $w $w.State.Database).Upload 'checkpoint.txt' }
    Set-Content -LiteralPath $uploadFile -Value 'synthetic-upload-T1'
    Stop-Trial
    $checkpoint = & "$dev/Backup-Dev.ps1" -Workspace $Workspace
    Assert ($checkpoint.BackupSha256 -cmatch '^[A-F0-9]{64}$') 'Verified FULL backup receipt'

    $next = Start-Session
    $draftAfter = Post $next 'Sales/SalesOrder/Retrieve' @{ Id = $seed.DraftSalesOrder }
    $orderAfter = Post $next 'Sales/SalesOrder/Retrieve' @{ Id = $seed.SalesOrder }
    $transferAfter = Post $next 'Transfers/WarehouseTransfer/Retrieve' @{ Id = $seed.Transfer }
    Assert (($draft | ConvertTo-Json -Depth 8 -Compress) -ceq ($draftAfter | ConvertTo-Json -Depth 8 -Compress)) 'Draft persisted across PowerShell sessions'
    Assert (($order | ConvertTo-Json -Depth 8 -Compress) -ceq ($orderAfter | ConvertTo-Json -Depth 8 -Compress)) 'Sales order and reservation persisted'
    Assert (($transfer | ConvertTo-Json -Depth 8 -Compress) -ceq ($transferAfter | ConvertTo-Json -Depth 8 -Compress)) 'Dispatched transfer persisted'
    $date = [DateTime]::Today.ToString('yyyy-MM-dd')
    $doc = Post $next 'Sales/SalesDelivery/Create' @{
        SalesOrderId = $seed.SalesOrder; DocumentDate = $date
        Lines = @(@{ LineId = '1'; SalesOrderLineId = '1'; UnitMeasureId = $seed.Units[2]; Quantity = '2' })
    }
    $doc = Post $next 'Sales/SalesDelivery/Confirm' @{ Id = $doc.Id; Revision = $doc.Revision }
    $null = Post $next 'Sales/SalesDelivery/Post' @{ Id = $doc.Id; Revision = $doc.Revision; OperationId = [guid]::NewGuid() }
    Stop-Trial
    $following = Start-Session
    $liveTransfer = Post $following 'Transfers/WarehouseTransfer/Retrieve' @{ Id = $seed.Transfer }
    $null = Post $following 'Transfers/WarehouseTransfer/Receive' @{
        Id = $seed.Transfer; Revision = $liveTransfer.Revision; OperationId = [guid]::NewGuid()
    }
    $t2 = @(Read-Facts $status.Database)
    Assert (($t2 -join ',') -ceq '1|60.000000|0.000000|600000.000000,2|30.000000|0.000000|300000.000000') 'Independent T2 after second resume'
    Stop-Trial

    $bad = & "$dev/Backup-Dev.ps1" -Workspace $Workspace
    [IO.File]::AppendAllText((Join-Path $Workspace "backups/$($bad.Id)/database.bak"), 'tampered')
    Assert (Expect-Rejection { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $bad.Id } 'SHA-256') 'Tampered backup rejected'
    Assert ((& "$dev/Get-DevStatus.ps1" -Workspace $Workspace).DatabaseId -ceq $status.DatabaseId) 'Rejected restore preserves active identity'
    $restored = & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id
    Assert ($restored.DatabaseId -cne $status.DatabaseId) 'Backup restored into a separate generation'
    $null = Start-Session
    Assert (((Read-Facts $restored.Database) -join ',') -ceq ($t1 -join ',')) 'Restored SQL checkpoint matches T1'
    Assert (((Read-Facts $status.Database) -join ',') -ceq ($t2 -join ',')) 'Previous active SQL checkpoint still matches T2'
    $file = Invoke-Context { param($w) Join-Path (Get-DatabasePaths $w $w.State.Database).Upload 'checkpoint.txt' }
    Assert ((Get-Content -LiteralPath $file) -ceq 'synthetic-upload-T1') 'Filesystem upload restored with the SQL generation'
    Stop-Trial

    $null = & "$dev/Reset-Dev.ps1" -Workspace $Workspace -WhatIf
    Assert (Expect-Rejection { & "$dev/Reset-Dev.ps1" -Workspace $Workspace -ConfirmDatabase cancel } 'Reset cancelled') 'Reset confirmation refusal'
    Assert ((& "$dev/Get-DevStatus.ps1" -Workspace $Workspace).DatabaseId -ceq $restored.DatabaseId) 'Dry run and rejected reset preserve active data'
    $reset = & "$dev/Reset-Dev.ps1" -Workspace $Workspace -ConfirmDatabase $restored.Database
    Assert ($reset.DatabaseId -cne $restored.DatabaseId) 'Controlled reset activates a fresh database generation'
    $null = Start-Session
    Assert (@(Read-Facts $reset.Database).Count -eq 0) 'Reset produced empty migrated inventory'
    Stop-Trial
    $null = & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $reset.LatestBackup
    $resumed = Start-Session
    $recoveredDraft = Post $resumed 'Sales/SalesOrder/Retrieve' @{ Id = $seed.DraftSalesOrder }
    Assert (($draft | ConvertTo-Json -Depth 8 -Compress) -ceq ($recoveredDraft | ConvertTo-Json -Depth 8 -Compress)) 'Pre-reset backup restored the original Draft'
    $receipts | ConvertTo-Json
} finally { Stop-Trial }
