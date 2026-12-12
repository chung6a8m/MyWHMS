#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Plan,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [Parameter(Mandatory)][string]$CacheRoot,
    [Parameter(Mandatory)][string]$ScratchRoot,
    [Parameter(Mandatory)][ValidateSet('Cold', 'Warm')][string]$Condition
)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'The DEV-02 comparison uses Windows SQL Server Express LocalDB.' }
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/QualificationProvenance.ps1')
. (Join-Path $repository 'scripts/build/ToolchainPins.ps1')
. (Join-Path $repository 'scripts/build/RequalificationPlan.ps1')
. (Join-Path $repository 'scripts/build/QualificationMetrics.ps1')
. (Join-Path $repository 'scripts/build/QualificationCache.ps1')

$planPath = (Resolve-Path -LiteralPath $Plan).Path
$registryPath = Join-Path $PSScriptRoot 'suite-registry.json'
$planHash = (Get-FileHash -LiteralPath $planPath).Hash
$request = Read-RequalificationPlan $planPath
if ($request.schemaVersion -ne 1) { throw 'The DEV-02 Default workload comparison requires a v1 plan.' }
$selection = Assert-RequalificationPlan $request $repository $registryPath -EvidenceRoot (Split-Path -Parent $planPath)
if (!$selection.executionEligible -or !$selection.suites.Contains('runtime-smoke-pair') -or
    !$selection.suites.Contains('release-noop') -or $selection.suites['runtime-smoke-pair'].arguments.Count -or
    $selection.suites['release-noop'].arguments.Count) {
    throw 'The measurement plan must permit execution and select runtime-smoke-pair and release-noop with their fixed arguments.'
}
$head = Assert-QualificationHead $repository $request.candidateSha
$baseline = $selection.artifacts['runtime-baseline'].sourceSha
git -C $repository merge-base --is-ancestor $baseline $head
if ($LASTEXITCODE -ne 0 -or $baseline -ceq $head) { throw 'The runtime comparison requires a distinct ancestor baseline.' }

$report = [IO.Path]::GetFullPath($ReportDirectory)
$cache = [IO.Path]::GetFullPath($CacheRoot)
$scratch = [IO.Path]::GetFullPath($ScratchRoot)
$paths = @($repository, $report, $cache, $scratch)
for ($index = 0; $index -lt $paths.Count; $index++) {
    for ($other = $index + 1; $other -lt $paths.Count; $other++) {
        $relative = [IO.Path]::GetRelativePath($paths[$index], $paths[$other])
        $reverse = [IO.Path]::GetRelativePath($paths[$other], $paths[$index])
        foreach ($difference in @($relative, $reverse)) {
            if (![IO.Path]::IsPathRooted($difference) -and $difference -ne '..' -and $difference -notmatch '^\.\.[\\/]') {
                throw 'Checkout, report, cache and scratch must be disjoint directories.'
            }
        }
    }
}
foreach ($path in @($report, $cache, $scratch)) {
    for ($directory = [IO.DirectoryInfo]::new($path); $directory; $directory = $directory.Parent) {
        if ((Test-Path -LiteralPath $directory.FullName) -and
            (!($directory.Attributes -band [IO.FileAttributes]::Directory) -or
             ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint))) {
            throw "Expected a regular directory at $($directory.FullName)."
        }
    }
}
if ((Test-Path -LiteralPath $report) -or (Test-Path -LiteralPath $scratch)) {
    throw 'Use fresh report and scratch directories for each observation.'
}

