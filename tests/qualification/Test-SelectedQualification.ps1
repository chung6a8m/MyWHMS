#Requires -Version 7.0
param([string]$ReportDirectory = (Join-Path ([IO.Path]::GetTempPath()) "whms-selected-$([guid]::NewGuid().ToString('N'))"))

$ErrorActionPreference = 'Stop'
$report = (New-Item -ItemType Directory -Path $ReportDirectory).FullName
$repository = Join-Path $report 'fixture'
$scratchRoot = Join-Path $report 'scratch'
$defaultRoot = Join-Path $report 'project-defaults'
$planPath = Join-Path $report 'plan.json'
$driverPath = 'tests/qualification/Invoke-Requalification.ps1'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path

function Write-FixtureFile([string]$RelativePath, [string]$Contents) {
    $path = Join-Path $repository $RelativePath
    $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $path))
    Set-Content -LiteralPath $path -Value $Contents
}

function Invoke-FixtureGit([string[]]$Arguments) {
    git -C $repository @Arguments
    if ($LASTEXITCODE) { throw 'Fixture Git failed.' }
}

function Assert-Test($Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}

Write-FixtureFile 'app.txt' 'Historical source'
Invoke-FixtureGit @('init', '--quiet')
Invoke-FixtureGit @('add', '--all')
$commit = @('-c', 'user.name=Qualification Fixture', '-c', 'user.email=fixture@example.invalid',
    '-c', 'commit.gpgsign=false', 'commit', '--quiet', '-m')
Invoke-FixtureGit ($commit + 'Baseline')
$baseline = Invoke-FixtureGit @('rev-parse', 'HEAD')
Write-FixtureFile 'app.txt' 'Warehouse SQL baseline source'
Invoke-FixtureGit @('add', '--all')
Invoke-FixtureGit ($commit + 'Warehouse SQL baseline')
$warehouseBaseline = Invoke-FixtureGit @('rev-parse', 'HEAD')

