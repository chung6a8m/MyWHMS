#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReportDirectory,
    [string]$BuildsDirectory,
    [ValidateSet('WHMS-05R', 'WHMS-06A')][string]$Increment = 'WHMS-05R'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $root 'scripts/build/QualificationProvenance.ps1')
$head = Assert-QualificationHead $root
$report = [IO.Path]::GetFullPath($ReportDirectory)
if (!$BuildsDirectory) { $BuildsDirectory = Join-Path $report 'builds' }
$builds = [IO.Path]::GetFullPath($BuildsDirectory)
if (Test-Path -LiteralPath (Join-Path $report 'qualification.json')) {
    throw 'Use a new report directory so previous qualification evidence is retained.'
}
$null = New-Item -ItemType Directory -Path $report -Force
$receipt = [ordered]@{ increment = $Increment; head = $head; status = 'FAILED'; checks = [ordered]@{} }

function Invoke-QualificationCheck([string]$Name, [scriptblock]$Action) {
    $log = Join-Path $report "$Name.log"
    try {
        & $Action *> $log
        if (!$receipt.checks.Contains($Name)) { $receipt.checks[$Name] = @{ status = 'PASS' } }
        $receipt.checks[$Name].log = "$Name.log"
    } catch {
        $_ | Out-File -LiteralPath $log -Append
        $receipt.checks[$Name] = @{ status = 'FAILED'; log = "$Name.log"; error = $_.Exception.Message }
    }
    Write-Host "$Name $($receipt.checks[$Name].status)"
}

function Get-QualifiedBuild([string]$Name, [string]$ExpectedHead, [switch]$Baseline) {
    $directory = Join-Path $builds $Name
    $published = Join-Path $directory 'published'
    $manifestPath = Join-Path $directory 'publish-provenance.json'
    if (!(Test-Path -LiteralPath $manifestPath)) {
        $arguments = @{ Qualification = $true; ReportDirectory = $directory }
        if ($Baseline) { $arguments.BaselineRef = $ExpectedHead }
        & ./scripts/build/Invoke-BuildSmoke.ps1 @arguments
    }
    $manifest = Get-Content -Raw -LiteralPath $manifestPath | ConvertFrom-Json
    if ($manifest.schemaVersion -ne 1 -or $manifest.head -cne $ExpectedHead -or !$manifest.files.Count) {
        throw "Invalid publish manifest for $Name."
    }
    Assert-PublishInventory $published $manifest.files
    $receipt.checks["build-$Name"] = @{
        status = 'PASS'; head = $ExpectedHead; files = $manifest.files.Count
        provenanceSha256 = (Get-FileHash -LiteralPath $manifestPath).Hash
        assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $published 'MyWHMS.Web.dll')).Hash
    }
}

$baselineHeads = [ordered]@{
    'baseline-02c' = '1a1a6abf9dd3337051e23cce75d09415ea19b478'
    'baseline-02d' = 'b754950d4d03dec69b7fc19fc64f0a5d6ef77fe0'
    'baseline-0700' = '999c322e92d60999ed76a4de28092d4c0266603d'
    'baseline-0800' = '3ff2d936a36dd2f2fae10a46e6164bc488be6950'
    'baseline-03a' = '1e4f9807ca9256ac0cd880da4e2c8a8a7790fc43'
    'baseline-1100' = 'f64f199ec3286f21bceede72b3b7b4a09c039ee7'
    'baseline-1200' = '713290100ca9c558908f69cac315bebc49fa90c2'
    'baseline-1400' = 'e49719d5f5b4e67fb72d3b3df1ab4618545b1b1a'
    'baseline-1600' = '9565e97e7c99f4890f5e4e73194cf42d06770ee0'
    'baseline-1800' = '9a25af1ee5513d07414bb5245d186e03b2462e95'
    'baseline-1900' = '61dc492ca130965227488af281c6c2f890c43ba7'
    'whms-05b' = 'e4853082c30ae82293109528b882a7d6b2413c4a'
    'whms-05c' = '4785f8ca2d2fb6867b29680bb3688e3b7273b831'
}

