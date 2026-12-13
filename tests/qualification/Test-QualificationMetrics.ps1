#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$ReportDirectory = (Join-Path ([IO.Path]::GetTempPath()) "whms-dev02a-metrics-test-$([guid]::NewGuid().ToString('N'))")
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$createdReportDirectory = New-Item -ItemType Directory -Path $ReportDirectory
$ReportDirectory = $createdReportDirectory.FullName
$report = [ordered]@{
    schemaVersion = 1
    candidateSha = git -C $repository rev-parse HEAD
    powerShellVersion = $PSVersionTable.PSVersion.ToString()
    startedUtc = [datetimeoffset]::UtcNow
    assertions = [Collections.Generic.List[string]]::new()
    status = 'FAIL'
}
$scratch = Join-Path $ReportDirectory 'fixture'

function Assert-Metrics([bool]$Condition, [string]$Name) {
    if (!$Condition) { throw "Qualification metrics assertion failed: $Name" }
    $report.assertions.Add($Name)
}

function Assert-MetricsRejected([scriptblock]$Action, [string]$MessagePattern, [string]$Name) {
    try { $null = & $Action }
    catch {
        Assert-Metrics ($_.Exception.Message -match $MessagePattern) $Name
        return
    }
    throw "Qualification metrics did not reject $Name."
}

function Remove-MetricsFixtureDirectory([string]$Path) {
    $resolved = (Resolve-Path -LiteralPath $Path).ProviderPath
    $relative = [IO.Path]::GetRelativePath($ReportDirectory, $resolved)
    if ($relative -eq '.' -or $relative.StartsWith('..') -or [IO.Path]::IsPathRooted($relative)) {
        throw "Fixture cleanup target is outside its report directory: $resolved."
    }
    Remove-Item -LiteralPath $resolved -Recurse
}