Write-FixtureFile $driverPath (Get-Content -LiteralPath (Join-Path $root $driverPath) -Raw)
Write-FixtureFile 'scripts/build/CurrentBusinessContract.ps1' (Get-Content -LiteralPath "$root/scripts/build/CurrentBusinessContract.ps1" -Raw)
Write-FixtureFile 'tests/qualification/fixtures/CurrentBusinessReceipt.ps1' (Get-Content -LiteralPath "$root/tests/qualification/fixtures/CurrentBusinessReceipt.ps1" -Raw)
Write-FixtureFile 'tests/qualification/Invoke-Whms05R.ps1' (Get-Content -LiteralPath "$root/tests/qualification/Invoke-Whms05R.ps1" -Raw)
Write-FixtureFile 'scripts/build/RequalificationPlan.ps1' (Get-Content -LiteralPath "$root/scripts/build/RequalificationPlan.ps1" -Raw)
Write-FixtureFile 'scripts/build/BuildProfiles.ps1' (Get-Content -LiteralPath "$root/scripts/build/BuildProfiles.ps1" -Raw)
Write-FixtureFile 'src/MyWHMS.Web/packages.lock.json' '{}'
Write-FixtureFile 'src/MyWHMS.Web/packages.laptop-win-x64.lock.json' '{}'
Write-FixtureFile 'scripts/build/QualificationPaths.ps1' (Get-Content -LiteralPath "$root/scripts/build/QualificationPaths.ps1" -Raw)
Write-FixtureFile 'scripts/build/QualificationMetrics.ps1' (Get-Content -LiteralPath "$root/scripts/build/QualificationMetrics.ps1" -Raw)
Write-FixtureFile 'scripts/build/QualificationStorage.ps1' (Get-Content -LiteralPath "$root/scripts/build/QualificationStorage.ps1" -Raw)
Write-FixtureFile 'scripts/build/ToolchainPins.ps1' (Get-Content -LiteralPath "$root/scripts/build/ToolchainPins.ps1" -Raw)
Write-FixtureFile 'scripts/build/QualificationProvenance.ps1' @'
function Assert-QualificationHead($Repository, $ExpectedHead) {
    $head = git -C $Repository rev-parse HEAD
    if ($LASTEXITCODE -or ($ExpectedHead -and $head -cne $ExpectedHead)) { throw 'Unexpected HEAD.' }
    $head
}
function Assert-QualificationBuildContext($Actual, $Expected) {
    if ($Actual.key -notmatch '^[0-9A-F]{64}$' -or ($Expected -and $Actual.key -cne $Expected.key)) { throw 'Wrong fixture context.' }
}
function Assert-QualificationBuildObservation($Actual) {
    if ($Actual.inputs.sourceSha -notmatch '^[0-9a-f]{40}$') { throw 'Missing fixture source identity.' }
}
function Assert-QualificationPublishProfile($Actual) {
    if ($Actual.inputs.buildProfile.name -cne 'LaptopWinX64') { throw 'Wrong fixture publication profile.' }
}
function Read-QualifiedPublish($Candidate, $Head, $Context) {
    $manifest = Join-Path (Split-Path -Parent $Candidate) 'publish-provenance.json'
    $body = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json -AsHashtable
    if ($body.head -cne $Head) { throw 'Unexpected fixture publish head.' }
    Assert-QualificationBuildContext $body.buildContext $Context
    @{ manifestPath = $manifest; fileCount = $body.files.Count }
}
'@
Write-FixtureFile 'scripts/build/QualificationCache.ps1' @'
. (Join-Path $PSScriptRoot 'QualificationStorage.ps1')
function Get-QualificationPlainDirectory([string]$Path) { [IO.Path]::GetFullPath($Path) }
function New-QualificationScratch($Root) {
    @{ path = (New-Item -ItemType Directory -Path (Join-Path $Root 'owned')).FullName }
}
function Remove-QualificationScratch($Scratch) {
    if ($env:WHMS_SELECTED_FIXTURE_MODE -eq 'cleanup-failure') {
        Set-Content -LiteralPath (Join-Path $Scratch.path 'retained.txt') -Value 'Simulated locked scratch.'
        throw 'Simulated locked scratch.'
    }
    [IO.Directory]::Delete($Scratch.path)
}
function Get-QualificationBuildIdentity($Request) {
    $identity = @{ schemaVersion = 1; key = $Request.SourceRef.ToUpperInvariant().PadRight(64, '0'); inputs = @{ sourceSha = $Request.SourceRef } }
    if ($Request.BuildProfile) {
        $identity.schemaVersion = 2
        $identity.inputs.buildProfile = Get-WhmsBuildProfile $Request.BuildProfile
        $identity.inputs.profileLock = Get-WhmsProfileLockIdentity $Request.Repository $Request.SourceRef $identity.inputs.buildProfile
        if ($env:WHMS_SELECTED_FIXTURE_MODE -eq 'current-laptop-wrong-lock') { $identity.inputs.profileLock.sha256 = '0' * 64 }
    }
    $identity
}
function Get-VerifiedQualificationPublish($Request, $CacheRoot, $ScratchRoot, $ReportDirectory) {
    $null = [IO.Directory]::CreateDirectory($CacheRoot)
    Add-Content -LiteralPath (Join-Path $CacheRoot 'calls.log') -Value $Request.SourceRef
    if ($Request.ToolchainSourceRef -cne (git -C $Request.Repository rev-parse HEAD)) { throw 'Wrong active toolchain source.' }
    if ($env:WHMS_SELECTED_FIXTURE_MODE -eq 'prepare-failure' -and $Request.SourceRef -cne $Request.ToolchainSourceRef) {
        throw 'Simulated required historical build failure.'
    }
    if (($env:WHMS_SELECTED_FIXTURE_MODE -eq 'full-failure' -and $Request.SourceRef -ceq '1a1a6abf9dd3337051e23cce75d09415ea19b478') -or
        ($env:WHMS_SELECTED_FIXTURE_MODE -eq 'full-warehouse-failure' -and $Request.SourceRef -ceq '05896fed439755dc45aa844f7d13783eb97f2d9d')) {
        throw 'Simulated full-run required historical build failure.'
    }
    $identity = Get-QualificationBuildIdentity $Request
    $entry = Join-Path $CacheRoot $identity.key
    $publish = Join-Path $entry 'published'
    $null = [IO.Directory]::CreateDirectory($publish)
    $dll = Join-Path $publish 'MyWHMS.Web.dll'
    Set-Content -LiteralPath $dll -Value $Request.SourceRef
    $path = Join-Path $entry 'publish-provenance.json'
    @{ schemaVersion = (1 + $identity.schemaVersion); head = $Request.SourceRef; buildContext = $identity; files = @(
        @{ path = 'MyWHMS.Web.dll'; sha256 = (Get-FileHash -LiteralPath $dll).Hash }) } |
        ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $path
    @{ identity = $identity; entryDirectory = $entry; publishPath = $publish; manifestPath = $path
        manifestSha256 = (Get-FileHash -LiteralPath $path).Hash; disposition = 'MISS'; lease = [IO.MemoryStream]::new() }
}
'@
Write-FixtureFile 'scripts/build/runtime/Invoke-RuntimeSmoke.ps1' @'
param($PublishDirectory, $ReportDirectory, $ExpectedPublishHead, $ExpectedBuildContext)
if ($env:TEMP -notlike '*scratch*owned' -or !$ExpectedBuildContext -or !$ExpectedPublishHead) { throw 'Missing scoped environment or context.' }
if ($env:WHMS_SELECTED_FIXTURE_MODE -in 'missing-raw', 'candidate-missing-raw') { return }
$null = [IO.Directory]::CreateDirectory($ReportDirectory)
@{ status = 'passed'; head = (git -C (Join-Path $PSScriptRoot '../../..') rev-parse HEAD)
    artifactSourceSha = $ExpectedPublishHead; coreRuntime = '10.0.16'; aspNetCoreRuntime = '10.0.16'; sqlVersion = 'fixture'
    publishProvenance = @{ manifestSha256 = (Get-FileHash -LiteralPath (Join-Path (Split-Path -Parent $PublishDirectory) 'publish-provenance.json')).Hash }
    publishAssemblySha256 = (Get-FileHash -LiteralPath (Join-Path $PublishDirectory 'MyWHMS.Web.dll')).Hash
    assertions = @(1..37 | ForEach-Object { @{ name = "fixture-$_"; passed = $true } }) } | ConvertTo-Json -Depth 10 |
    Set-Content -LiteralPath (Join-Path $ReportDirectory 'runtime-smoke.json')
$path = Join-Path $ReportDirectory 'runtime-smoke.json'
$body = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable
if ($ExpectedBuildContext.inputs.buildProfile.name -ceq 'LaptopWinX64') {
    $body.processArchitecture = 'X64'
    $body.applicationExecutable = 'fixture-dotnet'
    $body.applicationCoreClr = 'fixture-coreclr'
    $body.assertions += @(
        'published artifact runs under Windows x64 dotnet'
        'HTTP application uses the same x64 dotnet host and exact CLR as the published runtime fixture'
        'Windows SkiaSharp encodes and decodes two distinct PNG pixels'
        'Windows Magick.NET flips the PNG and preserves both colors'
        'Windows SQLite native engine executes a disposable in-memory query'
    ) | ForEach-Object { @{ name = $_; passed = $true } }
}
switch ($env:WHMS_SELECTED_FIXTURE_MODE) {
    'candidate-failed-assertion' { $body.assertions[0].passed = $false }
    'candidate-wrong-manifest' { $body.publishProvenance.manifestSha256 = '0' * 64 }
    'candidate-wrong-source' { $body.artifactSourceSha = '0' * 40 }
}
$body | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $path
'@
Write-FixtureFile 'tests/masterdata/Invoke-MasterDataAcceptance.ps1' @'
param($Scope, $ApplicationDirectory, $ReportDirectory, $ExpectedBuildContext, $BaselineApplicationDirectory, $ExpectedBaselineBuildContext,
    [switch]$WarehouseSecurity, [switch]$Browser,
    [switch]$ParityCompletion, [long[]]$AdditionalMigration, [switch]$Purchasing, [switch]$Sales, [switch]$Transfers,
    [switch]$Adjustments, [switch]$Counts, [switch]$Returns, [switch]$Reports, [switch]$Attachments, [switch]$Todo)