Push-Location -LiteralPath $root
try {
    $candidate = "candidate-$($head.Substring(0, 12))"
    $qualification = [ordered]@{}
    $qualification[$candidate] = $head
    foreach ($entry in $baselineHeads.GetEnumerator()) { $qualification[$entry.Key] = $entry.Value }
    foreach ($entry in $qualification.GetEnumerator()) {
        Invoke-QualificationCheck "build-$($entry.Key)" { Get-QualifiedBuild $entry.Key $entry.Value -Baseline:($entry.Key -ne $candidate) }
    }

    $candidateApplication = Join-Path $builds "$candidate/published"
    $inventoryInputs = @{
        ApplicationDirectory = $candidateApplication
        PreviousHead = $baselineHeads['baseline-02c']
        PreviousApplicationDirectory = Join-Path $builds 'baseline-02c/published'
        DocumentBaselineDirectory = Join-Path $builds 'baseline-02d/published'
        BindingBaselineDirectory = Join-Path $builds 'baseline-0700/published'
        PurchasingBaselineDirectory = Join-Path $builds 'baseline-0800/published'
        SalesBaselineDirectory = Join-Path $builds 'baseline-03a/published'
        CommercialBaselineDirectory = Join-Path $builds 'baseline-1100/published'
        TransferBaselineDirectory = Join-Path $builds 'baseline-1200/published'
        AdjustmentBaselineDirectory = Join-Path $builds 'baseline-1400/published'
        CountBaselineDirectory = Join-Path $builds 'baseline-1600/published'
        WarehouseBaselineDirectory = Join-Path $builds 'baseline-1800/published'
        ReturnBaselineDirectory = Join-Path $builds 'baseline-1900/published'
        ReturnHistoryBaselineDirectory = Join-Path $builds 'whms-05b/published'
        CollaborationBaselineDirectory = Join-Path $builds 'whms-05c/published'
        ReportDirectory = Join-Path $report 'inventory'
    }
    if (@($qualification.Keys | Where-Object { $receipt.checks["build-$_"].status -ne 'PASS' }).Count -eq 0) {
        Invoke-QualificationCheck inventory { & ./tests/inventory-core/Invoke-InventoryAcceptance.ps1 -Increment $Increment @inventoryInputs }
    } else { $receipt.checks.inventory = @{ status = 'NOT_VERIFIED'; reason = 'A required qualified build failed.' } }

    if ($receipt.checks["build-$candidate"].status -eq 'PASS') {
        $completeParity = $Increment -eq 'WHMS-06A'
        $lastMigration = if ($completeParity) { 23 } else { 22 }
        $migrations = @(3..$lastMigration | ForEach-Object { [long](20261207000000 + $_ * 10000) })
        Invoke-QualificationCheck http-browser {
            & ./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser -Purchasing -Sales -Transfers `
                -Adjustments -Counts -Returns -Reports -Attachments -Todo -AdditionalMigration $migrations `
                -ParityCompletion:$completeParity `
                -ApplicationDirectory $candidateApplication -ReportDirectory (Join-Path $report 'http-browser')
        }
    } else { $receipt.checks['http-browser'] = @{ status = 'NOT_VERIFIED'; reason = 'The candidate qualified build failed.' } }

    Invoke-QualificationCheck foundation { & ./tests/foundation/Invoke-FoundationPractice.ps1 -ReportDirectory (Join-Path $report 'foundation') }
    Invoke-QualificationCheck foundation-cleanup { & ./tests/foundation/Test-FoundationCleanup.ps1 }
    Invoke-QualificationCheck acceptance-provenance { & ./tests/masterdata/Test-AcceptanceProvenance.ps1 }
    Invoke-QualificationCheck source-inventory {
        python tests/porting/Test-SourceInventory.py
        if ($LASTEXITCODE -ne 0) { throw "Source inventory exited $LASTEXITCODE." }
    }
    Invoke-QualificationCheck vendor-integrity {
        python scripts/vendor/vendor.py verify --ref $head
        if ($LASTEXITCODE -ne 0) { throw "Vendor verification exited $LASTEXITCODE." }
    }
    Invoke-QualificationCheck vendor-contracts {
        python -m unittest discover -s scripts/vendor -p test_vendor.py
        if ($LASTEXITCODE -ne 0) { throw "Vendor tests exited $LASTEXITCODE." }
    }
    $null = Assert-QualificationHead $root $head
    if (@($receipt.checks.Values | Where-Object status -NE 'PASS').Count -eq 0) { $receipt.status = 'PASS' }
} finally {
    Pop-Location
    $receipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $report 'qualification.json') -Encoding utf8
}
if ($receipt.status -ne 'PASS') { throw "$Increment qualification has failed or unverified checks. Inspect qualification.json and raw logs." }