try {
    . (Join-Path $repository 'scripts/build/QualificationMetrics.ps1')
    $phase = Measure-QualificationPhase 'suite' { 'recorded output' }
    Assert-Metrics ($phase.status -eq 'PASS' -and $phase.output[0] -eq 'recorded output' -and
        $phase.endedUtc -ge $phase.startedUtc -and $phase.elapsedMilliseconds -ge 0) 'phase success and elapsed time'

    $original = [InvalidOperationException]::new('fixture command failed')
    $phase = Measure-QualificationPhase 'build' { 'partial output'; throw $original }
    Assert-Metrics ($phase.status -eq 'FAIL' -and $phase.elapsedMilliseconds -ge 0 -and
        [object]::ReferenceEquals($phase.error.Exception, $original) -and
        $phase.output[0] -eq 'partial output' -and $phase.failure.message -eq 'fixture command failed') 'phase preserves failure and partial output'
    $phase = Measure-QualificationPhase 'cmdlet-error' { Write-Error 'nonterminating failure' }
    Assert-Metrics ($phase.status -eq 'FAIL' -and $phase.failure.message -eq 'nonterminating failure') 'cmdlet error fails phase'
    $phase = Measure-QualificationPhase 'native-error' { & (Get-Process -Id $PID).Path -NoProfile -Command 'exit 23' }
    Assert-Metrics ($phase.status -eq 'FAIL' -and $phase.failure.exitCode -eq 23) 'native exit code fails phase'

    $active = Join-Path $scratch 'sql-generation-01'
    $inactive = Join-Path $scratch 'sql-generation-02'
    $absent = Join-Path $scratch 'disposable-build'
    $null = New-Item -ItemType Directory -Path $active, $inactive
    [IO.File]::WriteAllBytes((Join-Path $active 'data.mdf'), [byte[]]::new(12))
    [IO.File]::WriteAllBytes((Join-Path $inactive 'data.mdf'), [byte[]]::new(30))
    $roots = @{
        activeSqlGeneration = $active
        inactiveSqlGeneration = $inactive
        scratch = $absent
    }
    $storage = Get-QualificationStorage $roots
    $activeStorage = $storage.categories | Where-Object name -eq 'activeSqlGeneration'
    $inactiveStorage = $storage.categories | Where-Object name -eq 'inactiveSqlGeneration'
    $missingStorage = $storage.categories | Where-Object name -eq 'scratch'
    Assert-Metrics ($activeStorage.logicalBytes -eq 12 -and $inactiveStorage.logicalBytes -eq 30 -and
        $storage.logicalBytes -eq 42) 'inactive and active SQL generation bytes reported independently'
    Assert-Metrics ($missingStorage.status -eq 'ABSENT' -and $missingStorage.logicalBytes -eq 0) 'absent root is visible'
    Assert-Metrics ($storage.byteKind -eq 'logicalFileLength' -and $storage.allocatedBytes.status -eq 'UNAVAILABLE' -and
        $storage.diskIo.status -eq 'UNAVAILABLE') 'logical bytes are distinct from unavailable allocation and I/O'
    Assert-Metrics (![bool]($storage.categories.path -contains (Join-Path $scratch 'unknown'))) 'storage only scans declared roots'
    Assert-MetricsRejected { Get-QualificationStorage @{ parent = $scratch; child = $active } } 'overlap' 'overlapping roots'
    Assert-MetricsRejected { Get-QualificationStorage @{ first = $active; duplicate = (Join-Path $active '.') } } 'overlap' 'equivalent paths overlap'
    Assert-MetricsRejected { Get-QualificationStorage @{ relative = 'scratch' } } 'absolute' 'relative root'

    $linked = Join-Path $active 'link-to-inactive'
    $linkType = if ($IsWindows) { 'Junction' } else { 'SymbolicLink' }
    $null = New-Item -ItemType $linkType -Path $linked -Target $inactive
    $linkLimitedStorage = Get-QualificationStorage @{ active = $active }
    Assert-Metrics ($linkLimitedStorage.status -eq 'INCOMPLETE' -and $null -eq $linkLimitedStorage.logicalBytes -and
        $linkLimitedStorage.observedLogicalBytes -eq 12 -and
        $linkLimitedStorage.categories[0].excludedLinkCount -eq 1) 'linked subtree is excluded from observed storage'
    Assert-MetricsRejected { Get-QualificationStorage @{ outside = (Join-Path $linked 'not-created') } } 'linked path' 'reparse ancestor of absent root'
    $externalHash = (Get-FileHash -LiteralPath (Join-Path $inactive 'data.mdf')).Hash
    $owned = New-Item -ItemType Directory -Path (Join-Path $active 'node-modules-dotnet')
    $null = New-Item -ItemType Directory -Path (Join-Path $owned.FullName 'nested')
    [IO.File]::WriteAllBytes((Join-Path $owned.FullName 'package.json'), [byte[]]::new(7))
    $ownedAlias = Join-Path $active 'node-modules-alias'
    $ownedTarget = if ($IsWindows) { $owned.FullName } else { 'node-modules-dotnet' }
    $null = New-Item -ItemType $linkType -Path $ownedAlias -Target $ownedTarget
    $ownedAliasCount = 1
    $ownedFileAlias = Join-Path $active 'package-file-alias'
    if (!$IsWindows) {
        $null = New-Item -ItemType SymbolicLink -Path $ownedFileAlias -Target 'node-modules-dotnet/package.json'
        $ownedAliasCount++
    }
    $mixed = Get-QualificationStorage @{ active = $active } -AllowOwnedJunctions active
    Assert-Metrics ($mixed.status -eq 'INCOMPLETE' -and $mixed.categories[0].excludedLinkCount -eq 1 -and
        $mixed.categories[0].ownedJunctionCount -eq $ownedAliasCount -and $mixed.observedLogicalBytes -eq 19 -and
        (Get-FileHash -LiteralPath (Join-Path $inactive 'data.mdf')).Hash -ceq $externalHash) 'out-of-root alias still excluded with external sentinel unchanged'
    [IO.Directory]::Delete($linked)
    $defaultOwned = Get-QualificationStorage @{ active = $active }
    Assert-Metrics ($defaultOwned.status -eq 'INCOMPLETE' -and $defaultOwned.categories[0].excludedLinkCount -eq $ownedAliasCount -and
        $defaultOwned.categories[0].ownedJunctionCount -eq 0) 'owned aliases are rejected without explicit opt-in'
    $ownedStorage = Get-QualificationStorage @{ active = $active } -AllowOwnedJunctions active
    Assert-Metrics ($ownedStorage.status -eq 'MEASURED' -and $ownedStorage.logicalBytes -eq 19 -and
        $ownedStorage.categories[0].observedFileCount -eq 2 -and
        $ownedStorage.categories[0].ownedJunctionCount -eq $ownedAliasCount) 'in-root aliases count each physical target once'
    $missingTarget = Join-Path $active 'removed-target'
    $null = New-Item -ItemType Directory -Path $missingTarget
    $shapes = @(
        @{ name = 'dangling'; target = $missingTarget },
        @{ name = 'link-chain'; target = $ownedAlias },
        @{ name = 'linked-ancestor'; target = (Join-Path $ownedAlias 'nested') },
        @{ name = 'root-target'; target = $active }
    )
    if (!$IsWindows) {
        $missingFile = Join-Path $active 'removed-file'
        [IO.File]::WriteAllText($missingFile, '')
        $shapes += @(
            @{ name = 'file-external'; target = (Join-Path $inactive 'data.mdf') },
            @{ name = 'file-chain'; target = $ownedFileAlias },
            @{ name = 'file-linked-ancestor'; target = (Join-Path $ownedAlias 'package.json') },
            @{ name = 'file-dangling'; target = $missingFile }
        )
    }
    foreach ($shape in $shapes) {
        $badAlias = Join-Path $active $shape.name
        $null = New-Item -ItemType $linkType -Path $badAlias -Target $shape.target
        if ($shape.name -eq 'dangling') { [IO.Directory]::Delete($missingTarget) }
        if ($shape.name -eq 'file-dangling') { [IO.File]::Delete($missingFile) }
        try {
            $rejectedStorage = Get-QualificationStorage @{ active = $active } -AllowOwnedJunctions active
            Assert-Metrics ($rejectedStorage.status -eq 'INCOMPLETE' -and $rejectedStorage.categories[0].excludedLinkCount -eq 1 -and
                $rejectedStorage.categories[0].ownedJunctionCount -eq $ownedAliasCount -and $rejectedStorage.observedLogicalBytes -eq 19 -and
                (Get-FileHash -LiteralPath (Join-Path $inactive 'data.mdf')).Hash -ceq $externalHash) "$($shape.name) alias excluded with external sentinel unchanged"
        } finally {
            if ($IsWindows) { [IO.Directory]::Delete($badAlias) }
            else { [IO.File]::Delete($badAlias) }
        }
    }
    if (!$IsWindows) { [IO.File]::Delete($ownedFileAlias) }
    [IO.Directory]::Delete($ownedAlias)
    [IO.Directory]::Delete($owned.FullName, $true)

    $transient = New-Item -ItemType File -Path (Join-Path $active 'disappearing.tmp')
    [IO.File]::WriteAllBytes($transient.FullName, [byte[]]::new(6))
    $transient.Refresh()
    Assert-Metrics ((Read-QualificationFileLength $transient) -eq 6) 'transient fixture was present'
    [IO.File]::Delete($transient.FullName)
    Assert-Metrics ($null -eq (Read-QualificationFileLength $transient)) 'disappeared file has unknown length instead of a stale or zero length'

    $cleanup = Measure-QualificationCleanup $roots { throw 'fixture cleanup failed' }
    Assert-Metrics ($cleanup.phase.status -eq 'FAIL' -and $cleanup.before.logicalBytes -eq 42 -and
        $cleanup.after.logicalBytes -eq 42) 'failed cleanup retains observed bytes and failure'
    $cleanup = Measure-QualificationCleanup $roots { Remove-MetricsFixtureDirectory $active }
    Assert-Metrics ($cleanup.phase.status -eq 'PASS' -and $cleanup.before.logicalBytes -eq 42 -and
        $cleanup.after.logicalBytes -eq 30) 'successful cleanup records actual remaining bytes'

    $none = Get-QualificationSampling
    Assert-Metrics ($none.status -eq 'NOT_SAMPLED' -and !$none.Contains('sampledObservedMaximumBytes')) 'no samples cannot supply a maximum'
    $start = [datetimeoffset]'2026-12-09T01:00:00Z'
    $samples = @(
        @{ timestampUtc = $start; logicalBytes = 12 }
        @{ timestampUtc = $start.AddSeconds(2); logicalBytes = 19 }
        @{ timestampUtc = $start.AddSeconds(7); logicalBytes = 9 }
    )
    $sampling = Get-QualificationSampling -Samples $samples -IntervalSeconds 2
    Assert-Metrics ($sampling.status -eq 'SAMPLED' -and $sampling.sampledObservedMaximumBytes -eq 19 -and
        $sampling.intervalSeconds -eq 2 -and $sampling.samples.Count -eq 3 -and $sampling.gaps.Count -eq 1 -and
        $sampling.gaps[0].durationSeconds -eq 5 -and $sampling.samples[2].timestampUtc -eq $start.AddSeconds(7)) 'sampled maximum records timestamps, nominal interval and missing interval'
    Assert-MetricsRejected { Get-QualificationSampling -Samples @($samples[1], $samples[0]) -IntervalSeconds 2 } 'increasing' 'nonchronological samples'
    Assert-MetricsRejected { Get-QualificationSampling -Samples $samples } 'interval' 'samples without nominal interval'
    $comparisonRoots = @{
        durableReport = Join-Path $scratch 'durable-report'
        publishCache = Join-Path $scratch 'publish-cache'
        releaseSourceAndBuild = Join-Path $scratch 'release-source-and-build'
        scratch = Join-Path $scratch 'comparison-scratch'
    }
    $null = New-Item -ItemType Directory -Path @($comparisonRoots.Values)
    [IO.File]::WriteAllBytes((Join-Path $comparisonRoots.scratch 'transient'), [byte[]]::new(7))
    $observation = @{
        status = 'PASS'; error = $null; cleanupError = $null
        phases = @(@{ name = 'release-build'; status = 'PASS' }, @{ name = 'cleanup'; status = 'PASS' })
        storageBeforeCleanup = Get-QualificationStorage $comparisonRoots
        sampling = Get-QualificationSampling
    }
    Remove-MetricsFixtureDirectory $comparisonRoots.scratch
    $observation.storageAfterCleanup = Get-QualificationStorage $comparisonRoots
    $valid = Get-QualificationBaselineAssessment $observation
    Assert-Metrics ($valid.functionalStatus -eq 'PASS' -and $valid.measurementStatus -eq 'COMPLETE' -and
        $valid.baselineStatus -eq 'ELIGIBLE') 'expected absent scratch after recorded successful cleanup is eligible'
    Assert-Metrics ($observation.sampling.status -eq 'NOT_SAMPLED' -and
        $observation.storageAfterCleanup.diskIo.status -eq 'UNAVAILABLE' -and
        $observation.storageAfterCleanup.allocatedBytes.status -eq 'UNAVAILABLE' -and $valid.baselineStatus -eq 'ELIGIBLE') 'optional uncollected metrics preserve eligibility'

    $incomplete = $observation | ConvertTo-Json -Depth 15 | ConvertFrom-Json -AsHashtable
    $publishStorage = $incomplete.storageBeforeCleanup.categories | Where-Object name -eq 'publishCache'
    $publishStorage.status = 'INCOMPLETE'
    $publishStorage.disappearedEntryCount = 1
    $publishStorage.logicalBytes = $null
    $publishStorage.observedLogicalBytes = 11
    $incomplete.storageBeforeCleanup.status = 'INCOMPLETE'
    $incomplete.storageBeforeCleanup.logicalBytes = $null
    $incomplete.storageBeforeCleanup.observedLogicalBytes = 18
    $assessment = Get-QualificationBaselineAssessment $incomplete
    Assert-Metrics ($assessment.functionalStatus -eq 'PASS' -and $assessment.measurementStatus -eq 'INCOMPLETE' -and
        $assessment.baselineStatus -eq 'NOT_VERIFIED' -and ($assessment.measurementIssues -join ' ') -match 'publishCache.*INCOMPLETE') 'incomplete mandatory storage prevents baseline PASS while preserving functional PASS'
    Assert-Metrics ($null -eq $publishStorage.logicalBytes -and $publishStorage.observedLogicalBytes -eq 11) 'partial observed bytes remain distinct from complete logical bytes'

    $unexpected = $observation | ConvertTo-Json -Depth 15 | ConvertFrom-Json -AsHashtable
    ($unexpected.storageAfterCleanup.categories | Where-Object name -eq 'publishCache').status = 'ABSENT'
    $assessment = Get-QualificationBaselineAssessment $unexpected
    Assert-Metrics ($assessment.baselineStatus -eq 'NOT_VERIFIED' -and
        ($assessment.measurementIssues -join ' ') -match 'publishCache.*ABSENT') 'unexpected absent mandatory root prevents baseline eligibility'

    $failedCleanup = $observation | ConvertTo-Json -Depth 15 | ConvertFrom-Json -AsHashtable
    $failedCleanup.cleanupError = 'fixture cleanup failed'
    $failedCleanup.phases[1].status = 'FAIL'
    $failedCleanup.storageAfterCleanup = $observation.storageBeforeCleanup
    $assessment = Get-QualificationBaselineAssessment $failedCleanup
    Assert-Metrics ($assessment.functionalStatus -eq 'PASS' -and $assessment.cleanupStatus -eq 'NOT_VERIFIED' -and
        $assessment.baselineStatus -eq 'NOT_VERIFIED' -and $failedCleanup.storageAfterCleanup.logicalBytes -eq 7) 'failed cleanup retains measured bytes and cannot be hidden by functional success'

    $missingScan = $observation.Clone()
    $missingScan.storageBeforeCleanup = $null
    $assessment = Get-QualificationBaselineAssessment $missingScan
    Assert-Metrics ($assessment.baselineStatus -eq 'NOT_VERIFIED' -and
        ($assessment.measurementIssues -join ' ') -match 'storageBeforeCleanup.*unavailable') 'unreadable mandatory scan prevents baseline eligibility'

    $absentScratch = $observation.Clone()
    $absentScratch.phases = @($observation.phases[0])
    $assessment = Get-QualificationBaselineAssessment $absentScratch
    Assert-Metrics ($assessment.baselineStatus -eq 'NOT_VERIFIED' -and
        ($assessment.measurementIssues -join ' ') -match 'scratch.*ABSENT') 'absent scratch without cleanup proof is unexpected'
    $report.status = 'PASS'
    Write-Host "PASS: $($report.assertions.Count) qualification metrics assertions."
} catch {
    $report.failure = $_.ToString()
    throw
} finally {
    $report.endedUtc = [datetimeoffset]::UtcNow
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'report.json')
    if ($report.status -eq 'PASS' -and [IO.Directory]::Exists($scratch)) { Remove-MetricsFixtureDirectory $scratch }
    Write-Host "Metrics test report: $ReportDirectory"
}
