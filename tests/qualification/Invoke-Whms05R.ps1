#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReportDirectory,
    [string]$BuildsDirectory,
    [string]$ScratchRoot,
    [ValidateSet('WHMS-05R', 'WHMS-06A')][string]$Increment = 'WHMS-05R'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $root 'scripts/build/QualificationPaths.ps1')
. (Join-Path $root 'scripts/build/QualificationCache.ps1')
$head = Assert-QualificationHead $root
$report = Get-QualificationPlainDirectory $ReportDirectory
$paths = Get-QualificationPaths -CacheRoot $BuildsDirectory -ScratchRoot $ScratchRoot
$builds = Get-QualificationPlainDirectory $paths.cacheRoot
$scratch = Get-QualificationPlainDirectory $paths.scratchRoot
Assert-QualificationDisjointDirectories @($root, $report, $builds, $scratch)
if ((Test-Path -LiteralPath $report) -and (Get-ChildItem -LiteralPath $report -Force | Select-Object -First 1)) {
    throw 'Use a new report directory so previous qualification evidence is retained.'
}
$null = New-Item -ItemType Directory -Path $report -Force
$receipt = [ordered]@{ increment = $Increment; head = $head; status = 'FAILED'; checks = [ordered]@{}
    storageRoots = @{ report = $report; cache = $builds; scratch = $scratch } }
$qualifiedPublishes = @{}
$effectiveContexts = @{}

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

