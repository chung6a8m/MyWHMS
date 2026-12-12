#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Plan,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [string]$CacheRoot,
    [string]$ScratchRoot,
    [switch]$ValidateOnly
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/RequalificationPlan.ps1')

$planPath = (Resolve-Path -LiteralPath $Plan).Path
$document = Read-RequalificationPlan $planPath
$evidenceRoot = Split-Path -Parent $planPath
if ($ValidateOnly) {
    $receipt = Write-RequalificationReceipt $document @() $ReportDirectory -Repository $repository -EvidenceRoot $evidenceRoot -ValidateOnly
    if (!$receipt.executionEligible) { throw "Plan has unmet requirements. See '$ReportDirectory/requalification.json'." }
    Write-Host "Plan validated for $($receipt.candidateSha). No suites executed."
    return
}
if (!$IsWindows) { throw 'The registered selected execution adapters require Windows SQL Server Express LocalDB.' }

. (Join-Path $repository 'scripts/build/QualificationPaths.ps1')
. (Join-Path $repository 'scripts/build/QualificationCache.ps1')
. (Join-Path $repository 'scripts/build/CurrentBusinessContract.ps1')
$paths = Get-QualificationPaths -CacheRoot $CacheRoot -ScratchRoot $ScratchRoot
$report = Get-QualificationPlainDirectory $ReportDirectory
$cache = Get-QualificationPlainDirectory $paths.cacheRoot
$scratch = Get-QualificationPlainDirectory $paths.scratchRoot
Assert-QualificationDisjointDirectories @($repository, $report, $cache, $scratch)
if (Test-Path -LiteralPath $report) { throw 'Use a fresh selected qualification report directory.' }

$registryPath = Join-Path $PSScriptRoot 'suite-registry.json'
$selection = Assert-RequalificationPlan $document $repository $registryPath -EvidenceRoot $evidenceRoot -ExecutionEvidenceRoot $report
$runtimeRunner = 'scripts/build/runtime/Invoke-RuntimeSmoke.ps1'
$browserRunner = 'tests/masterdata/Invoke-MasterDataAcceptance.ps1'
$inventoryRunner = 'tests/inventory-core/Invoke-InventoryAcceptance.ps1'
$adapters = @{
    'selected-runtime-candidate' = @{ runner = $runtimeRunner; artifacts = @('candidate') }
    'selected-runtime-pair' = @{ runner = $runtimeRunner; artifacts = @('candidate', 'runtime-baseline') }
    'selected-historical-runtime-pair' = @{ runner = $runtimeRunner; artifacts = @('candidate', 'historical-runtime-baseline') }
    'selected-masterdata-browser' = @{ runner = $browserRunner; artifacts = @('candidate', 'warehouse-sql-baseline') }
    'selected-inventory-current' = @{ runner = $inventoryRunner; artifacts = @('candidate') }
    'selected-masterdata-current-browser' = @{ runner = $browserRunner; artifacts = @('candidate') }
}
foreach ($suite in $selection.suites.Values) {
    $adapter = $adapters[$suite.id]
    if (!$adapter -or $suite.runner -cne $adapter.runner -or $suite.arguments.Count -or
        $suite.artifactIds.Count -ne $adapter.artifacts.Count -or
        @($suite.artifactIds | Where-Object { $_ -cnotin $adapter.artifacts }).Count -or
        $suite.publishManifestIds.Count -ne $adapter.artifacts.Count -or
        @($suite.publishManifestIds | Where-Object { $_ -cnotin $adapter.artifacts }).Count) {
        throw "Unsupported selected execution adapter '$($suite.id)'."
    }
    if ($suite.evidenceIds.Count -ne 1) { throw "Suite '$($suite.id)' must have one evidence obligation for its complete assertion scope." }
}
foreach ($item in ($document.evidence | Where-Object disposition -CEQ 'EXECUTE')) {
    if ($item.receiptPath -cnotmatch '^(?:[A-Za-z0-9][A-Za-z0-9._-]*[\\/])*[A-Za-z0-9][A-Za-z0-9._-]*\.json$' -or
        $item.receiptPath -match '^(raw[\\/]|requalification\.json(?:$|[\\/])|selected-run\.json(?:$|[\\/]))') {
        throw "Execution receipt '$($item.id)' must use a new relative JSON path within the report."
    }
}
if (!$selection.executionEligible) {
    $null = Write-RequalificationReceipt $document @() $report -Repository $repository -EvidenceRoot $evidenceRoot -ExecutionEvidenceRoot $report
    throw "Plan has unmet requirements. See '$report/requalification.json'."
}
if (!$selection.suites.Count) { throw 'Selected execution requires at least one supported suite.' }
$head = Assert-QualificationHead $repository $document.candidateSha