if ($Scope -ceq 'current-business') {
    if ($BaselineApplicationDirectory -or $ExpectedBaselineBuildContext -or !$ExpectedBuildContext -or
        !($WarehouseSecurity -and $Browser -and $ParityCompletion -and $Purchasing -and $Sales -and $Transfers -and
          $Adjustments -and $Counts -and $Returns -and $Reports -and $Attachments -and $Todo) -or $AdditionalMigration.Count -ne 21) {
        throw 'The current browser adapter omitted feature coverage or received history.'
    }
    . (Join-Path $PSScriptRoot '../../scripts/build/CurrentBusinessContract.ps1')
    . (Join-Path $PSScriptRoot '../qualification/fixtures/CurrentBusinessReceipt.ps1')
    $head = git -C (Join-Path $PSScriptRoot '../..') rev-parse HEAD
    $manifest = (Get-FileHash -LiteralPath (Join-Path (Split-Path -Parent $ApplicationDirectory) 'publish-provenance.json')).Hash
    $raw = New-CurrentBusinessReceiptFixture masterdata $head $manifest (Get-FileHash -LiteralPath "$ApplicationDirectory/MyWHMS.Web.dll").Hash
    $contract = Get-CurrentBusinessContract masterdata
    $null = [IO.Directory]::CreateDirectory($ReportDirectory)
    foreach ($file in $contract.requiredLogs) { Set-Content -LiteralPath (Join-Path $ReportDirectory $file) -Value 'Synthetic current log' }
    foreach ($file in $contract.browserFiles) {
        $path = Join-Path $ReportDirectory $file
        $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $path))
        $check = if ($file -like '*exact-decimal*') { @{ check = 'fixture'; status = 'passed' } }
            elseif ($file -like '*master-grid-excel*') { 'fixture' } else { @{ name = 'fixture' } }
        @{ status = 'passed'; chrome = 'fixture'; checks = @($check); pageErrors = @(); consoleErrors = @() } |
            ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $path
    }
    switch ($env:WHMS_SELECTED_FIXTURE_MODE) {
        'current-browser-wrong-scope' { $raw.scope = 'full' }
        'current-browser-missing-group' { $raw.checks.Remove('warehouseContracts') }
        'current-browser-failed-group' { $raw.checks.http = 'failed' }
        'current-browser-wrong-source' { $raw.head = '0' * 40 }
        'current-browser-wrong-manifest' { $raw.publishProvenance.manifestSha256 = '0' * 64 }
        'current-browser-wrong-assembly' { $raw.assemblySha256 = '0' * 64 }
        'current-browser-missing-feature' { $raw.transfers = $false }
        'current-browser-cleanup-failure' { $raw.cleanup = 'failed' }
        'current-browser-missing-json' { Remove-Item -LiteralPath (Join-Path $ReportDirectory 'browser/returns/browser.json') }
        'current-browser-missing-log' { Remove-Item -LiteralPath (Join-Path $ReportDirectory 'master-data-http.log') }
        'current-browser-failed-decimal' {
            $path = Join-Path $ReportDirectory 'browser/exact-decimal-browser.json'
            $body = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable
            $body.checks[0].status = 'failed'
            $body | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $path
        }
    }
    $raw | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'master-data-acceptance.json')
    return
}
if (!$WarehouseSecurity -or !$Browser -or !$ParityCompletion -or $AdditionalMigration.Count -ne 21 -or !$ExpectedBuildContext) {
    throw 'The existing master-data adapter switches are missing.'
}
if ($env:WHMS_SELECTED_FIXTURE_MODE -like 'full-*' -and
    !($Purchasing -and $Sales -and $Transfers -and $Adjustments -and $Counts -and $Returns -and $Reports -and $Attachments -and $Todo)) {
    throw 'The full runner omitted feature coverage.'
}
$baselineManifest = Join-Path (Split-Path -Parent $BaselineApplicationDirectory) 'publish-provenance.json'
$baselineHead = (Get-Content -LiteralPath $baselineManifest -Raw | ConvertFrom-Json).head
if ($ExpectedBaselineBuildContext.inputs.sourceSha -cne $baselineHead -or $baselineHead -ceq $ExpectedBuildContext.inputs.sourceSha) {
    throw 'The Chrome adapter did not receive its declared historical SQL baseline and effective context.'
}
$null = [IO.Directory]::CreateDirectory($ReportDirectory)
$checks = @{}
foreach ($name in 'baseline', 'fresh', 'upgrade', 'repeat') { $checks[$name] = @{ status = 'passed' } }
foreach ($name in 'http', 'browser', 'contracts', 'warehouseContracts') { $checks[$name] = 'passed' }
@{ status = 'passed'; scope = 'full'; historicalUpgrade = 'INCLUDED'; cleanup = 'passed'; inputsMatchHead = $true; head = (git -C (Join-Path $PSScriptRoot '../..') rev-parse HEAD)
    browser = $true; checks = $checks; sqlVersion = 'fixture'; baseline = $baselineHead
    publishProvenance = @{ manifestSha256 = (Get-FileHash -LiteralPath (Join-Path (Split-Path -Parent $ApplicationDirectory) 'publish-provenance.json')).Hash }
    baselinePublishProvenance = @{ manifestSha256 = (Get-FileHash -LiteralPath $baselineManifest).Hash }
} | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'master-data-acceptance.json')
foreach ($file in 'baseline-sql.log', 'fresh-sql.log', 'fresh-warehouse-sql.log', 'master-data-http.log') {
    Set-Content -LiteralPath (Join-Path $ReportDirectory $file) -Value $file
}
foreach ($file in 'exact-decimal-browser.json', 'master-grid-excel/browser.json', 'profile/browser.json') {
    $path = Join-Path $ReportDirectory "browser/$file"
    $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $path))
    @{ status = 'passed'; chrome = 'fixture'; checks = @($file) } | ConvertTo-Json | Set-Content -LiteralPath $path
}
'@
Write-FixtureFile 'tests/inventory-core/Invoke-InventoryAcceptance.ps1' @'
[CmdletBinding()]
param($Scope, $Increment, $ApplicationDirectory, $PreviousHead, $PreviousApplicationDirectory, $DocumentBaselineDirectory,
    $BindingBaselineDirectory, $PurchasingBaselineDirectory, $SalesBaselineDirectory, $CommercialBaselineDirectory,
    $TransferBaselineDirectory, $AdjustmentBaselineDirectory, $CountBaselineDirectory, $WarehouseBaselineDirectory,
    $ReturnBaselineDirectory, $ReturnHistoryBaselineDirectory, $CollaborationBaselineDirectory, $ReportDirectory, $ExpectedBuildContexts)