$publishes = Join-Path $cache 'publishes'
$releaseState = Join-Path $cache 'release-state'
$release = Join-Path $releaseState 'source'
$owner = Join-Path $cache 'dev02b-cold-success.json'
$releasePending = Join-Path $releaseState 'release-build.pending'
$registryHash = (Get-FileHash -LiteralPath $registryPath).Hash
$identity = [ordered]@{ schemaVersion = 2; planSha256 = $planHash; registrySha256 = $registryHash; candidateSha = $head; baselineSha = $baseline }
if ($Condition -eq 'Cold') {
    if (Test-Path -LiteralPath $cache) { throw 'Cold requires a fresh task-owned cache directory.' }
} else {
    $previous = Get-Content -LiteralPath $owner -Raw | ConvertFrom-Json -AsHashtable
    foreach ($key in $identity.Keys) {
        if ($previous[$key] -cne $identity[$key]) { throw "Warm cache identity differs at $key." }
    }
    if (!(Test-Path -LiteralPath (Join-Path $release 'MyWHMS.slnx') -PathType Leaf)) { throw 'Warm Release source is missing.' }
}

$pins = Get-WhmsToolchainPins $repository
$projectFile = 'src/MyWHMS.Web/MyWHMS.Web.csproj'
$baselinePins = git -C $repository show "${baseline}:global.json"
if ($LASTEXITCODE -ne 0) { throw 'Cannot read the baseline SDK pins.' }
$baselineProject = git -C $repository show "${baseline}:$projectFile"
if ($LASTEXITCODE -ne 0) { throw 'Cannot read the baseline framework pins.' }
$sdk = ($baselinePins -join "`n" | ConvertFrom-Json).sdk
$project = [xml]($baselineProject -join "`n")
if ($sdk.version -cne $pins.sdk -or $sdk.rollForward -cne 'disable' -or $sdk.allowPrerelease -ne $false -or
    $project.SelectSingleNode('//TargetFramework').InnerText -cne $pins.tfm -or
    $project.SelectSingleNode('//RuntimeFrameworkVersion').InnerText -cne $pins.runtime -or
    $project.SelectSingleNode('//RollForward').InnerText -cne 'Disable') {
    throw 'The comparison baseline must already declare the active .NET pins.'
}

$null = New-Item -ItemType Directory -Path $report
Copy-Item -LiteralPath $planPath -Destination (Join-Path $report 'plan.json')
if ((Get-FileHash -LiteralPath (Join-Path $report 'plan.json')).Hash -cne $planHash) {
    throw 'Plan changed while opening the workload.'
}
if ($Condition -eq 'Cold') { $null = New-Item -ItemType Directory -Path $cache }
$null = New-Item -ItemType Directory -Path $scratch
$roots = @{ publishCache = $publishes; releaseSourceAndBuild = $releaseState; scratch = $scratch; durableReport = $report }
$result = [ordered]@{
    schemaVersion = 1; status = 'FAILED'; condition = $Condition; identity = $identity
    candidateTree = $null; baselineTree = $null; environment = $null; externalCaches = $null
    startedUtc = [DateTimeOffset]::UtcNow.ToString('o'); endedUtc = $null
    phases = [Collections.Generic.List[object]]::new(); artifacts = [ordered]@{}; preparedArtifacts = 0
    storageBeforeCleanup = $null; storageAfterCleanup = $null; sampling = $null
    error = $null; cleanupError = $null; functionalStatus = 'FAILED'; assessment = $null
    measurementErrors = [ordered]@{}
    storageLimitations = @(
        'Storage observations exclude metrics.json and the cold-success marker, which are written after the final scan.',
        'The publish cache category includes immutable publishes and their manifests. Preparation diagnostics are retained in the observation report.',
        'Owned Release dependency junctions are aliases. Their regular in-root targets are counted once without traversing junctions.',
        'Existing trial releases, backups, logs and SQL generations are outside these task-owned roots and were not measured.',
        'The runtime runner owns and removes its uniquely named LocalDB databases, instance and logs. Transient SQL bytes outside the scratch root were not measured.'
    )
}

function Invoke-WorkloadPhase([string]$Name, [string]$Command, [scriptblock]$WorkloadAction) {
    $log = Join-Path $report "$Name.log"
    $phase = Measure-QualificationPhase -Name $Name -Action { & $WorkloadAction *> $log }
    $result.phases.Add([ordered]@{
        name = $phase.name; command = $Command; log = "$Name.log"; status = $phase.status
        startedUtc = $phase.startedUtc; endedUtc = $phase.endedUtc; elapsedMilliseconds = $phase.elapsedMilliseconds
        failure = $phase.failure
    })
    if ($phase.error) {
        $phase.error | Out-File -LiteralPath $log -Append
        throw $phase.error
    }
    Write-Host "$Condition $Name $($phase.status) ($($phase.elapsedMilliseconds) ms)"
}

