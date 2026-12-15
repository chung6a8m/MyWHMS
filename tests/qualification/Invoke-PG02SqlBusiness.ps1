#Requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string]$ExpectedHead)

$ErrorActionPreference = 'Stop'
if (!$IsWindows -or $env:GITHUB_ACTIONS -cne 'true' -or !$env:RUNNER_TEMP) {
    throw 'This PG02 coordinator requires the disposable Windows Actions runner.'
}
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/QualificationProvenance.ps1')
. (Join-Path $repository 'scripts/build/RequalificationPlan.ps1')
$root = Join-Path $env:RUNNER_TEMP 'pg02-sql'
$cache = Join-Path $env:RUNNER_TEMP 'pg02-cache'
$scratch = Join-Path $env:RUNNER_TEMP 'pg02-q'
foreach ($path in $root, $cache, $scratch) {
    if (Test-Path -LiteralPath $path) { throw "Refusing to reuse an existing path $path." }
}
$null = New-Item -ItemType Directory -Path $root
$base = '65cc659bf12c3a7572edf8b119c77ca340890e1e'
$head = Assert-QualificationHead $repository $ExpectedHead
$delta = Get-RequalificationGitDelta $repository $base $head -IncludeIdentity
$migrations = 'src/MyWHMS.Web/Migrations/DefaultDB'
$trees = @(foreach ($revision in $base, $head) {
    $tree = Invoke-RequalificationGit $repository @('rev-parse', '--verify', "$($revision):$migrations")
    $blobs = @(Invoke-RequalificationGit $repository @('ls-tree', '-r', $revision, '--', $migrations))
    @{ sha = $revision; tree = Get-RequalificationGitTree $repository $revision; migrationTree = $tree; migrations = $blobs }
})
@{ revisions = $trees; githubSha = $env:GITHUB_SHA; runId = $env:GITHUB_RUN_ID; runAttempt = $env:GITHUB_RUN_ATTEMPT
    runner = $env:RUNNER_OS; job = $env:GITHUB_JOB; repository = $env:GITHUB_REPOSITORY } |
    ConvertTo-Json -Depth 8 | Set-Content (Join-Path $root 'source.json')
foreach ($revision in $trees) {
    if ($revision.migrationTree -cne 'd6b19ae4e774507d45ff42e23ef34c48fa9e624a' -or $revision.migrations.Count -ne 28) {
        throw "Historical SQL Server migrations differ from PG01 at $($revision.sha)."
    }
}

# Only substitute candidate identities. The existing validator independently
# recomputes paths/status against the reviewed inventory before any publication.
$templatePath = 'tests/qualification/pg02-impact.json'
$template = Join-Path $repository $templatePath
$plan = Read-RequalificationPlan $template
$slot = '__CANDIDATE_SHA__'
if ($plan.reviewedBaseSha -cne $base -or $plan.candidateSha -cne $slot -or
    $plan.artifacts.Count -ne 1 -or $plan.artifacts[0].sourceSha -cne $slot -or
    $plan.changes.Count -ne 1 -or $plan.changes[0].fromSha -cne $base -or $plan.changes[0].toSha -cne $slot -or
    $plan.suites.Count -ne 2 -or $plan.suites[0].id -cne 'selected-inventory-current' -or
    $plan.suites[1].id -cne 'selected-masterdata-current-browser' -or $plan.artifacts[0].buildProfile -cne 'Default') {
    throw 'PG02 requires the reviewed candidate-neutral Default selection and both suites.'
}
$plan.candidateSha = $head
$plan.artifacts[0].sourceSha = $head
$plan.changes[0].toSha = $head
$planPath = Join-Path $root 'impact.json'
$plan | ConvertTo-Json -Depth 14 | Set-Content -LiteralPath $planPath
$planHash = (Get-FileHash $planPath).Hash
$identities = @(foreach ($path in ($delta.Keys | Sort-Object -CaseSensitive)) {
    @{ path = $path; status = $delta[$path].status; gitIdentity = $delta[$path].identity }
})
@{ templatePath = $templatePath; templateSha256 = (Get-FileHash $template).Hash
    templateBlob = Invoke-RequalificationGit $repository @('rev-parse', '--verify', "$($head):$templatePath")
    impactSha256 = $planHash; changes = $identities } |
    ConvertTo-Json -Depth 8 | Set-Content (Join-Path $root 'impact-source.json')
$runner = Join-Path $PSScriptRoot 'Invoke-Requalification.ps1'
& $runner -Plan $planPath -ReportDirectory (Join-Path $root 'validation') -ValidateOnly
foreach ($tool in 'SqlLocalDB', 'sqlcmd') { $null = Get-Command $tool -CommandType Application -ErrorAction Stop }
$selected = Join-Path $root 'selected'
$runPath = Join-Path $selected 'selected-run.json'
$failure = $null
try {
    & $runner -Plan $planPath -ReportDirectory $selected -CacheRoot $cache -ScratchRoot $scratch
    $result = Get-Content (Join-Path $selected 'requalification.json') -Raw | ConvertFrom-Json -AsHashtable
    if ((Get-FileHash $planPath).Hash -cne $planHash -or $result.candidateSha -cne $head -or $result.validatedOnly -or
        $result.localStatus -cne 'PASS' -or $result.executionSummary.total -ne 2 -or $result.executionSummary.passed -ne 2 -or
        $result.unmetRequirements.Count -or $result.exclusions.Count -or $result.reusedEvidence.Count) {
        throw 'PG02 requires two fresh, complete, source-bound SQL Server executions.'
    }
} catch {
    $failure = $_
    ($_ | Out-String) | Set-Content (Join-Path $root 'primary-error.log')
} finally {
    try {
        $run = Get-Content $runPath -Raw | ConvertFrom-Json -AsHashtable
        $key = $run.preparations.candidate.key
        if ($run.candidateSha -cne $head -or $run.storageRoots.cache -cne $cache -or $key -cnotmatch '^[0-9a-f]{64}$') {
            throw 'No verified preparation key for this run. No cache entry removed.'
        }
        $clear = Join-Path $repository 'scripts/build/Clear-QualificationCache.ps1'
        $retired = & $clear -CacheRoot $cache -EntryId $key -Confirm:$false
        $retired | ConvertTo-Json -Depth 12 | Set-Content (Join-Path $root 'retirement.json')
        if ($retired.status -cne 'REMOVED' -or $retired.entryAfter.status -cne 'ABSENT' -or $run.cleanup.status -cne 'ABSENT' -or
            $run.operationalFailures.Count) { throw 'Selected execution or owned-resource retirement was incomplete.' }
    } catch {
        ($_ | Out-String) | Set-Content (Join-Path $root 'retirement-error.log')
        if (!$failure) { $failure = $_ }
    }
}
if ($failure) { throw $failure }
$null = Assert-QualificationHead $repository $head