if ($Scope -ceq 'current-business') {
    if ($Increment -cne 'WHMS-06A' -or $ExpectedBuildContexts.Count -ne 1 -or $PreviousHead -or $PreviousApplicationDirectory -or
        $DocumentBaselineDirectory -or $BindingBaselineDirectory -or $PurchasingBaselineDirectory -or $SalesBaselineDirectory -or
        $CommercialBaselineDirectory -or $TransferBaselineDirectory -or $AdjustmentBaselineDirectory -or $CountBaselineDirectory -or
        $WarehouseBaselineDirectory -or $ReturnBaselineDirectory -or $ReturnHistoryBaselineDirectory -or $CollaborationBaselineDirectory) {
        throw 'The current inventory adapter received history or omitted its current contract.'
    }
    . (Join-Path $PSScriptRoot '../../scripts/build/CurrentBusinessContract.ps1')
    . (Join-Path $PSScriptRoot '../qualification/fixtures/CurrentBusinessReceipt.ps1')
    $head = git -C (Join-Path $PSScriptRoot '../..') rev-parse HEAD
    if (!$ExpectedBuildContexts.Contains($head)) { throw 'The current inventory build identity is missing.' }
    $manifest = (Get-FileHash -LiteralPath (Join-Path (Split-Path -Parent $ApplicationDirectory) 'publish-provenance.json')).Hash
    $raw = New-CurrentBusinessReceiptFixture inventory $head $manifest (Get-FileHash -LiteralPath "$ApplicationDirectory/MyWHMS.Web.dll").Hash
    $null = [IO.Directory]::CreateDirectory($ReportDirectory)
    foreach ($file in (Get-CurrentBusinessContract inventory).requiredLogs) { Set-Content -LiteralPath (Join-Path $ReportDirectory $file) -Value 'Synthetic current log' }
    switch ($env:WHMS_SELECTED_FIXTURE_MODE) {
        'current-inventory-wrong-scope' { $raw.scope = 'full' }
        'current-inventory-missing-group' { $raw.checks.Remove('fixture-warehouse-hardening') }
        'current-inventory-failed-group' { $raw.checks.fixture.status = 'failed' }
        'current-inventory-wrong-source' { $raw.head = '0' * 40 }
        'current-inventory-wrong-manifest' { $raw.candidate.manifestSha256 = '0' * 64 }
        'current-inventory-wrong-assembly' { $raw.candidate.assemblySha256 = '0' * 64 }
        'current-inventory-cleanup-failure' { $raw.cleanup = 'failed' }
        'current-inventory-missing-log' { Remove-Item -LiteralPath (Join-Path $ReportDirectory 'fixture-restart.stdout.log') }
    }
    $raw | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'inventory-acceptance.json')
    return
}
$publishes = @($ApplicationDirectory, $PreviousApplicationDirectory, $DocumentBaselineDirectory, $BindingBaselineDirectory,
    $PurchasingBaselineDirectory, $SalesBaselineDirectory, $CommercialBaselineDirectory, $TransferBaselineDirectory,
    $AdjustmentBaselineDirectory, $CountBaselineDirectory, $WarehouseBaselineDirectory, $ReturnBaselineDirectory,
    $ReturnHistoryBaselineDirectory, $CollaborationBaselineDirectory)
if ($Increment -cne 'WHMS-06A' -or $ExpectedBuildContexts.Count -lt 14 -or
    @($publishes | Sort-Object -Unique).Count -ne 14 -or @($publishes | Where-Object { ![IO.Directory]::Exists($_) }).Count) {
    throw 'The inventory adapter omitted full-run prerequisites.'
}
foreach ($publish in $publishes) {
    $manifest = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $publish) 'publish-provenance.json') -Raw | ConvertFrom-Json
    if ($ExpectedBuildContexts[$manifest.head].key -cne $manifest.buildContext.key) { throw 'Wrong routed inventory context.' }
}
'@
Write-FixtureFile 'tests/foundation/Invoke-FoundationPractice.ps1' 'param($ReportDirectory)'
Write-FixtureFile 'tests/foundation/Test-FoundationCleanup.ps1' '# Routed foundation cleanup fixture'
Write-FixtureFile 'tests/masterdata/Test-AcceptanceProvenance.ps1' '# Routed acceptance provenance fixture'
Write-FixtureFile 'tests/porting/Test-SourceInventory.py' 'print("source inventory fixture")'
Write-FixtureFile 'scripts/vendor/vendor.py' 'print("vendor fixture")'
Write-FixtureFile 'scripts/vendor/test_vendor.py' @'
import unittest
class RoutingFixture(unittest.TestCase):
    def test_route(self):
        self.assertTrue(True)