function Assert-ReleaseSource([string]$Source, [string]$ExpectedSha) {
    # Keep a detached index for the export. A separate directory has no Git metadata.
    $oldIndex = $env:GIT_INDEX_FILE
    $env:GIT_INDEX_FILE = Join-Path $scratch 'release.index'
    $archiveArgs = @('-C', $repository, "--work-tree=$Source")
    try {
        git @archiveArgs read-tree $ExpectedSha
        $pathspec = @('.', ':(exclude,top)docs', ':(exclude,top)vendor')
        $tracked = @(git @archiveArgs diff --name-status -- @pathspec)
        $untracked = @(git @archiveArgs ls-files --others --exclude-standard -- @pathspec)
        if ($tracked -or $untracked) { throw "Release source input drift: $(($tracked + $untracked) -join ', ')" }
    } finally {
        $env:GIT_INDEX_FILE = $oldIndex
        [IO.File]::Delete((Join-Path $scratch 'release.index'))
    }
}

$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$failure = $null
$reservation = $null
Push-Location -LiteralPath $repository
try {
    $reservation = [IO.FileStream]::new((Join-Path $cache 'measurement.lock'), [IO.FileMode]::CreateNew,
        [IO.FileAccess]::Write, [IO.FileShare]::None, 4096, [IO.FileOptions]::DeleteOnClose)
    if (Test-Path -LiteralPath $releasePending) { throw 'The retained Release state has an incomplete build. Start a fresh Cold comparison.' }
    $env:TEMP = $env:TMP = $scratch
    Invoke-WorkloadPhase 'environment' 'git rev-parse; dotnet --version/--list-runtimes/nuget locals; node --version; npm.cmd --version/config get cache' {
        $result.candidateTree = git rev-parse "$head^{tree}"
        $result.baselineTree = git rev-parse "$baseline^{tree}"
        $result.environment = [ordered]@{
            os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
            architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
            powerShell = $PSVersionTable.PSVersion.ToString()
            sdk = dotnet --version; dotnet = (Get-Command dotnet -CommandType Application).Source
            installedRuntimes = @(dotnet --list-runtimes); pins = $pins
            node = node --version; npm = npm.cmd --version; nodePath = (Get-Command node -CommandType Application).Source
        }
        $package = Get-Content -LiteralPath (Join-Path $repository 'src/MyWHMS.Web/package.json') -Raw | ConvertFrom-Json
        $nodePin = (Get-Content -LiteralPath (Join-Path $repository '.node-version') -Raw).Trim()
        if ($result.environment.sdk -cne $pins.sdk -or $result.environment.node -cne "v$nodePin" -or
            $result.environment.npm -cne $package.engines.npm) { throw 'The laptop toolchain does not match the candidate pins.' }
        $npmCache = npm.cmd config get cache
        $result.externalCaches = [ordered]@{
            disposition = 'Existing external caches retained. Contents and hit ratios not measured.'
            npm = $npmCache; npmPathExists = Test-Path -LiteralPath $npmCache -PathType Container
            nuget = @(dotnet nuget locals all --list)
        }
    }

    $runtimeRunner = Join-Path $repository $selection.suites['runtime-smoke-pair'].runner
    $acquired = @{}
    foreach ($role in @('candidate', 'runtime-baseline')) {
        $sourceSha = $selection.artifacts[$role].sourceSha
        $result.artifacts[$role] = [ordered]@{
            sourceSha = $sourceSha; decision = 'VALIDATION_PENDING'; key = $null; manifestSha256 = $null
            files = $null; buildPhases = $null; runtimeReceiptSha256 = $null; runtimeAssertions = $null
        }
        try {
            Invoke-WorkloadPhase "acquire-$role" 'Resolve expected build inputs; acquire and verify immutable shared publish' {
                $request = @{ Repository = $repository; SourceRef = $sourceSha; ToolchainSourceRef = $head; Configuration = 'Release' }
                $prepared = $acquired[$role] = Get-VerifiedQualificationPublish $request $publishes $scratch `
                    -ReportDirectory (Join-Path $report "prepare-$role")
                $result.artifacts[$role].decision = $prepared.disposition
                $result.artifacts[$role].key = $prepared.identity.key
                $result.artifacts[$role].manifestSha256 = $prepared.manifestSha256
                if ($prepared.disposition -cne 'HIT') {
                    $result.preparedArtifacts++
                    $phases = Join-Path $prepared.diagnosticsDirectory 'build-phases.json'
                    $result.artifacts[$role].buildPhases = @{ path = [IO.Path]::GetRelativePath($report, $phases)
                        sha256 = (Get-FileHash -LiteralPath $phases).Hash }
                }
                $manifestPath = Join-Path $report "$role-publish-provenance.json"
                Copy-Item -LiteralPath $prepared.manifestPath -Destination $manifestPath
                if ((Get-FileHash -LiteralPath $manifestPath).Hash -cne $prepared.manifestSha256) { throw "Manifest changed for $role." }
                $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
                $result.artifacts[$role].files = $manifest.files.Count
                if (($Condition -eq 'Cold' -and $prepared.disposition -cne 'MISS') -or
                    ($Condition -eq 'Warm' -and ($prepared.disposition -cne 'HIT' -or
                    $previous.manifests[$role] -cne $prepared.manifestSha256))) {
                    throw "Unexpected $($prepared.disposition) or manifest for $Condition $role. Use fresh Cold inputs after an invalidated cache."
                }
            }

            $prepared = $acquired[$role]
            $runtimeReport = Join-Path $report "runtime-$role"
            Invoke-WorkloadPhase "runtime-$role" 'Verify isolated application copy; run unchanged real-SQL runtime assertions' {
                & $runtimeRunner -PublishDirectory $prepared.publishPath -ReportDirectory $runtimeReport `
                    -ExpectedPublishHead $sourceSha -ExpectedBuildContext $prepared.identity
                $runtimePath = Join-Path $runtimeReport 'runtime-smoke.json'
                $runtime = Get-Content -LiteralPath $runtimePath -Raw | ConvertFrom-Json
                $assembly = Get-FileHash -LiteralPath (Join-Path $prepared.publishPath 'MyWHMS.Web.dll')
                if ($runtime.status -cne 'passed' -or $runtime.head -cne $head -or $runtime.publishAssemblySha256 -cne $assembly.Hash -or
                    $runtime.publishProvenance.manifestSha256 -cne $prepared.manifestSha256 -or
                    $runtime.coreRuntime -cne $pins.runtime -or $runtime.aspNetCoreRuntime -cne $pins.runtime -or
                    !$runtime.assertions.Count -or @($runtime.assertions | Where-Object { $_.passed -ne $true }).Count) {
                    throw "Runtime smoke receipt is incomplete or did not verify $role."
                }
                $result.artifacts[$role].runtimeReceiptSha256 = (Get-FileHash -LiteralPath $runtimePath).Hash
                $result.artifacts[$role].runtimeAssertions = $runtime.assertions.Count
            }
        } finally { if ($acquired[$role]) { $acquired[$role].lease.Dispose() } }
    }

    if ($Condition -eq 'Cold') {
        Invoke-WorkloadPhase 'release-source-export' "Export-QualificationSource $head; remove its temporary archive" {
            $null = New-Item -ItemType Directory -Path $releaseState
            Export-QualificationSource $repository $head $release
            [IO.File]::Delete("$release.tar")
        }
        Invoke-WorkloadPhase 'release-locked-restore' 'dotnet restore MyWHMS.slnx --locked-mode' {
            Push-Location -LiteralPath $release
            try { dotnet restore MyWHMS.slnx --locked-mode } finally { Pop-Location }
        }
    } else {
        $warmReleaseStorage = Get-QualificationStorage -Roots @{ releaseSourceAndBuild = $releaseState } -AllowOwnedJunctions releaseSourceAndBuild
        if ($warmReleaseStorage.status -cne 'MEASURED' -or $warmReleaseStorage.categories[0].status -cne 'MEASURED') {
            throw 'Warm Release state contains links or unreadable files.'
        }
    }
    Invoke-WorkloadPhase 'release-inputs-before' 'Compare exported inputs to the committed candidate tree' { Assert-ReleaseSource $release $head }
    [IO.File]::Open($releasePending, [IO.FileMode]::CreateNew).Dispose()
    Invoke-WorkloadPhase 'release-build' 'dotnet build MyWHMS.slnx -c Release --no-restore --tl:off -clp:PerformanceSummary' {
        Push-Location -LiteralPath $release
        try { dotnet build MyWHMS.slnx -c Release --no-restore --tl:off -clp:PerformanceSummary } finally { Pop-Location }
    }
    Invoke-WorkloadPhase 'release-output-checks' 'Validate runtimeconfig and committed source/generated/lock inputs' {
        $null = Read-WhmsPinnedRuntimeConfig (Join-Path $release 'src/MyWHMS.Web/bin/Release/net10.0') $pins
        Assert-ReleaseSource $release $head
        $null = Assert-QualificationHead $repository $head
    }
    [IO.File]::Delete($releasePending)
    $result.functionalStatus = 'PASS'
} catch {
    $failure = $_
    $result.error = $_.Exception.Message
} finally {
    Pop-Location
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
    try {
        $result.storageBeforeCleanup = Get-QualificationStorage -Roots $roots -AllowOwnedJunctions releaseSourceAndBuild
    } catch {
        $result.measurementErrors.storageBeforeCleanup = $_.Exception.Message
    }
    try {
        if ($result.measurementErrors.storageBeforeCleanup) { throw 'Cleanup withheld because its owned storage roots could not be verified.' }
        $scratchStorage = $result.storageBeforeCleanup.categories | Where-Object name -CEQ 'scratch'
        Invoke-WorkloadPhase 'cleanup' 'Delete the verified task-owned scratch directory; keep failed or incompletely measured leftovers.' {
            $item = Get-Item -LiteralPath $scratch -Force
            if ($item.FullName -cne $scratch -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                throw 'Scratch cleanup path changed.'
            }
            [IO.Directory]::Delete($scratch, (!$failure -and $scratchStorage.status -ceq 'MEASURED'))
        }
    } catch {
        $result.cleanupError = $_.Exception.Message
        if (!$failure) { $failure = $_ }
    } finally {
        try { $result.storageAfterCleanup = Get-QualificationStorage -Roots $roots -AllowOwnedJunctions releaseSourceAndBuild }
        catch { $result.measurementErrors.storageAfterCleanup = $_.Exception.Message }
        $result.sampling = Get-QualificationSampling -Samples @() -IntervalSeconds 0
        $result.endedUtc = [DateTimeOffset]::UtcNow.ToString('o')
        $result.assessment = Get-QualificationBaselineAssessment $result
        $result.status = if ($result.assessment.baselineStatus -ceq 'ELIGIBLE') { 'PASS' }
            elseif ($result.functionalStatus -ceq 'PASS') { 'NOT_VERIFIED' }
            else { 'FAILED' }
        try {
            $result | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $report 'metrics.json') -Encoding utf8
        } finally { if ($reservation) { $reservation.Dispose() } }
    }
}
if ($failure) { throw $failure }
if ($result.assessment.baselineStatus -cne 'ELIGIBLE') {
    throw "Mandatory qualification observations are incomplete. See '$report/metrics.json'."
}
if ($Condition -eq 'Cold') {
    $identity.manifests = @{}
    foreach ($role in $result.artifacts.Keys) { $identity.manifests[$role] = $result.artifacts[$role].manifestSha256 }
    $identity | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $owner -Encoding utf8
}