function Assert-SelectedEnvironment([hashtable]$Observed, [string[]]$Fields) {
    foreach ($name in $Fields) {
        if ($document.environment.Contains($name) -and $document.environment[$name] -cne $Observed[$name]) {
            throw "Selected execution environment differs from the plan at '$name'."
        }
    }
}

function Get-SelectedRawReference([string]$Path) {
    @{ path = [IO.Path]::GetRelativePath($report, $Path); sha256 = (Get-FileHash -LiteralPath $Path).Hash }
}

function Read-SelectedRawReceipt([string]$Path) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Required raw receipt is missing at '$Path'." }
    Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable
}

function Invoke-SelectedRuntime($Suite, [string]$SuiteReport, [string]$Log, $Logs, $Commands) {
    $passed = 0
    foreach ($id in $Suite.artifactIds) {
        $artifact = $prepared[$id]
        $source = $selection.artifacts[$id].sourceSha
        $destination = Join-Path $SuiteReport $id
        $Commands.Add("$runtimeRunner -PublishDirectory <verified:$id> -ReportDirectory <raw:$id> -ExpectedPublishHead $source -ExpectedBuildContext $($artifact.identity.key)")
        & (Join-Path $repository $runtimeRunner) -PublishDirectory $artifact.publishPath -ReportDirectory $destination `
            -ExpectedPublishHead $source -ExpectedBuildContext $artifact.identity *>> $Log
        $path = Join-Path $destination 'runtime-smoke.json'
        $raw = Read-SelectedRawReceipt $path
        $Logs.Add((Get-SelectedRawReference $path))
        $assembly = (Get-FileHash -LiteralPath (Join-Path $artifact.publishPath 'MyWHMS.Web.dll')).Hash
        if ($raw.status -cne 'passed' -or $raw.head -cne $head -or $raw.artifactSourceSha -cne $source -or
            $raw.publishProvenance.manifestSha256 -cne $artifact.manifestSha256 -or $raw.publishAssemblySha256 -cne $assembly -or
            $raw.assertions.Count -lt 37 -or @($raw.assertions | Where-Object { $_.passed -ne $true }).Count -or
            @($raw.assertions.name | Sort-Object -Unique).Count -ne $raw.assertions.Count) {
            throw "The runtime assertions or publish provenance for '$id' are incomplete."
        }
        if ($artifact.identity.inputs.buildProfile.name -ceq 'LaptopWinX64') {
            $required = @(
                'published artifact runs under Windows x64 dotnet'
                'HTTP application uses the same x64 dotnet host and exact CLR as the published runtime fixture'
                'Windows SkiaSharp encodes and decodes two distinct PNG pixels'
                'Windows Magick.NET flips the PNG and preserves both colors'
                'Windows SQLite native engine executes a disposable in-memory query'
            )
            if ($raw.processArchitecture -cne 'X64' -or !$raw.applicationExecutable -or !$raw.applicationCoreClr -or
                @($required | Where-Object { $_ -cnotin $raw.assertions.name }).Count) {
                throw "The Windows x64 process or native-operation proof for '$id' is incomplete."
            }
        }
        Assert-SelectedEnvironment @{ dotnetSdk = $raw.dotnetSdk; dotnetRuntime = $raw.coreRuntime
            aspNetCoreRuntime = $raw.aspNetCoreRuntime; sqlVersion = $raw.sqlVersion } @('dotnetSdk', 'dotnetRuntime', 'aspNetCoreRuntime', 'sqlVersion')
        $passed += $raw.assertions.Count
    }
    $passed
}

function Invoke-SelectedMasterDataBrowser([string]$SuiteReport, [string]$Log, $Logs, $Commands) {
    $artifact = $prepared['candidate']
    $baseline = $prepared['warehouse-sql-baseline']
    $baselineHead = $selection.artifacts['warehouse-sql-baseline'].sourceSha
    $migrations = @(3..23 | ForEach-Object { [long](20261207000000 + $_ * 10000) })
    $Commands.Add("$browserRunner -WarehouseSecurity -Browser -ParityCompletion -AdditionalMigration $($migrations -join ',') -ApplicationDirectory <verified:candidate> -ExpectedBuildContext $($artifact.identity.key) -BaselineApplicationDirectory <verified:warehouse-sql-baseline> -ExpectedBaselineBuildContext $($baseline.identity.key) -ReportDirectory <raw:masterdata>")
    $destination = Join-Path $SuiteReport 'masterdata'
    & (Join-Path $repository $browserRunner) -WarehouseSecurity -Browser -ParityCompletion -AdditionalMigration $migrations `
        -ApplicationDirectory $artifact.publishPath -ExpectedBuildContext $artifact.identity `
        -BaselineApplicationDirectory $baseline.publishPath -ExpectedBaselineBuildContext $baseline.identity -ReportDirectory $destination *>> $Log
    $path = Join-Path $destination 'master-data-acceptance.json'
    $raw = Read-SelectedRawReceipt $path
    $Logs.Add((Get-SelectedRawReference $path))
    if ($raw.scope -cne 'full' -or $raw.historicalUpgrade -cne 'INCLUDED' -or
        $raw.status -cne 'passed' -or $raw.cleanup -cne 'passed' -or $raw.head -cne $head -or !$raw.browser -or
        $raw.publishProvenance.manifestSha256 -cne $artifact.manifestSha256 -or !$raw.inputsMatchHead -or
        $raw.baseline -cne $baselineHead -or $raw.baselinePublishProvenance.manifestSha256 -cne $baseline.manifestSha256) {
        throw 'The master-data SQL, HTTP and browser receipt is incomplete.'
    }
    $checks = @('baseline', 'fresh', 'upgrade', 'repeat', 'http', 'browser', 'contracts', 'warehouseContracts')
    foreach ($name in $checks) {
        $state = $raw.checks[$name]
        if ($state -cne 'passed' -and $state.status -cne 'passed') { throw "Required master-data check '$name' did not pass." }
    }
    Assert-SelectedEnvironment @{ dotnetSdk = $raw.sdk; sqlVersion = $raw.sqlVersion; node = $raw.node; npm = $raw.npm } @('dotnetSdk', 'sqlVersion', 'node', 'npm')
    foreach ($file in @('baseline-sql.log', 'fresh-sql.log', 'fresh-warehouse-sql.log', 'master-data-http.log')) {
        $Logs.Add((Get-SelectedRawReference (Join-Path $destination $file)))
    }
    $passed = $checks.Count
    foreach ($file in @('exact-decimal-browser.json', 'master-grid-excel/browser.json', 'profile/browser.json')) {
        $path = Join-Path $destination "browser/$file"
        $browser = Read-SelectedRawReceipt $path
        if ($browser.status -cne 'passed' -or !$browser.checks.Count -or !$browser.chrome) { throw "Incomplete Chrome assertions in '$file'." }
        Assert-SelectedEnvironment @{ chrome = $browser.chrome } @('chrome')
        $Logs.Add((Get-SelectedRawReference $path))
        $passed += $browser.checks.Count
    }
    $passed
}

function Invoke-SelectedCurrentBusiness($Suite, [string]$SuiteReport, [string]$Log, $Logs, $Commands) {
    $artifact = $prepared['candidate']
    $kind = if ($Suite.id -ceq 'selected-inventory-current') { 'inventory' } else { 'masterdata' }
    $destination = Join-Path $SuiteReport $kind
    $contract = Get-CurrentBusinessContract $kind
    if ($kind -ceq 'inventory') {
        $Commands.Add("$inventoryRunner -Scope current-business -Increment WHMS-06A -ApplicationDirectory <verified:candidate> -ExpectedBuildContexts <candidate:$($artifact.identity.key)> -ReportDirectory <raw:inventory>")
        & (Join-Path $repository $inventoryRunner) -Scope current-business -Increment WHMS-06A `
            -ApplicationDirectory $artifact.publishPath -ExpectedBuildContexts @{ $head = $artifact.identity } -ReportDirectory $destination *>> $Log
        $receiptName = 'inventory-acceptance.json'
    } else {
        $migrations = @(3..23 | ForEach-Object { [long](20261207000000 + $_ * 10000) })
        $Commands.Add("$browserRunner -Scope current-business -WarehouseSecurity -Browser -Purchasing -Sales -Transfers -Adjustments -Counts -Returns -Reports -Attachments -Todo -ParityCompletion -AdditionalMigration $($migrations -join ',') -ApplicationDirectory <verified:candidate> -ExpectedBuildContext $($artifact.identity.key) -ReportDirectory <raw:masterdata>")
        & (Join-Path $repository $browserRunner) -Scope current-business -WarehouseSecurity -Browser -Purchasing -Sales `
            -Transfers -Adjustments -Counts -Returns -Reports -Attachments -Todo -ParityCompletion -AdditionalMigration $migrations `
            -ApplicationDirectory $artifact.publishPath -ExpectedBuildContext $artifact.identity -ReportDirectory $destination *>> $Log
        $receiptName = 'master-data-acceptance.json'
    }
    $path = Join-Path $destination $receiptName
    $raw = Read-SelectedRawReceipt $path
    $Logs.Add((Get-SelectedRawReference $path))
    $assembly = (Get-FileHash -LiteralPath (Join-Path $artifact.publishPath 'MyWHMS.Web.dll')).Hash
    $passed = Assert-CurrentBusinessReceipt $kind $raw $head $artifact.manifestSha256 $assembly
    Assert-SelectedEnvironment @{ dotnetSdk = $raw.sdk; sqlVersion = $raw.sqlVersion } @('dotnetSdk', 'sqlVersion')
    if ($kind -ceq 'masterdata') { Assert-SelectedEnvironment @{ node = $raw.node; npm = $raw.npm } @('node', 'npm') }
    foreach ($file in $contract.requiredLogs) {
        if (!(Test-Path -LiteralPath (Join-Path $destination $file) -PathType Leaf)) { throw "Required current business log '$file' is missing." }
    }
    $chrome = $null
    foreach ($file in $contract.browserFiles) {
        $path = Join-Path $destination $file
        $browser = Read-SelectedRawReceipt $path
        $passed += Assert-CurrentBusinessBrowserReceipt $browser $file
        if ($chrome -and $chrome -cne $browser.chrome) { throw 'Current browser receipts used different Chrome versions.' }
        $chrome = $browser.chrome
        Assert-SelectedEnvironment @{ chrome = $browser.chrome } @('chrome')
    }
    # Identical SQL output/empty stderr are diagnostics, not separate assertion evidence.
    # Bind every original path and byte through one indexed archive; retain the files too.
    $index = @{ schemaVersion = 1; testedSha = $head; suiteId = $Suite.id; files = @(
        Get-ChildItem -LiteralPath $destination -Recurse -File | Sort-Object FullName | ForEach-Object {
            @{ path = [IO.Path]::GetRelativePath($destination, $_.FullName); sha256 = (Get-FileHash -LiteralPath $_.FullName).Hash }
        }) }
    $index | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $destination 'raw-files.json')
    $archive = Join-Path $SuiteReport 'current-business-raw.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($destination, $archive)
    $Logs.Add((Get-SelectedRawReference $archive))
    $passed
}