'@

$registry = Get-Content -LiteralPath "$PSScriptRoot/suite-registry.json" -Raw | ConvertFrom-Json -AsHashtable
$registry.artifacts['runtime-baseline'].sourceSha = $baseline
$registry.artifacts['warehouse-sql-baseline'].sourceSha = $warehouseBaseline
Write-FixtureFile 'tests/qualification/suite-registry.json' (ConvertTo-Json $registry -Depth 15)
Invoke-FixtureGit @('add', '--all')
Invoke-FixtureGit ($commit + 'Candidate')
$head = Invoke-FixtureGit @('rev-parse', 'HEAD')
$plan = @{
    schemaVersion = 1; increment = 'DEV02-B-FIXTURE'; candidateSha = $head; reviewedBaseSha = $head
    environment = @{ powerShell = $PSVersionTable.PSVersion.ToString() }; workload = @{}
    review = @{ reviewer = 'Fixture'; rationale = 'Synthetic orchestration regression' }; changes = @(@{ fromSha = $head; toSha = $head; paths = @() })
    requiredCiJobs = @(); evidence = @(@{ id = 'pair'; disposition = 'EXECUTE'; gateIds = @('DEV02-B01'); suiteId = 'selected-runtime-pair'
        receiptPath = 'pair.json'; rationale = 'Whole synthetic adapter.' })
    suites = @(@{ id = 'selected-runtime-pair'; evidenceIds = @('pair'); arguments = @{}; artifactIds = @('candidate', 'runtime-baseline') })
    artifacts = @(@{ id = 'candidate'; role = 'candidate'; configuration = 'Release'; sourceSha = $head },
        @{ id = 'runtime-baseline'; role = 'baseline'; configuration = 'Release'; sourceSha = $baseline })
}

function Invoke-Case([string]$Name, [string]$ExpectedError, [switch]$UseDefaults) {
    $env:WHMS_SELECTED_FIXTURE_MODE = $Name
    $caseReport = Join-Path $report $Name
    $cache = if ($UseDefaults) { Join-Path $defaultRoot 'cache' } else { Join-Path $report "$Name-cache" }
    $plan | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $planPath
    $errorSeen = $null
    try {
        $arguments = @{ Plan = $planPath; ReportDirectory = $caseReport }
        if (!$UseDefaults) { $arguments.CacheRoot = $cache; $arguments.ScratchRoot = $scratchRoot }
        & (Join-Path $repository $driverPath) @arguments
    }
    catch { $errorSeen = $_.Exception.Message }
    if ($ExpectedError) { Assert-Test ($errorSeen -like "*$ExpectedError*") "$Name returned: $errorSeen" }
    else { Assert-Test (!$errorSeen) "$Name returned: $errorSeen" }
    Assert-Test ($env:TEMP -ceq $callerTemp -and $env:TMP -ceq $callerTemp) 'TEMP/TMP leaked from selected execution.'
    @{ directory = $caseReport; cache = $cache }
}

