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

# The validator recomputes the complete no-renames delta. Keep exact raw object
# identities for review, including generated non-Markdown evidence under docs.
$inventory = 'pg02-sql-inventory-current'
$master = 'pg02-sql-masterdata-current-browser'
$both = @($inventory, $master)
$rows = @(foreach ($path in ($delta.Keys | Sort-Object -CaseSensitive)) {
    $affected = $both
    switch -CaseSensitive -Regex ($path) {
        '^(docs/.+\.md|(?:.*/)?(?:README|AGENTS|CHANGELOG)\.md)$' {
            $category = 'documentation'; $affected = @()
            $reason = 'Guidance or historical review outside both executable contracts.'; break
        }
        '^docs/' {
            $category = 'generated'; $affected = @()
            $reason = 'Archived evidence or earlier draft, excluded from publication and both selected runners.'; break
        }
        '^src/MyWHMS.Web/Migrations/Postgres/' {
            $category = 'migration'
            $reason = 'Provider-specific migrations share discovery in the application. Verify both SQL schemas and version vectors.'; break
        }
        '^src/MyWHMS.Web/Modules/ServerTypes/' {
            $category = 'generated'; $affected = @($master)
            $reason = 'Generated client capability contract observed by native browser flows. Inventory posting has no TS client.'; break
        }
        '^src/MyWHMS.Web/' {
            $category = 'application'
            $reason = 'Shared published application. Verify history and posting invariants as well as catalog, scope, numbering, HTTP and browser flows.'; break
        }
        '^(tests/postgres/|scripts/build/Invoke-PostgresSmoke\.ps1$)' {
            $category = if ($path.StartsWith('tests/')) { 'harness' } else { 'build' }
            $affected = @()
            $reason = 'PG-only adapter or oracle covered by independent hosted Full. Neither SQL adapter invokes it.'; break
        }
        '^tests/masterdata/' {
            $category = 'harness'; $affected = @($master)
            $reason = 'Review native master-data HTTP and browser inputs as a group. No inventory fixture loads this directory.'; break
        }
        '^tests/qualification/' {
            $category = 'harness'; $reason = 'Controls selection, provenance or execution of the two registered suites.'; break
        }
        '^\.github/workflows/' {
            $category = 'ci'; $reason = 'Hosted runner, checkout and evidence collection for both suites.'; break
        }
        default { throw "Review additional PG02 impact before execution for $path." }
    }
    @{ path = $path; status = $delta[$path].status; gitIdentity = $delta[$path].identity
        category = $category; rationale = $reason; affectedEvidenceIds = $affected
        unaffectedEvidenceIds = @($both | Where-Object { $_ -cnotin $affected }) }
})
$plan = [ordered]@{
    schemaVersion = 2; increment = 'WHMS-PG-02'; reviewedBaseSha = $base; candidateSha = $head
    environment = @{ architecture = 'X64'; dotnetSdk = '10.0.405'; node = 'v24.23.0'; npm = '11.21.3' }
    workload = @{}
    review = @{ reviewer = 'PG02 Task 9 coordinator'
        rationale = 'Run both affected current-business suites. Join the two ordinary runtime matrices, PG Full, source review and vendor checks separately.' }
    changes = @(@{ fromSha = $base; toSha = $head; paths = $rows })
    requiredCiJobs = @('Build and runtime (ubuntu-24.04)', 'Build and runtime (windows-2025)',
        'Verify source (ubuntu-latest)', 'Verify source (windows-latest)',
        'PostgreSQL PG02/Http, Browser and Full diagnostics (ubuntu-24.04)', 'PG02 SQL Server current business (windows-2025)')
    artifacts = @(@{ id = 'candidate'; role = 'candidate'; sourceSha = $head; configuration = 'Release'; buildProfile = 'Default' })
    suites = @(
        @{ id = 'selected-inventory-current'; arguments = @{}; artifactIds = @('candidate'); evidenceIds = @($inventory) }
        @{ id = 'selected-masterdata-current-browser'; arguments = @{}; artifactIds = @('candidate'); evidenceIds = @($master) }
    )
    evidence = @(
        @{ id = $inventory; disposition = 'EXECUTE'; suiteId = 'selected-inventory-current'; gateIds = @('PG02-13')
            receiptPath = 'inventory.json'; rationale = 'Real posting, currency and product history, retries and invariants including depletion.' }
        @{ id = $master; disposition = 'EXECUTE'; suiteId = 'selected-masterdata-current-browser'; gateIds = @('PG02-13')
            receiptPath = 'masterdata.json'; rationale = 'Actual catalog, numbering, UOM, permissions and warehouse scope over native HTTP and Chrome.' }
    )
}
$planPath = Join-Path $root 'impact.json'
$plan | ConvertTo-Json -Depth 14 | Set-Content -LiteralPath $planPath
$planHash = (Get-FileHash $planPath).Hash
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