$null = New-Item -ItemType Directory -Path $report
$run = [ordered]@{ schemaVersion = 1; candidateSha = $head; startedUtc = [DateTimeOffset]::UtcNow.ToString('o')
    storageRoots = @{ report = $report; cache = $cache; scratch = $scratch }
    preparations = [ordered]@{}; scratch = $null; cleanup = $null }
$prepared = @{}
$byKey = @{}
$results = [Collections.Generic.List[object]]::new()
$operationalFailures = [Collections.Generic.List[object]]::new()
$originalTemp = $env:TEMP
$originalTmp = $env:TMP
$scope = $null
try {
    $run.observedEnvironment = @{ os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
        architecture = [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString(); powerShell = $PSVersionTable.PSVersion.ToString() }
    Assert-SelectedEnvironment $run.observedEnvironment @('os', 'architecture', 'powerShell')
    $scope = New-QualificationScratch $scratch
    $run.scratch = $scope.path
    $env:TEMP = $env:TMP = $scope.path
    foreach ($definition in $document.artifacts) {
        $id = $definition.id
        $timer = [Diagnostics.Stopwatch]::StartNew()
        try {
            $request = @{ Repository = $repository; SourceRef = $definition.sourceSha; ToolchainSourceRef = $head
                Configuration = $definition.configuration }
            if ($document.schemaVersion -eq 2) { $request.BuildProfile = $definition.buildProfile }
            $identity = Get-QualificationBuildIdentity $request
            $alreadyPrepared = $byKey.Contains($identity.key)
            if (!$alreadyPrepared) {
                $acquired = Get-VerifiedQualificationPublish $request $cache $scratch -ReportDirectory (Join-Path $report "preparation/$id")
                if ($acquired.identity.key -cne $identity.key) {
                    $acquired.lease.Dispose()
                    throw 'Effective build inputs changed during artifact preparation.'
                }
                $byKey[$identity.key] = $acquired
            }
            $artifact = $prepared[$id] = $byKey[$identity.key]
            $run.preparations[$id] = @{ sourceSha = $definition.sourceSha; key = $identity.key
                disposition = if ($alreadyPrepared) { 'SHARED' } else { $artifact.disposition }
                manifestSha256 = $artifact.manifestSha256; elapsedMilliseconds = $timer.ElapsedMilliseconds }
            if ($document.schemaVersion -eq 2) { $run.preparations[$id].buildProfile = $identity.inputs.buildProfile.name }
            if ($artifact.diagnosticsDirectory) {
                $run.preparations[$id].diagnostics = [IO.Path]::GetRelativePath($report, $artifact.diagnosticsDirectory)
            }
        } catch {
            $run.preparations[$id] = @{ sourceSha = $definition.sourceSha; disposition = 'FAILED'; error = $_.Exception.Message
                elapsedMilliseconds = $timer.ElapsedMilliseconds }
            $operationalFailures.Add(@{ evidenceId = "prepare-$id"; status = 'BLOCKED'; reason = $_.Exception.Message })
        }
    }
    foreach ($definition in $document.suites) {
        $suite = $selection.suites[$definition.id]
        $item = $document.evidence | Where-Object id -CEQ $suite.evidenceIds[0]
        if (@($suite.artifactIds | Where-Object { !$prepared.Contains($_) }).Count) { continue }
        $suiteReport = Join-Path $report "raw/$($suite.id)"
        $null = [IO.Directory]::CreateDirectory($suiteReport)
        $log = Join-Path $suiteReport 'command.log'
        Set-Content -LiteralPath $log -Value "Selected adapter $($suite.id) at $head"
        $logs = [Collections.Generic.List[object]]::new()
        $commands = [Collections.Generic.List[string]]::new()
        $sources = @{}
        $profiles = @{}
        $manifests = @{}
        $started = [DateTimeOffset]::UtcNow.ToString('o')
        $status = 'FAIL'
        $passed = 0
        $failures = @()
        try {
            foreach ($id in $suite.artifactIds) {
                $artifact = $prepared[$id]
                $sources[$id] = $selection.artifacts[$id].sourceSha
                if ($document.schemaVersion -eq 2) { $profiles[$id] = $artifact.identity.inputs.buildProfile.name }
                $copy = Join-Path $suiteReport "$id-provenance.json"
                Copy-Item -LiteralPath $artifact.manifestPath -Destination $copy
                $reference = Get-SelectedRawReference $copy
                if ($reference.sha256 -cne $artifact.manifestSha256) { throw "Publish manifest changed for '$id'." }
                $reference.buildKey = $artifact.identity.key
                $manifests[$id] = $reference
                $logs.Add($reference)
            }
            $passed = if ($suite.runner -ceq $runtimeRunner) {
                Invoke-SelectedRuntime $suite $suiteReport $log $logs $commands
            } elseif ($suite.id -ceq 'selected-masterdata-browser') {
                Invoke-SelectedMasterDataBrowser $suiteReport $log $logs $commands
            } elseif ($suite.id -cin @('selected-inventory-current', 'selected-masterdata-current-browser')) {
                Invoke-SelectedCurrentBusiness $suite $suiteReport $log $logs $commands
            } else { throw "Unsupported selected dispatch '$($suite.id)'." }
            $null = Assert-QualificationHead $repository $head
            $status = 'PASS'
        } catch {
            $failures = @(@{ status = 'FAIL'; error = $_.Exception.Message })
            Add-Content -LiteralPath $log -Value ($_ | Out-String)
            $operationalFailures.Add(@{ evidenceId = $item.id; status = 'FAIL'; reason = $_.Exception.Message })
        }
        $logs.Add((Get-SelectedRawReference $log))
        $normalized = Get-RequalificationEvidencePath $report $item.receiptPath
        $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $normalized))
        $body = @{ schemaVersion = $document.schemaVersion; evidenceId = $item.id; testedSha = $head; suiteId = $suite.id
            environment = $document.environment; status = $status
            counts = @{ passed = $passed; failed = [int]($status -ceq 'FAIL'); skipped = 0 }; failures = $failures
            limitations = @('Counts describe runtime assertions or named inventory/master-data groups and Chrome checks in the raw receipts.') +
                $(if ($suite.id -cin @('selected-inventory-current', 'selected-masterdata-current-browser')) {
                    @('Historical upgrade replay was NOT_EXECUTED. Current business PASS does not establish full WHMS-06A, historical compatibility, Owner acceptance or production readiness.')
                } else { @() })
            execution = @{ arguments = $suite.arguments; artifacts = $sources; commands = $commands.ToArray(); logs = $logs.ToArray()
                startedUtc = $started; endedUtc = [DateTimeOffset]::UtcNow.ToString('o') } }
        if ($document.schemaVersion -eq 2) { $body.execution.artifactBuildProfiles = $profiles }
        $body | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $normalized
        $results.Add(@{ evidenceId = $item.id; receiptSha256 = (Get-FileHash -LiteralPath $normalized).Hash; publishManifests = $manifests })
    }
} catch {
    $operationalFailures.Add(@{ evidenceId = 'selected-run'; status = 'FAIL'; reason = $_.Exception.Message })
} finally {
    $env:TEMP = $originalTemp
    $env:TMP = $originalTmp
    foreach ($artifact in $byKey.Values) { $artifact.lease.Dispose() }
    $run.endedUtc = [DateTimeOffset]::UtcNow.ToString('o')
    $run.operationalFailures = $operationalFailures.ToArray()
    $runPath = Join-Path $report 'selected-run.json'
    $run | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $runPath
    if ($scope) {
        try { Remove-QualificationScratch $scope }
        catch {
            $operationalFailures.Add(@{ evidenceId = 'scratch-cleanup'; status = 'FAIL'; reason = $_.Exception.Message })
            $run.cleanupError = $_.Exception.Message
        }
        try { $run.cleanup = Get-QualificationDirectoryStorage 'scratch' $scope.path $false }
        catch {
            $operationalFailures.Add(@{ evidenceId = 'scratch-inventory'; status = 'FAIL'; reason = $_.Exception.Message })
            $run.cleanup = @{ status = 'NOT_VERIFIED'; error = $_.Exception.Message }
        }
    }
    $run.operationalFailures = $operationalFailures.ToArray()
    $run | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $runPath
}
$receipt = Write-RequalificationReceipt $document $results.ToArray() $report -Repository $repository -EvidenceRoot $evidenceRoot `
    -ExecutionEvidenceRoot $report -OperationalFailures $operationalFailures.ToArray()
if ($receipt.localStatus -cne 'PASS') { throw "Selected qualification failed or unverified. See '$report/requalification.json'." }
Write-Host "Selected qualification passed for $head. See '$report/requalification.json'."
