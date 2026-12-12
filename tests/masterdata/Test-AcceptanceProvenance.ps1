#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $root 'tests/foundation/Remove-FoundationPractice.ps1')
. (Join-Path $root 'tests/qualification/QualificationProvenanceFixture.ps1')
. (Join-Path $root 'tests/qualification/QualificationPublishFixture.ps1')
$temp = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path
$prefix = 'mywhms-provenance-test-' + [guid]::NewGuid().ToString('N')
$scratch = Join-Path $temp $prefix
$repo = Join-Path $scratch 'repo'
$sample = Join-Path $scratch 'sample/published'
$manifest = Join-Path $scratch 'sample/publish-provenance.json'
$buildScript = Join-Path $repo 'scripts/build/Invoke-BuildSmoke.ps1'
$acceptance = Join-Path $repo 'tests/masterdata/Invoke-MasterDataAcceptance.ps1'
$inventory = Join-Path $repo 'tests/inventory-core/Invoke-InventoryAcceptance.ps1'

function Invoke-TestGit([string[]]$Arguments) {
    git -C $repo @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Fixture git exited $LASTEXITCODE." }
}

function Assert-Rejected([string]$Name, [string]$Expected, [scriptblock]$Action) {
    try { & $Action | Out-Host } catch {
        if ($_.Exception.Message -notlike "*$Expected*") { throw "$Name failed for the wrong reason. $($_.Exception.Message)" }
        Write-Host "$Name rejected."
        return
    }
    throw "$Name unexpectedly succeeded."
}

function Assert-AcceptanceRejected([string]$Name, [string]$Expected, $Context = $fixtureContext) {
    $report = Join-Path $scratch "rejected-$Name"
    Assert-Rejected $Name $Expected {
        & $acceptance -ApplicationDirectory $sample -ReportDirectory $report -ExpectedBuildContext $Context
    }
    $receipt = Get-Content -LiteralPath (Join-Path $report 'master-data-acceptance.json') -Raw | ConvertFrom-Json
    if ($receipt.status -cne 'failed' -or $receipt.sdk -or $receipt.sqlVersion -or $receipt.checks.PSObject.Properties.Name) {
        throw "$Name did not fail before the build and runtime checks."
    }
}

