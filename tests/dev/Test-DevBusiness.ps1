#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Workspace,
    [Parameter(Mandatory)][pscredential]$Credential,
    [string]$BrowserEvidence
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
    Write-Host "PASS $label"
}
function Invoke-Context([scriptblock]$Action, $Argument) {
    & $module {
        param($root, $actionBlock, $value)
        $workspace = Enter-DevWorkspace $root
        try { & ([scriptblock]::Create($actionBlock.ToString())) $workspace $value } finally { $workspace.Lock.Dispose() }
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
function Capture-Browser([string]$Phase, [string]$DraftNumber) {
    if (!$BrowserEvidence) { return }
    @{
        url = $status.Url; username = $Credential.UserName; password = $Credential.GetNetworkCredential().Password
        output = $BrowserEvidence; phase = $Phase; draftNumber = $DraftNumber
    } | ConvertTo-Json -Compress | node "$PSScriptRoot/TrialBrowser.mjs"
    if ($LASTEXITCODE -ne 0) { throw "Chrome evidence probe failed during $Phase." }
    $receipts["Chrome $Phase"] = 'PASS'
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
function Deliver-Remainder($Session, $Seed) {
    $doc = Post $Session 'Sales/SalesDelivery/Create' @{
        SalesOrderId = $Seed.SalesOrder; DocumentDate = [DateTime]::Today.ToString('yyyy-MM-dd')
        Lines = @(@{ LineId = '1'; SalesOrderLineId = '1'; UnitMeasureId = $Seed.Units[2]; Quantity = '2' })
    }
    $doc = Post $Session 'Sales/SalesDelivery/Confirm' @{ Id = $doc.Id; Revision = $doc.Revision }
    $null = Post $Session 'Sales/SalesDelivery/Post' @{ Id = $doc.Id; Revision = $doc.Revision; OperationId = [guid]::NewGuid() }
}

function Add-LinkedAttachment($Session, [string]$PurchaseId) {
    $file = Join-Path $Workspace 'state/lifecycle-test.png'
    # Use the RGB fixture from AttachmentFileFixtures.
    $png = [Convert]::FromBase64String('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNQCl0FAAG+ASLLfU1FAAAAAElFTkSuQmCC')
    [IO.File]::WriteAllBytes($file, $png)
    try {
        $csrf = $Session.Cookies.GetCookies([uri]$status.Url)['CSRF-TOKEN'].Value
        $reply = Invoke-WebRequest "$($status.Url)/Services/Attachments/WarehouseAttachment/Upload" -NoProxy -TimeoutSec 15 -WebSession $Session -Method Post -Headers @{
            'X-CSRF-TOKEN' = [uri]::UnescapeDataString($csrf)
        } -Form @{ OwnerKind = 'PurchaseOrder'; OwnerId = $PurchaseId; File = Get-Item -LiteralPath $file }
        $uploaded = $reply.Content | ConvertFrom-Json
        @{ Id = $uploaded.Id; Hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($png)) }
    } finally { [IO.File]::Delete($file) }
}

function Test-LinkedAttachment($Session, $Attachment) {
    $reply = Invoke-WebRequest "$($status.Url)/Services/Attachments/WarehouseAttachment/Download?id=$($Attachment.Id)" -NoProxy -TimeoutSec 15 -WebSession $Session
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([byte[]]$reply.Content)) -ceq $Attachment.Hash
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
    $linked = Add-LinkedAttachment $initial $seed.PurchaseOrder
    Assert (Test-LinkedAttachment $initial $linked) 'Native attachment upload and download bytes agree'
    $order = Post $initial 'Sales/SalesOrder/Retrieve' @{ Id = $seed.SalesOrder }
    $draft = Post $initial 'Sales/SalesOrder/Retrieve' @{ Id = $seed.DraftSalesOrder }
    Capture-Browser 'before-resume' $draft.Entity.Number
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
    Capture-Browser 'after-resume' $draftAfter.Entity.Number
    $orderAfter = Post $next 'Sales/SalesOrder/Retrieve' @{ Id = $seed.SalesOrder }
    $transferAfter = Post $next 'Transfers/WarehouseTransfer/Retrieve' @{ Id = $seed.Transfer }
    Assert (($draft | ConvertTo-Json -Depth 8 -Compress) -ceq ($draftAfter | ConvertTo-Json -Depth 8 -Compress)) 'Draft persisted across PowerShell sessions'
    Assert (($order | ConvertTo-Json -Depth 8 -Compress) -ceq ($orderAfter | ConvertTo-Json -Depth 8 -Compress)) 'Sales order and reservation persisted'
    Assert (($transfer | ConvertTo-Json -Depth 8 -Compress) -ceq ($transferAfter | ConvertTo-Json -Depth 8 -Compress)) 'Dispatched transfer persisted'
    Assert (Test-LinkedAttachment $next $linked) 'Linked attachment survived Stop and Resume'
    $edited = Post $next 'Sales/SalesOrder/Update' @{
        Id = $seed.DraftSalesOrder; Revision = [string]$draftAfter.Entity.Revision; WarehouseId = $seed.Warehouses[0]
        CustomerId = $seed.Customers[0]; OrderDate = [DateTime]::Today.ToString('yyyy-MM-dd')
        Lines = @(@{ LineId = '1'; ProductId = $seed.Products[0].Id; UnitMeasureId = $seed.Units[2]; Quantity = '5'; UnitPrice = '100000' })
    }
    Assert ($edited.Id -ceq $seed.DraftSalesOrder -and $edited.Revision -ne $draftAfter.Entity.Revision) 'Resumed Draft saved as a new revision'
    Deliver-Remainder $next $seed
    Stop-Trial
    $following = Start-Session
    $liveTransfer = Post $following 'Transfers/WarehouseTransfer/Retrieve' @{ Id = $seed.Transfer }
    $null = Post $following 'Transfers/WarehouseTransfer/Receive' @{
        Id = $seed.Transfer; Revision = [string]$liveTransfer.Entity.Revision; OperationId = [guid]::NewGuid()
    }
    $t2 = @(Read-Facts $status.Database)
    Assert (($t2 -join ',') -ceq '1|60.000000|0.000000|600000.000000,2|30.000000|0.000000|300000.000000') 'Independent T2 after second resume'
    Stop-Trial

    $bad = & "$dev/Backup-Dev.ps1" -Workspace $Workspace
    [IO.File]::AppendAllText((Join-Path $Workspace "backups/$($bad.Id)/database.bak"), 'tampered')
    Assert (Expect-Rejection { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $bad.Id } 'SHA-256') 'Tampered backup rejected'
    Assert (Expect-Rejection { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId ([guid]::NewGuid().ToString('N')) } 'No complete') 'Missing backup rejected'
    Assert ((& "$dev/Get-DevStatus.ps1" -Workspace $Workspace).DatabaseId -ceq $status.DatabaseId) 'Rejected restore preserves active identity'
    $restored = & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id
    Assert ($restored.DatabaseId -cne $status.DatabaseId) 'Backup restored into a separate generation'
    $t1Session = Start-Session
    Assert (((Read-Facts $restored.Database) -join ',') -ceq ($t1 -join ',')) 'Restored SQL checkpoint matches T1'
    Assert (((Read-Facts $status.Database) -join ',') -ceq ($t2 -join ',')) 'Previous active SQL checkpoint still matches T2'
    $file = Invoke-Context { param($w) Join-Path (Get-DatabasePaths $w $w.State.Database).Upload 'checkpoint.txt' }
    Assert ((Get-Content -LiteralPath $file) -ceq 'synthetic-upload-T1') 'Filesystem upload restored with the SQL generation'
    Assert (Test-LinkedAttachment $t1Session $linked) 'Restored linked attachment matches original bytes'
    Deliver-Remainder $t1Session $seed
    Assert (@(Read-Facts $restored.Database)[0] -ceq '1|60.000000|0.000000|600000.000000') 'Posting continued on restored T1'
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