function Get-QualifiedBuild([string]$Name, [string]$ExpectedHead) {
    $request = @{ Repository = $root; SourceRef = $ExpectedHead; ToolchainSourceRef = $head; Configuration = 'Release' }
    $artifact = Get-VerifiedQualificationPublish $request $builds $scratch -ReportDirectory (Join-Path $report "preparation/$Name")
    $qualifiedPublishes[$Name] = $artifact
    $effectiveContexts[$ExpectedHead] = $artifact.identity
    $verified = Read-QualifiedPublish $artifact.publishPath $ExpectedHead $artifact.identity
    $manifestPath = Join-Path $report "manifests/$Name.json"
    Copy-Item -LiteralPath $verified.manifestPath -Destination $manifestPath
    if ((Get-FileHash -LiteralPath $manifestPath).Hash -cne $artifact.manifestSha256) { throw "Publish manifest changed for '$Name'." }
    $receipt.checks["build-$Name"] = @{
        status = 'PASS'; head = $ExpectedHead; files = $verified.fileCount
        buildKey = $artifact.identity.key; cacheDisposition = $artifact.disposition
        provenancePath = "manifests/$Name.json"; provenanceSha256 = $artifact.manifestSha256
        assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $artifact.publishPath 'MyWHMS.Web.dll')).Hash
    }
    if ($artifact.diagnosticsDirectory) {
        $receipt.checks["build-$Name"].diagnostics = [IO.Path]::GetRelativePath($report, $artifact.diagnosticsDirectory)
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

$originalTemp = $env:TEMP
$originalTmp = $env:TMP
$scope = $null
$runComplete = $false
Push-Location -LiteralPath $root
try {
    $scope = New-QualificationScratch $scratch
    $env:TEMP = $env:TMP = $scope.path
    $null = New-Item -ItemType Directory -Path (Join-Path $report 'manifests')
    $candidate = "candidate-$($head.Substring(0, 12))"
    $qualification = [ordered]@{}
    $qualification[$candidate] = $head
    foreach ($entry in $baselineHeads.GetEnumerator()) { $qualification[$entry.Key] = $entry.Value }
    $inventoryArtifactNames = @($qualification.Keys)
    $warehouseBaselineName = 'warehouse-sql-baseline'
    $warehouseBaselineHead = '05896fed439755dc45aa844f7d13783eb97f2d9d'
    $qualification[$warehouseBaselineName] = $warehouseBaselineHead
    foreach ($entry in $qualification.GetEnumerator()) {
        Invoke-QualificationCheck "build-$($entry.Key)" { Get-QualifiedBuild $entry.Key $entry.Value }
    }

    $candidateApplication = $qualifiedPublishes[$candidate].publishPath
    $inventoryInputs = @{
        ApplicationDirectory = $candidateApplication
        ExpectedBuildContexts = $effectiveContexts
        PreviousHead = $baselineHeads['baseline-02c']
        PreviousApplicationDirectory = $qualifiedPublishes['baseline-02c'].publishPath
        DocumentBaselineDirectory = $qualifiedPublishes['baseline-02d'].publishPath
        BindingBaselineDirectory = $qualifiedPublishes['baseline-0700'].publishPath
        PurchasingBaselineDirectory = $qualifiedPublishes['baseline-0800'].publishPath
        SalesBaselineDirectory = $qualifiedPublishes['baseline-03a'].publishPath
        CommercialBaselineDirectory = $qualifiedPublishes['baseline-1100'].publishPath
        TransferBaselineDirectory = $qualifiedPublishes['baseline-1200'].publishPath
        AdjustmentBaselineDirectory = $qualifiedPublishes['baseline-1400'].publishPath
        CountBaselineDirectory = $qualifiedPublishes['baseline-1600'].publishPath
        WarehouseBaselineDirectory = $qualifiedPublishes['baseline-1800'].publishPath
        ReturnBaselineDirectory = $qualifiedPublishes['baseline-1900'].publishPath
        ReturnHistoryBaselineDirectory = $qualifiedPublishes['whms-05b'].publishPath
        CollaborationBaselineDirectory = $qualifiedPublishes['whms-05c'].publishPath
        ReportDirectory = Join-Path $report 'inventory'
    }
    if (@($inventoryArtifactNames | Where-Object { $receipt.checks["build-$_"].status -ne 'PASS' }).Count -eq 0) {
        Invoke-QualificationCheck inventory { & ./tests/inventory-core/Invoke-InventoryAcceptance.ps1 -Increment $Increment @inventoryInputs }
    } else { $receipt.checks.inventory = @{ status = 'NOT_VERIFIED'; reason = 'A required qualified build failed.' } }

    if ($receipt.checks["build-$candidate"].status -eq 'PASS' -and $receipt.checks["build-$warehouseBaselineName"].status -eq 'PASS') {
        $completeParity = $Increment -eq 'WHMS-06A'
        $lastMigration = if ($completeParity) { 23 } else { 22 }
        $migrations = @(3..$lastMigration | ForEach-Object { [long](20261207000000 + $_ * 10000) })
        Invoke-QualificationCheck http-browser {
            & ./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser -Purchasing -Sales -Transfers `
                -Adjustments -Counts -Returns -Reports -Attachments -Todo -AdditionalMigration $migrations `
                -ParityCompletion:$completeParity `
                -ApplicationDirectory $candidateApplication -ExpectedBuildContext $effectiveContexts[$head] `
                -BaselineApplicationDirectory $qualifiedPublishes[$warehouseBaselineName].publishPath `
                -ExpectedBaselineBuildContext $effectiveContexts[$warehouseBaselineHead] -ReportDirectory (Join-Path $report 'http-browser')
        }
    } else { $receipt.checks['http-browser'] = @{ status = 'NOT_VERIFIED'; reason = 'The candidate or warehouse SQL baseline build failed.' } }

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
    $runComplete = $true
} finally {
    Pop-Location
    $env:TEMP = $originalTemp
    $env:TMP = $originalTmp
    foreach ($artifact in $qualifiedPublishes.Values) { $artifact.lease.Dispose() }
    if ($scope) {
        $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $report 'qualification.json') -Encoding utf8
        Invoke-QualificationCheck scratch-cleanup { Remove-QualificationScratch $scope }
        Invoke-QualificationCheck scratch-inventory {
            $receipt.scratchAfterCleanup = Get-QualificationDirectoryStorage 'scratch' $scope.path $false
        }
    }
    if ($runComplete -and @($receipt.checks.Values | Where-Object status -NE 'PASS').Count -eq 0) { $receipt.status = 'PASS' }
    $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $report 'qualification.json') -Encoding utf8
}
if ($receipt.status -ne 'PASS') { throw "$Increment qualification has failed or unverified checks. Inspect qualification.json and raw logs." }