$null = New-Item -ItemType Directory -Path $scratch
try {
    $inputs = @('scripts/build/Invoke-BuildSmoke.ps1', 'scripts/build/BuildProfiles.ps1', 'scripts/build/QualificationProvenance.ps1', 'scripts/build/ToolchainPins.ps1',
        'scripts/build/AcceptancePublish.ps1', 'scripts/build/CurrentBusinessContract.ps1', 'scripts/build/QualificationCache.ps1', 'scripts/build/QualificationBuildIdentity.ps1',
        'scripts/build/QualificationStorage.ps1', 'scripts/build/QualificationMetrics.ps1', 'global.json', 'src/MyWHMS.Web/MyWHMS.Web.csproj',
        'tests/masterdata/Invoke-MasterDataAcceptance.ps1', 'tests/inventory-core/Invoke-InventoryAcceptance.ps1',
        'tests/foundation/Remove-FoundationPractice.ps1')
    foreach ($input in $inputs) {
        $source = Join-Path $root $input
        $destination = Join-Path $repo $input
        $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $destination))
        Copy-Item -LiteralPath $source -Destination $destination
    }
    $null = [IO.Directory]::CreateDirectory((Join-Path $repo 'src/MyWHMS.Web'))
    $appInput = Join-Path $repo 'src/MyWHMS.Web/BuildInput.cs'
    $testInput = Join-Path $repo 'tests/masterdata/TestInput.cs'
    Set-Content -LiteralPath $appInput -Value '// app input'
    Set-Content -LiteralPath $testInput -Value '// test input'
    Invoke-TestGit @('init', '--quiet')
    Invoke-TestGit @('config', 'core.autocrlf', 'false')
    Invoke-TestGit @('add', '--all')
    Invoke-TestGit @('-c', 'user.name=Provenance Test', '-c', 'user.email=test@example.invalid', 'commit', '--quiet', '-m', 'Fixture inputs')
    $fixtureBaseline = Invoke-TestGit @('rev-parse', 'HEAD')
    Invoke-TestGit @('-c', 'user.name=Provenance Test', '-c', 'user.email=test@example.invalid', 'commit', '--quiet', '--allow-empty', '-m', 'Fixture candidate')
    $fixtureContext = $null

    Add-Content -LiteralPath $testInput -Value '// dirty test input'
    Assert-AcceptanceRejected 'dirty-test-input' 'Qualification inputs differ from HEAD'
    Invoke-TestGit @('restore', '--', 'tests/masterdata/TestInput.cs')
    Add-Content -LiteralPath $appInput -Value '// dirty build input'
    Assert-Rejected 'dirty-build-input' 'Qualification inputs differ from HEAD' {
        & $buildScript -Qualification -ReportDirectory (Join-Path $scratch 'dirty-build-report')
    }
    Invoke-TestGit @('restore', '--', 'src/MyWHMS.Web/BuildInput.cs')
    $untrackedInput = Join-Path $repo 'Directory.Build.props'
    Set-Content -LiteralPath $untrackedInput -Value '<Project />'
    Assert-AcceptanceRejected 'untracked-root-build-input' 'Qualification inputs differ from HEAD'
    [IO.File]::Delete($untrackedInput)

    . (Join-Path $repo 'scripts/build/QualificationProvenance.ps1')
    . (Join-Path $repo 'scripts/build/ToolchainPins.ps1')
    $head = Invoke-TestGit @('rev-parse', 'HEAD')
    $pins = Get-WhmsToolchainPins $repo
    $fixtureContext = New-TestQualificationContext $head $pins
    $null = [IO.Directory]::CreateDirectory((Join-Path $sample 'wwwroot/esm'))
    $null = [IO.Directory]::CreateDirectory((Join-Path $sample 'wwwroot/Content'))
    $module = Join-Path $sample 'wwwroot/esm/feature.js'
    $resource = Join-Path $sample 'wwwroot/Content/strings.json'
    foreach ($path in 'MyWHMS.Web.dll', 'MyWHMS.Web.deps.json', 'MyWHMS.Web.runtimeconfig.json', 'appsettings.json') {
        Set-Content -LiteralPath (Join-Path $sample $path) -Value $path
    }
    Write-TestQualificationRuntimeConfig $sample $pins
    Set-Content -LiteralPath $module -Value 'export const id = "original";'
    Set-Content -LiteralPath $resource -Value '{"test":"localized"}'
    Assert-Rejected 'existing-publish-location' 'Qualification requires a fresh publish location' {
        & $buildScript -Qualification -ReportDirectory (Split-Path -Parent $sample)
    }
    Assert-AcceptanceRejected 'missing-manifest' 'Qualification publish manifest is missing'
    Write-PublishProvenance $manifest $head $sample
    Assert-AcceptanceRejected 'legacy-publish' 'version-1 historical publish cannot satisfy'
    [IO.File]::Delete($manifest)
    Add-QualificationFixtureBuildObservation $fixtureContext $sample
    Write-PublishProvenance $manifest $head $sample $fixtureContext

    $wrongContext = New-TestQualificationContext $head $pins 'different-build-input'
    Assert-AcceptanceRejected 'wrong-effective-inputs' 'effective inputs differ' $wrongContext
    $inventoryReport = Join-Path $scratch 'inventory-rejected-context'
    Assert-Rejected 'inventory-wrong-effective-inputs' 'effective inputs differ' {
        & $inventory -Increment WHMS-02C -ApplicationDirectory $sample -PreviousApplicationDirectory $sample -PreviousHead $fixtureBaseline `
            -ExpectedBuildContexts @{ $head = $wrongContext } -ReportDirectory $inventoryReport
    }
    $inventoryReceipt = Get-Content -LiteralPath (Join-Path $inventoryReport 'inventory-acceptance.json') -Raw | ConvertFrom-Json
    if ($inventoryReceipt.status -cne 'failed' -or (Test-Path -LiteralPath (Join-Path $inventoryReport 'localdb-create.log'))) {
        throw 'Inventory effective-input mismatch did not fail before SQL setup.'
    }
    $currentInventoryReport = Join-Path $scratch 'inventory-current-rejected-context'
    Assert-Rejected 'current-inventory-wrong-effective-inputs' 'effective inputs differ' {
        & $inventory -Scope current-business -Increment WHMS-06A -ApplicationDirectory $sample `
            -ExpectedBuildContexts @{ $head = $wrongContext } -ReportDirectory $currentInventoryReport
    }
    $currentMasterReport = Join-Path $scratch 'masterdata-current-rejected-context'
    Assert-Rejected 'current-masterdata-wrong-effective-inputs' 'effective inputs differ' {
        & $acceptance -Scope current-business -ApplicationDirectory $sample -ExpectedBuildContext $wrongContext `
            -WarehouseSecurity -Browser -Purchasing -Sales -Transfers -Adjustments -Counts -Returns -Reports -Attachments -Todo -ParityCompletion `
            -AdditionalMigration @(3..23 | ForEach-Object { [long](20261207000000 + $_ * 10000) }) -ReportDirectory $currentMasterReport
    }
    foreach ($case in @(@{ report = $currentInventoryReport; file = 'inventory-acceptance.json' },
        @{ report = $currentMasterReport; file = 'master-data-acceptance.json' })) {
        $raw = Get-Content -LiteralPath (Join-Path $case.report $case.file) -Raw | ConvertFrom-Json
        if ($raw.status -cne 'failed' -or $raw.scope -cne 'current-business' -or $raw.historicalUpgrade -cne 'NOT_EXECUTED' -or
            $raw.sdk -or $raw.sqlVersion -or $raw.checks.PSObject.Properties.Name -or $raw.baseline -or $raw.previousHead) {
            throw 'Current publish mismatch did not fail before historical preparation or SQL setup.'
        }
    }

    $verifiedCopy = Join-Path $scratch 'verified'
    $result = Copy-QualifiedPublish $sample $verifiedCopy $head $fixtureContext
    if ($result.fileCount -ne 6 -or $result.manifestSha256 -cne (Get-FileHash -LiteralPath $manifest).Hash -or
        (Get-Content -LiteralPath (Join-Path $verifiedCopy 'wwwroot/esm/feature.js') -Raw) -notmatch 'original') {
        throw 'The clean publish receipt did not bind the copied files to the manifest.'
    }
    Write-Host 'Clean publish verified and copied.'

    $warehouseContext = New-TestQualificationContext '05896fed439755dc45aa844f7d13783eb97f2d9d' $pins
    $wrongBaselineReport = Join-Path $scratch 'rejected-warehouse-baseline'
    Assert-Rejected 'wrong-warehouse-baseline-source' 'Publish provenance HEAD mismatch' {
        & $acceptance -WarehouseSecurity -ApplicationDirectory $sample -ExpectedBuildContext $fixtureContext `
            -BaselineApplicationDirectory $sample -ExpectedBaselineBuildContext $warehouseContext -ReportDirectory $wrongBaselineReport
    }
    $ordinaryBaselineReport = Join-Path $scratch 'rejected-ordinary-baseline'
    Assert-Rejected 'wrong-ordinary-baseline-source' 'Expected 33a68093f378f78f305023c89fa421d115cd26ac' {
        & $acceptance -BaselineOnly -BaselineApplicationDirectory $sample -ExpectedBaselineBuildContext $fixtureContext `
            -ReportDirectory $ordinaryBaselineReport
    }
    foreach ($reportDirectory in $wrongBaselineReport, $ordinaryBaselineReport) {
        $baselineReceipt = Get-Content -LiteralPath (Join-Path $reportDirectory 'master-data-acceptance.json') -Raw | ConvertFrom-Json
        if ($baselineReceipt.status -cne 'failed' -or $baselineReceipt.sdk -or $baselineReceipt.sqlVersion -or $baselineReceipt.checks.PSObject.Properties.Name) {
            throw 'Invalid SQL baseline publish did not fail before SQL setup.'
        }
    }

    Set-Content -LiteralPath $module -Value 'export const id = "different";'
    Assert-AcceptanceRejected 'mixed-esm' 'Publish fingerprint mismatch'
    Set-Content -LiteralPath $module -Value 'export const id = "original";'
    [IO.File]::Delete($resource)
    Assert-AcceptanceRejected 'missing-resource' 'Publish fingerprint mismatch'
    Set-Content -LiteralPath $resource -Value '{"test":"localized"}'
    $extra = Join-Path $sample 'wwwroot/Content/extra.json'
    Set-Content -LiteralPath $extra -Value '{}'
    Assert-AcceptanceRejected 'extra-resource' 'Publish fingerprint mismatch'
    [IO.File]::Delete($extra)

    Invoke-TestGit @('-c', 'user.name=Provenance Test', '-c', 'user.email=test@example.invalid', 'commit', '--quiet', '--allow-empty', '-m', 'Successor revision')
    Assert-AcceptanceRejected 'stale-head' 'Publish provenance HEAD mismatch'
} finally {
    Remove-PracticeDirectory $temp $prefix
}