function Invoke-FullFixture([string]$Name, [bool]$ExpectFailure, [switch]$UseDefaults) {
    $env:WHMS_SELECTED_FIXTURE_MODE = $Name
    $caseReport = Join-Path $report $Name
    $cache = if ($UseDefaults) { Join-Path $defaultRoot 'cache' } else { Join-Path $report "$Name-cache" }
    $previousCalls = if (Test-Path -LiteralPath (Join-Path $cache 'calls.log')) { @(Get-Content -LiteralPath (Join-Path $cache 'calls.log')).Count } else { 0 }
    $errorSeen = $null
    try {
        $arguments = @{ Increment = 'WHMS-06A'; ReportDirectory = $caseReport }
        if (!$UseDefaults) { $arguments.BuildsDirectory = $cache; $arguments.ScratchRoot = $scratchRoot }
        & "$repository/tests/qualification/Invoke-Whms05R.ps1" @arguments
    }
    catch { $errorSeen = $_.Exception.Message }
    Assert-Test ($ExpectFailure -eq [bool]$errorSeen) "$Name returned: $errorSeen"
    Assert-Test ($env:TEMP -ceq $callerTemp -and $env:TMP -ceq $callerTemp) 'Full qualification leaked TEMP/TMP.'
    $raw = Get-Content -LiteralPath (Join-Path $caseReport 'qualification.json') -Raw | ConvertFrom-Json -AsHashtable
    $sources = @(Get-Content -LiteralPath (Join-Path $cache 'calls.log') | Select-Object -Skip $previousCalls)
    Assert-Test ($sources.Count -eq 15 -and @($sources | Sort-Object -Unique).Count -eq 15 -and $sources[0] -ceq $head -and
        '05896fed439755dc45aa844f7d13783eb97f2d9d' -cin $sources) 'The full runner omitted the candidate, an inventory baseline, or the warehouse SQL baseline.'
    if ($Name -ceq 'full-warehouse-failure') {
        Assert-Test ($raw.status -ne 'PASS' -and $raw.checks['build-warehouse-sql-baseline'].status -ceq 'FAILED' -and
            $raw.checks.inventory.status -ceq 'PASS' -and $raw.checks['http-browser'].status -ceq 'NOT_VERIFIED') `
            'Failed warehouse SQL preparation did not block only its dependent browser run.'
    } elseif ($ExpectFailure) {
        Assert-Test ($raw.checks['http-browser'].status -ceq 'PASS') 'An unrelated failed inventory baseline blocked browser.'

        Assert-Test ($raw.status -ne 'PASS' -and $raw.checks['build-baseline-02c'].status -ceq 'FAILED' -and
            $raw.checks.inventory.status -ceq 'NOT_VERIFIED') 'Failed full-run historical preparation did not block inventory.'
    } else {
        Assert-Test ($raw.status -ceq 'PASS' -and $raw.checks.inventory.status -ceq 'PASS' -and $raw.checks['http-browser'].status -ceq 'PASS' -and
            @(Get-ChildItem -File -LiteralPath (Join-Path $caseReport 'manifests')).Count -eq 15) 'Full-run proof or routed inventory is incomplete.'
    }
}

$originalTemp = $env:TEMP
$originalTmp = $env:TMP
$originalMode = $env:WHMS_SELECTED_FIXTURE_MODE
$originalProjectRoot = $env:WHMS_QUALIFICATION_ROOT
$callerTemp = Join-Path $report ('unrelated-caller-temp-' + ('x' * 32))
$env:TEMP = $env:TMP = $callerTemp
$env:WHMS_QUALIFICATION_ROOT = $defaultRoot
try {
    $pairPlanJson = $plan | ConvertTo-Json -Depth 20
    foreach ($kind in 'inventory', 'browser') {
        $suite = if ($kind -eq 'inventory') { 'selected-inventory-current' } else { 'selected-masterdata-current-browser' }
        $plan = $pairPlanJson | ConvertFrom-Json -AsHashtable
        $plan.artifacts = @($plan.artifacts | Where-Object id -CEQ 'candidate')
        $plan.suites = @(@{ id = $suite; evidenceIds = @('current'); arguments = @{}; artifactIds = @('candidate') })
        $plan.evidence = @(@{ id = 'current'; disposition = 'EXECUTE'; gateIds = @('DEV03-B01'); suiteId = $suite
            receiptPath = 'current.json'; rationale = 'Current scope routing fixture.' })
        $current = Invoke-Case "current-$kind-success" ''
        $summary = Get-Content -LiteralPath "$($current.directory)/requalification.json" -Raw | ConvertFrom-Json
        $normalized = Get-Content -LiteralPath "$($current.directory)/current.json" -Raw | ConvertFrom-Json
        $sources = @(Get-Content -LiteralPath "$($current.cache)/calls.log")
        Assert-Test ($summary.localStatus -ceq 'PASS' -and $summary.executionSummary.passed -eq 1 -and
            $sources.Count -eq 1 -and $sources[0] -ceq $head) 'Current selection did not prepare exactly the candidate.'
        Assert-Test ($normalized.counts.passed -eq $(if ($kind -eq 'inventory') { 19 } else { 18 }) -and
            ($normalized.limitations -join ' ') -like '*Historical upgrade*') 'Current proof count or historical boundary is missing.'
        $archive = @($normalized.execution.logs | Where-Object path -Like '*current-business-raw.zip')
        Assert-Test ($archive.Count -eq 1 -and (Test-Path -LiteralPath (Join-Path $current.directory $archive[0].path))) 'Current raw evidence archive is missing.'
        $rawKind = if ($kind -eq 'inventory') { 'inventory' } else { 'masterdata' }
        $index = Get-Content -LiteralPath "$($current.directory)/raw/$suite/$rawKind/raw-files.json" -Raw | ConvertFrom-Json
        Assert-Test ($index.testedSha -ceq $head -and $index.files.Count -gt 10 -and
            @($index.files | Where-Object path -Like '*stderr.log').Count -gt 0) 'Raw evidence lost original files with identical contents.'
        $failures = @('wrong-scope', 'missing-group', 'failed-group', 'wrong-source', 'wrong-manifest', 'wrong-assembly', 'cleanup-failure', 'missing-log')
        if ($kind -eq 'browser') { $failures += 'missing-feature', 'missing-json', 'failed-decimal' }
        foreach ($failure in $failures) {
            $bad = Invoke-Case "current-$kind-$failure" 'failed or unverified'
            $summary = Get-Content -LiteralPath "$($bad.directory)/requalification.json" -Raw | ConvertFrom-Json
            Assert-Test ($summary.localStatus -cne 'PASS') "Current $kind accepted $failure."
        }
        $plan.artifacts += @{ id = 'warehouse-sql-baseline'; role = 'baseline'; configuration = 'Release'; sourceSha = $warehouseBaseline }
        $extra = Invoke-Case "current-$kind-extra-baseline" 'Unexpected artifact'
        Assert-Test (!(Test-Path -LiteralPath $extra.cache)) 'Current selection prepared an unselected baseline.'
    }
    $plan.artifacts = @($plan.artifacts | Where-Object id -CEQ 'candidate')
    $plan.suites += @{ id = 'selected-inventory-current'; evidenceIds = @('inventory'); arguments = @{}; artifactIds = @('candidate') }
    $plan.evidence += @{ id = 'inventory'; disposition = 'EXECUTE'; gateIds = @('DEV03-B01'); suiteId = 'selected-inventory-current'
        receiptPath = 'inventory.json'; rationale = 'Both current suites share the candidate.' }
    $bothCurrent = Invoke-Case 'current-both' ''
    $sources = @(Get-Content -LiteralPath "$($bothCurrent.cache)/calls.log")
    $summary = Get-Content -LiteralPath "$($bothCurrent.directory)/requalification.json" -Raw | ConvertFrom-Json
    Assert-Test ($summary.executionSummary.passed -eq 2 -and $sources.Count -eq 1) 'Both current suites did not share exactly one preparation.'
    $plan.increment = 'WHMS-DEV-03C'
    $plan.schemaVersion = 2
    $plan.artifacts[0].buildProfile = 'LaptopWinX64'
    $plan.suites += @{ id = 'selected-runtime-candidate'; evidenceIds = @('runtime'); arguments = @{}; artifactIds = @('candidate') }
    $plan.evidence += @{ id = 'runtime'; disposition = 'EXECUTE'; gateIds = @('DEV03-C06'); suiteId = 'selected-runtime-candidate'
        receiptPath = 'runtime.json'; rationale = 'All three current suites share the laptop candidate.' }
    $laptopCurrent = Invoke-Case 'current-laptop-shared' ''
    $summary = Get-Content -LiteralPath "$($laptopCurrent.directory)/requalification.json" -Raw | ConvertFrom-Json
    $sources = @(Get-Content -LiteralPath "$($laptopCurrent.cache)/calls.log")
    Assert-Test ($summary.schemaVersion -eq 2 -and $summary.executionSummary.passed -eq 3 -and $sources.Count -eq 1 -and
        $summary.execution.artifactBuildProfiles.candidate -ceq 'LaptopWinX64') 'All current obligations did not share one profile-bound candidate.'
    $wrongLock = Invoke-Case 'current-laptop-wrong-lock' 'failed or unverified'
    $summary = Get-Content -LiteralPath "$($wrongLock.directory)/requalification.json" -Raw | ConvertFrom-Json
    Assert-Test ($summary.localStatus -cne 'PASS' -and ($summary.unmetRequirements.reason -match 'committed profile lock')) 'Receipt accepted a foreign locked graph.'
    $plan.artifacts[0].buildProfile = 'Default'
    $defaultC06 = Invoke-Case 'c06-default-candidate' 'DEV03-C06 requires LaptopWinX64 on the selected candidate artifact.'
    Assert-Test (!(Test-Path -LiteralPath $defaultC06.cache)) 'A Default C06 candidate started preparation.'
    $plan.schemaVersion = 1
    $plan.artifacts[0].Remove('buildProfile')
    $legacyC06 = Invoke-Case 'c06-v1-plan' 'DEV03-C06 requires a v2 plan.'
    Assert-Test (!(Test-Path -LiteralPath $legacyC06.cache)) 'A v1 C06 plan started preparation.'
    $plan = $pairPlanJson | ConvertFrom-Json -AsHashtable
    $plan.suites[0].id = 'selected-runtime-candidate'
    $plan.suites[0].artifactIds = @('candidate')
    $plan.evidence[0].id = 'candidate-runtime'
    $plan.evidence[0].suiteId = 'selected-runtime-candidate'
    $plan.evidence[0].receiptPath = 'candidate-runtime.json'
    $plan.suites[0].evidenceIds = @('candidate-runtime')
    $plan.artifacts = @($plan.artifacts | Where-Object id -CEQ 'candidate')

    $single = Invoke-Case 'candidate-success' ''
    $summary = Get-Content -LiteralPath "$($single.directory)/requalification.json" -Raw | ConvertFrom-Json
    $normalized = Get-Content -LiteralPath "$($single.directory)/candidate-runtime.json" -Raw | ConvertFrom-Json
    $actualSources = @(Get-Content -LiteralPath "$($single.cache)/calls.log")
    Assert-Test ($summary.localStatus -ceq 'PASS' -and $summary.executionSummary.passed -eq 1) 'Candidate-only did not pass its one evidence obligation.'
    Assert-Test ($actualSources.Count -eq 1 -and $actualSources[0] -ceq $head) 'Candidate-only prepared an unselected source.'
    Assert-Test ($normalized.counts.passed -eq 37 -and $normalized.execution.artifacts.PSObject.Properties.Name.Count -eq 1) 'Candidate-only proof did not contain exactly its 37 synthetic runtime assertions.'
    Assert-Test (!(Test-Path -LiteralPath (Join-Path $scratchRoot 'owned'))) 'Candidate-only scratch was retained.'

    foreach ($failureCase in 'candidate-missing-raw', 'candidate-failed-assertion', 'candidate-wrong-manifest', 'candidate-wrong-source') {
        $failedSingle = Invoke-Case $failureCase 'failed or unverified'
        $failedSummary = Get-Content -LiteralPath "$($failedSingle.directory)/requalification.json" -Raw | ConvertFrom-Json
        Assert-Test ($failedSummary.localStatus -cne 'PASS') "Candidate-only accepted invalid proof in $failureCase."
    }

    $plan.artifacts += @{ id = 'runtime-baseline'; role = 'baseline'; configuration = 'Release'; sourceSha = $baseline }
    $extra = Invoke-Case 'candidate-extra-baseline' 'Unexpected artifact'
    Assert-Test (!(Test-Path -LiteralPath $extra.cache)) 'An unselected baseline started preparation.'
    $plan.artifacts = @($plan.artifacts | Where-Object id -CEQ 'candidate')

    $plan | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $planPath
    $env:WHMS_QUALIFICATION_ROOT = 'invalid-relative-default'
    $validationReport = Join-Path $report 'candidate-validate-only'
    & (Join-Path $repository $driverPath) -Plan $planPath -ReportDirectory $validationReport -ValidateOnly
    Assert-Test (!(Test-Path -LiteralPath $defaultRoot)) 'ValidateOnly created preparation roots.'
    $env:WHMS_QUALIFICATION_ROOT = $defaultRoot
    $defaultSingle = Invoke-Case 'candidate-defaults' '' -UseDefaults
    $run = Get-Content -LiteralPath "$($defaultSingle.directory)/selected-run.json" -Raw | ConvertFrom-Json
    Assert-Test ($run.storageRoots.cache -ceq (Join-Path $defaultRoot 'cache') -and $run.storageRoots.scratch -ceq (Join-Path $defaultRoot 'scratch')) 'Selected execution ignored the shared defaults.'
    Assert-Test (!(Test-Path -LiteralPath (Join-Path $defaultRoot 'scratch/owned'))) 'Default scratch was not cleaned.'

    $plan.suites += @{ id = 'selected-masterdata-browser'; evidenceIds = @('browser'); arguments = @{}; artifactIds = @('candidate', 'warehouse-sql-baseline') }
    $plan.evidence += @{ id = 'browser'; disposition = 'EXECUTE'; gateIds = @('DEV02-B01'); suiteId = 'selected-masterdata-browser'; receiptPath = 'browser.json'; rationale = 'Candidate-only sharing with browser.' }
    $plan.artifacts += @{ id = 'warehouse-sql-baseline'; role = 'baseline'; configuration = 'Release'; sourceSha = $warehouseBaseline }
    $sharedSingle = Invoke-Case 'candidate-and-browser' ''
    $actualSources = @(Get-Content -LiteralPath "$($sharedSingle.cache)/calls.log")
    $summary = Get-Content -LiteralPath "$($sharedSingle.directory)/requalification.json" -Raw | ConvertFrom-Json
    Assert-Test ($summary.executionSummary.passed -eq 2 -and $actualSources.Count -eq 2 -and $head -cin $actualSources -and $warehouseBaseline -cin $actualSources -and $baseline -cnotin $actualSources) 'Candidate-only and browser did not share exactly the candidate plus warehouse baseline.'
    $plan = $pairPlanJson | ConvertFrom-Json -AsHashtable

    $first = Invoke-Case 'success' ''
    $summary = Get-Content -LiteralPath "$($first.directory)/requalification.json" -Raw | ConvertFrom-Json
    Assert-Test ($summary.localStatus -ceq 'PASS' -and $summary.executionSummary.passed -eq 1) 'The selected run did not report its one passing group.'
    $actualSources = @(Get-Content -LiteralPath "$($first.cache)/calls.log")
    Assert-Test ($actualSources.Count -eq 2 -and $head -cin $actualSources -and $baseline -cin $actualSources) 'Prepared sources were not exactly the selected pair.'
    Assert-Test (!(Test-Path -LiteralPath (Join-Path $scratchRoot 'owned'))) 'Successful scratch cleanup left owned files.'

    $missing = Invoke-Case 'missing-raw' 'failed or unverified'
    $summary = Get-Content -LiteralPath "$($missing.directory)/requalification.json" -Raw | ConvertFrom-Json
    Assert-Test ($summary.localStatus -cne 'PASS') 'A script returning without raw assertions passed.'

    $failed = Invoke-Case 'prepare-failure' 'failed or unverified'
    $summary = Get-Content -LiteralPath "$($failed.directory)/requalification.json" -Raw | ConvertFrom-Json
    Assert-Test ($summary.localStatus -cne 'PASS' -and $summary.executionSummary.passed -eq 0) 'A missing required publish did not block dependent execution.'
    Assert-Test (!(Test-Path -LiteralPath (Join-Path $scratchRoot 'owned'))) 'Failure cleanup left owned files.'

    $plan.suites += @{ id = 'selected-masterdata-browser'; evidenceIds = @('browser'); arguments = @{}
        artifactIds = @('candidate', 'warehouse-sql-baseline') }
    $plan.evidence += @{ id = 'browser'; disposition = 'EXECUTE'; gateIds = @('DEV02-B01'); suiteId = 'selected-masterdata-browser'
        receiptPath = 'browser.json'; rationale = 'Whole second synthetic adapter.' }
    $missingWarehouse = Invoke-Case 'missing-warehouse-baseline' "Missing required artifact 'warehouse-sql-baseline'"
    Assert-Test (!(Test-Path -LiteralPath $missingWarehouse.cache)) 'A plan missing the warehouse prerequisite started preparation.'
    $plan.artifacts += @{ id = 'warehouse-sql-baseline'; role = 'baseline'; configuration = 'Release'; sourceSha = $warehouseBaseline }
    $both = Invoke-Case 'both-suites' ''
    $summary = Get-Content -LiteralPath "$($both.directory)/requalification.json" -Raw | ConvertFrom-Json
    $actualSources = @(Get-Content -LiteralPath "$($both.cache)/calls.log")
    Assert-Test ($summary.executionSummary.passed -eq 2 -and $actualSources.Count -eq 3 -and $warehouseBaseline -cin $actualSources) `
        'Two selected suites did not share a single candidate or include the declared warehouse SQL baseline.'

    Invoke-FullFixture 'full-defaults' $false -UseDefaults
    $defaultFull = Get-Content -LiteralPath (Join-Path $report 'full-defaults/qualification.json') -Raw | ConvertFrom-Json
    Assert-Test ($defaultFull.storageRoots.cache -ceq $run.storageRoots.cache -and $defaultFull.storageRoots.scratch -ceq $run.storageRoots.scratch) 'Full and selected runners did not use the same shared roots.'
    Assert-Test (!(Test-Path -LiteralPath (Join-Path $report 'full-defaults.build-cache'))) 'Full execution created a report-specific cache.'
    Invoke-FullFixture 'full-success' $false
    Invoke-FullFixture 'full-failure' $true
    Invoke-FullFixture 'full-warehouse-failure' $true

    $locked = Invoke-Case 'cleanup-failure' 'failed or unverified'
    Assert-Test (Test-Path -LiteralPath (Join-Path $scratchRoot 'owned')) 'Simulated locked scratch was not retained.'
    $cleanup = Get-Content -LiteralPath "$($locked.directory)/selected-run.json" -Raw | ConvertFrom-Json
    Assert-Test ($cleanup.cleanup.observedLogicalBytes -gt 0 -and $cleanup.cleanupError) 'Scratch cleanup failure or retained bytes were lost.'

    $plan.suites[0].id = 'unknown-fixture-suite'
    $unknown = Invoke-Case 'unknown-suite' 'Unsupported suite'
    Assert-Test (!(Test-Path -LiteralPath $unknown.cache)) 'An unknown suite prepared a publish.'
    Write-Host 'Selected qualification orchestration regression passed.'
} finally {
    $env:TEMP = $originalTemp
    $env:TMP = $originalTmp
    $env:WHMS_SELECTED_FIXTURE_MODE = $originalMode
    $env:WHMS_QUALIFICATION_ROOT = $originalProjectRoot
}
