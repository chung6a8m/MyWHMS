#Requires -Version 7.0
[CmdletBinding()]
param([string]$ReportDirectory = (Join-Path ([IO.Path]::GetTempPath()) "whms-plan-test-$([guid]::NewGuid().ToString('N'))"))

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$report = New-Item -ItemType Directory -Path $ReportDirectory
$fixture = New-Item -ItemType Directory -Path (Join-Path $report.FullName 'fixture')
$checks = [Collections.Generic.List[object]]::new()

function Assert-Test($Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}

function Test-Case([string]$Name, [scriptblock]$Action, [string]$ExpectedError) {
    try {
        $null = & $Action
        if ($ExpectedError) { throw "Expected rejection matching '$ExpectedError'." }
        $checks.Add(@{ name = $Name; status = 'PASS' })
    } catch {
        if ($ExpectedError -and $_.Exception.Message -match $ExpectedError -and $_.Exception.Message -notlike 'Expected rejection*') {
            $checks.Add(@{ name = $Name; status = 'PASS'; observed = $_.Exception.Message })
        } else {
            $checks.Add(@{ name = $Name; status = 'FAIL'; observed = ($_ | Out-String).Trim() })
        }
    }
}

function Invoke-FixtureGit([string[]]$Arguments) {
    $output = & git -C $fixture.FullName @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Fixture Git failed: $output" }
    $output
}

function Commit-Fixture([string]$Path, [string]$Contents) {
    $destination = Join-Path $fixture.FullName $Path
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination)
    Set-Content -LiteralPath $destination -Value $Contents
    $null = Invoke-FixtureGit @('add', '--', $Path)
    $null = Invoke-FixtureGit @('-c', 'user.name=Qualification Fixture', '-c', 'user.email=qualification@example.invalid',
        '-c', 'commit.gpgsign=false', 'commit', '--no-verify', '-m', $Contents)
    Invoke-FixtureGit @('rev-parse', 'HEAD')
}

function Copy-TestPlan {
    $plan | ConvertTo-Json -Depth 40 | ConvertFrom-Json -AsHashtable
}

function Set-FixtureUnaffectedIds([hashtable]$Plan) {
    $applicable = @($Plan.evidence | Where-Object disposition -CNE 'NOT_APPLICABLE' | ForEach-Object id)
    foreach ($delta in $Plan.changes) {
        foreach ($change in $delta.paths) {
            $change.unaffectedEvidenceIds = @($applicable | Where-Object { $_ -cnotin $change.affectedEvidenceIds })
        }
    }
}

function Write-FixtureJson([string]$Path, [System.Collections.IDictionary]$Value) {
    $Value | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $Path
    (Get-FileHash -LiteralPath $Path).Hash.ToLowerInvariant()
}

try {
    $null = Invoke-FixtureGit @('init', '--quiet')
    $null = Commit-Fixture 'src/MyWHMS.Web/packages.lock.json' '{}'
    $null = Commit-Fixture 'src/MyWHMS.Web/packages.laptop-win-x64.lock.json' '{}'
    $original = Commit-Fixture 'src/original.cs' 'original'
    $base = Commit-Fixture 'tests/SharedFixture.ps1' 'shared fixture before review base'
    $tested = Commit-Fixture 'global.json' 'toolchain change requiring guard execution'
    $candidate = Commit-Fixture 'docs/notes.md' 'documentation-only closeout'
    $gitTree = Invoke-FixtureGit @('rev-parse', "$candidate^{tree}")
    $merge = Invoke-FixtureGit @('commit-tree', $gitTree, '-p', $base, '-p', $candidate, '-m', 'fixture merge')
    $registryPath = Join-Path $report.FullName 'fixture-registry.json'
    $null = Write-FixtureJson $registryPath @{
        schemaVersion = 1
        suites = @{
            guard = @{ runner = 'tests/guard.ps1'; arguments = @{ mode = @('Exact') }; artifactIds = @('candidate', 'previous') }
            'historical-business' = @{ runner = 'tests/business.ps1'; arguments = @{}; artifactIds = @('candidate'); publishManifestIds = @('candidate') }
            'historical-guard' = @{ runner = 'tests/historical-guard.ps1'; arguments = @{}; artifactIds = @() }
            docs = @{ runner = 'tests/docs.ps1'; arguments = @{}; artifactIds = @() }
        }
        artifacts = @{
            candidate = @{ role = 'candidate'; configuration = 'Release' }
            previous = @{ role = 'baseline'; configuration = 'Release'; sourceSha = $original }
        }
    }
    $environment = @{ os = 'synthetic'; toolchain = 'fixture' }
    $archive = Join-Path $report.FullName 'old-archive.bin'
    Set-Content -LiteralPath $archive -Value 'synthetic archive bytes'
    $archiveHash = (Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant()
    $inherited = @{
        schemaVersion = 1; testedSha = $original; evidenceId = 'business'; suiteId = 'historical-business'; status = 'PASS'
        counts = @{ passed = 5; failed = 0; skipped = 0 }; environment = $environment
        archiveSha256 = $archiveHash; limitations = @('Synthetic fixture, no laptop archive inspection.')
        failures = @(@{ id = 'first'; status = 'FAIL'; resolution = 'Synthetic retry resolved the failure.' })
    }
    $businessLog = Join-Path $report.FullName 'business.log'
    Set-Content -LiteralPath $businessLog 'synthetic historical business assertions'
    Set-Content -LiteralPath (Join-Path $report.FullName 'historical-guard.log') 'synthetic historical guard assertions'
    $inherited.execution = @{ arguments = @{}; artifacts = @{ candidate = $original }
        commands = @('tests/business.ps1'); startedUtc = '2026-12-09T00:01:01Z'; endedUtc = '2026-12-09T00:01:02Z'
        logs = @(@{ path = 'business.log'; sha256 = (Get-FileHash -LiteralPath $businessLog).Hash }) }
    $fixtureManifest = @{ schemaVersion = 1; head = $original; files = @(@{ path = 'fixture.dll'; sha256 = 'b' * 64 }) }
    $manifestHash = Write-FixtureJson (Join-Path $report.FullName 'business-manifest.json') $fixtureManifest
    $inherited.execution.logs += @{ path = 'business-manifest.json'; sha256 = $manifestHash }
    $priorHash = Write-FixtureJson (Join-Path $report.FullName 'before.json') $inherited
    $priorDocs = @{
        schemaVersion = 1; testedSha = $tested; evidenceId = 'older-provenance'; suiteId = 'historical-guard'; status = 'PASS'
        counts = @{ passed = 1; failed = 0; skipped = 0 }; environment = $environment
        limitations = @('Only the documented provenance assertions.'); failures = @()
        execution = @{ arguments = @{}; artifacts = @{}; commands = @('tests/historical-guard.ps1')
            startedUtc = '2026-12-09T00:02:01Z'; endedUtc = '2026-12-09T00:02:02Z'
            logs = @(@{ path = 'historical-guard.log'; sha256 = (Get-FileHash -LiteralPath (Join-Path $report.FullName 'historical-guard.log')).Hash }) }
    }
    $priorDocsHash = Write-FixtureJson (Join-Path $report.FullName 'guard.json') $priorDocs
    $plan = @{
        schemaVersion = 1; increment = 'DEV02-A-FIXTURE'; candidateSha = $candidate; reviewedBaseSha = $base
        environment = $environment; review = @{ reviewer = 'fixture reviewer'; rationale = 'Synthetic review decisions' }
        mergeSha = $merge; requiredCiJobs = @('fixture-hosted-job'); workload = @{ purpose = 'fixture' }
        evidence = @(
            @{ id = 'guard'; gateIds = @('G-FIXTURE'); disposition = 'EXECUTE'; rationale = 'Shared guard and toolchain change.'
                suiteId = 'guard'; receiptPath = 'current-guard.json' }
            @{ id = 'business'; gateIds = @('G-FIXTURE'); disposition = 'REUSE_EVIDENCE'; rationale = 'Fixture does not share the changed parser.'
                testedSha = $original; deltaFrom = $original; deltaTo = $candidate; environment = $environment
                suiteId = 'historical-business'; originalExecution = @{ arguments = @{}; artifacts = @{ candidate = $original } }
                publishManifests = @{ candidate = @{ path = 'business-manifest.json'; sha256 = $manifestHash } }
                receiptPath = 'before.json'; receiptSha256 = $priorHash; archivePath = 'old-archive.bin'; archiveSha256 = $archiveHash }
            @{ id = 'older-provenance'; gateIds = @('G-FIXTURE'); disposition = 'REUSE_EVIDENCE'; rationale = 'Documentation leaves the receipt inputs unchanged.'
                testedSha = $tested; deltaFrom = $tested; deltaTo = $candidate; environment = $environment
                suiteId = 'historical-guard'; originalExecution = @{ arguments = @{}; artifacts = @{} }
                receiptPath = 'guard.json'; receiptSha256 = $priorDocsHash }
            @{ id = 'doc-review'; gateIds = @('G-FIXTURE'); disposition = 'EXECUTE'; rationale = 'Verify closeout documentation.'
                suiteId = 'docs'; receiptPath = 'current-docs.json' }
            @{ id = 'production'; gateIds = @('G-DEPLOY'); disposition = 'NOT_APPLICABLE'; rationale = 'Fixture concerns local coverage only.' }
        )
        suites = @(
            @{ id = 'guard'; arguments = @{ mode = 'Exact' }; evidenceIds = @('guard'); artifactIds = @('candidate', 'previous') }
            @{ id = 'docs'; arguments = @{}; evidenceIds = @('doc-review'); artifactIds = @() }
        )
        artifacts = @(
            @{ id = 'candidate'; role = 'candidate'; configuration = 'Release'; sourceSha = $candidate }
            @{ id = 'previous'; role = 'baseline'; configuration = 'Release'; sourceSha = $original }
        )
        changes = @(
            @{ fromSha = $original; toSha = $candidate; paths = @(
                @{ path = 'tests/SharedFixture.ps1'; status = 'A'; category = 'harness'; rationale = 'Fixture changes run under the guard suite.'; affectedEvidenceIds = @('guard') }
                @{ path = 'global.json'; status = 'A'; category = 'toolchain'; rationale = 'Guard suite executes the affected exact toolchain check.'; affectedEvidenceIds = @('guard') }
                @{ path = 'docs/notes.md'; status = 'A'; category = 'documentation'; rationale = 'Review the provenance assertions.'; affectedEvidenceIds = @('doc-review') }
            ) }
            @{ fromSha = $base; toSha = $candidate; paths = @(
                @{ path = 'global.json'; status = 'A'; category = 'toolchain'; rationale = 'Guard suite executes the affected exact toolchain check.'; affectedEvidenceIds = @('guard') }
                @{ path = 'docs/notes.md'; status = 'A'; category = 'documentation'; rationale = 'Review the provenance assertions.'; affectedEvidenceIds = @('doc-review') }
            ) }
            @{ fromSha = $tested; toSha = $candidate; paths = @(
                @{ path = 'docs/notes.md'; status = 'A'; category = 'documentation'; rationale = 'Review the provenance assertions.'; affectedEvidenceIds = @('doc-review') }
            ) }
        )
    }
    Set-FixtureUnaffectedIds $plan
    . (Join-Path $root 'scripts/build/RequalificationPlan.ps1')

    function Resolve-FixturePlan([hashtable]$Value) {
        Assert-RequalificationPlan $Value $fixture.FullName $registryPath -EvidenceRoot $report.FullName
    }

    function Compose-Fixture([hashtable]$Value, [string]$Name, [object[]]$Results = @()) {
        Write-RequalificationReceipt $Value $Results (Join-Path $report.FullName $Name) -Repository $fixture.FullName `
            -RegistryPath $registryPath -EvidenceRoot $report.FullName
    }

    $guardLogPath = Join-Path $report.FullName 'guard.log'
    $observedGuardInput = Invoke-FixtureGit @('show', "${candidate}:global.json")
    Assert-Test ($observedGuardInput -ceq 'toolchain change requiring guard execution') 'Candidate guard recheck did not observe the changed toolchain input.'
    Set-Content -LiteralPath $guardLogPath $observedGuardInput
    Set-Content -LiteralPath (Join-Path $report.FullName 'docs.log') 'synthetic documentation observations'
    $guardReceipt = @{ schemaVersion = 1; testedSha = $candidate; evidenceId = 'guard'; suiteId = 'guard'; status = 'PASS'
        environment = $environment; counts = @{ passed = 2; failed = 0; skipped = 0 }; limitations = @(); failures = @()
        execution = @{ arguments = @{ mode = 'Exact' }; artifacts = @{ candidate = $candidate; previous = $original }
            commands = @("git show ${candidate}:global.json"); startedUtc = '2026-12-09T01:01:01Z'; endedUtc = '2026-12-09T01:01:02Z'
            logs = @(@{ path = 'guard.log'; sha256 = (Get-FileHash -LiteralPath $guardLogPath).Hash }) } }
    $docReceipt = @{ schemaVersion = 1; testedSha = $candidate; evidenceId = 'doc-review'; suiteId = 'docs'; status = 'PASS'
        environment = $environment; counts = @{ passed = 1; failed = 0; skipped = 0 }; limitations = @(); failures = @()
        execution = @{ arguments = @{}; artifacts = @{}; commands = @('tests/docs.ps1'); startedUtc = '2026-12-09T01:01:02Z'; endedUtc = '2026-12-09T01:01:03Z'
            logs = @(@{ path = 'docs.log'; sha256 = (Get-FileHash -LiteralPath (Join-Path $report.FullName 'docs.log')).Hash }) } }
    $guardPath = Join-Path $report.FullName 'current-guard.json'
    $guardHash = Write-FixtureJson $guardPath $guardReceipt
    $guardReceiptBytes = [IO.File]::ReadAllBytes($guardPath)
    $docsHash = Write-FixtureJson (Join-Path $report.FullName 'current-docs.json') $docReceipt
    $executions = @(@{ evidenceId = 'guard'; receiptSha256 = $guardHash }, @{ evidenceId = 'doc-review'; receiptSha256 = $docsHash })

    Test-Case 'multiple evidence deltas and exact merged tree' {
        $resolved = Resolve-FixturePlan $plan
        Assert-Test ($resolved.executionEligible -and $resolved.suites.Count -eq 2 -and $resolved.artifacts.Count -eq 2) 'Expected both selected suites and artifacts.'
        Assert-Test ($resolved.git.candidateTree -eq $resolved.git.mergeTree) 'Expected actual Git tree identity.'
    }
    Test-Case 'C06 execution rejects a v1 Default plan' {
        $bad = Copy-TestPlan
        $bad.increment = 'WHMS-DEV-03C'
        $bad.evidence[0].gateIds = @('DEV03-C06')
        Resolve-FixturePlan $bad
    } 'DEV03-C06.*v2'
    Test-Case 'C06 execution rejects a Default candidate even when a baseline uses LaptopWinX64' {
        $bad = Copy-TestPlan
        $bad.increment = 'WHMS-DEV-03C'
        $bad.schemaVersion = 2
        $bad.evidence[0].gateIds = @('DEV03-C06')
        $bad.artifacts[0].buildProfile = 'Default'
        $bad.artifacts[1].buildProfile = 'LaptopWinX64'
        Resolve-FixturePlan $bad
    } 'DEV03-C06.*LaptopWinX64.*candidate'
    Test-Case 'C06 execution allows a v2 LaptopWinX64 candidate with a Default baseline' {
        $good = Copy-TestPlan
        $good.increment = 'WHMS-DEV-03C'
        $good.schemaVersion = 2
        $good.evidence[0].gateIds = @('DEV03-C06')
        $good.artifacts[0].buildProfile = 'LaptopWinX64'
        $good.artifacts[1].buildProfile = 'Default'
        Assert-Test (Resolve-FixturePlan $good).executionEligible 'Expected a profiled candidate and an independently selected Default baseline.'
    }
    Test-Case 'an unrelated execution still allows a v2 Default candidate' {
        $good = Copy-TestPlan
        $good.schemaVersion = 2
        foreach ($artifact in $good.artifacts) { $artifact.buildProfile = 'Default' }
        Assert-Test (Resolve-FixturePlan $good).executionEligible 'Expected Default to remain valid outside C06.'
    }
    foreach ($candidateProfile in 'Default', 'LaptopWinX64') {
        Test-Case "C06 reuse rejects $candidateProfile without the required candidate proof" {
            $prior = $guardReceipt | ConvertTo-Json -Depth 20 | ConvertFrom-Json -AsHashtable
            $prior.schemaVersion = 2
            $prior.testedSha = $tested
            $prior.execution.artifacts.candidate = $tested
            $prior.execution.artifactBuildProfiles = @{ candidate = $candidateProfile; previous = 'LaptopWinX64' }
            $priorPath = "c06-reused-$candidateProfile.json"
            $hash = Write-FixtureJson (Join-Path $report.FullName $priorPath) $prior
            $reuse = Copy-TestPlan
            $reuse.increment = 'WHMS-DEV-03C'
            $reuse.schemaVersion = 2
            $reuse.reviewedBaseSha = $tested
            $reuse.artifacts = @()
            $reuse.suites = @()
            $reuse.changes = @($reuse.changes[2])
            $reuse.changes[0].paths[0].affectedEvidenceIds = @()
            $reuse.evidence = @(@{
                id = 'guard'; suiteId = 'guard'; gateIds = @('DEV03-C06'); disposition = 'REUSE_EVIDENCE'
                rationale = 'Synthetic receipt with a candidate and baseline and no candidate publish manifest.'
                testedSha = $tested; deltaFrom = $tested; deltaTo = $candidate; environment = $environment
                originalExecution = @{ arguments = $prior.execution.arguments; artifacts = $prior.execution.artifacts }
                receiptPath = $priorPath; receiptSha256 = $hash; publishManifests = @{}
            })
            Set-FixtureUnaffectedIds $reuse
            $result = Compose-Fixture $reuse "c06-reuse-$candidateProfile"
            $pattern = if ($candidateProfile -ceq 'Default') { 'DEV03-C06.*LaptopWinX64.*candidate' } else { "manifest for 'candidate'.*missing" }
            $rejected = $result.localStatus -ceq 'NOT_VERIFIED' -and $result.unmetRequirements[0].reason -match $pattern
            Assert-Test $rejected 'The original candidate must prove LaptopWinX64 through its own manifest.'
        }
    }
    Test-Case 'review base does not cover earlier shared harness change' {
        $bad = Copy-TestPlan
        $bad.changes[0].paths = $bad.changes[0].paths | Where-Object path -ne 'tests/SharedFixture.ps1'
        Resolve-FixturePlan $bad
    } 'omits.*tests/SharedFixture.ps1'
    Test-Case 'identical toolchain change cannot have conflicting impact' {
        $bad = Copy-TestPlan
        $bad.changes[1].paths[0].affectedEvidenceIds = @()
        Set-FixtureUnaffectedIds $bad
        Resolve-FixturePlan $bad
    } 'Inconsistent.*impact.*global.json'
    Test-Case 'a reused obligation cannot disappear from the same change disposition' {
        $bad = Copy-TestPlan
        $bad.changes[1].paths[0].affectedEvidenceIds += 'business'
        Set-FixtureUnaffectedIds $bad
        Resolve-FixturePlan $bad
    } 'Inconsistent.*impact.*global.json'
    Test-Case 'identical change cannot have conflicting categories' {
        $bad = Copy-TestPlan
        $bad.changes[1].paths[0].category = 'build'
        Resolve-FixturePlan $bad
    } 'Inconsistent.*impact.*global.json'
    Test-Case 'a shared input must explicitly disposition each applicable obligation' {
        $bad = Copy-TestPlan
        $bad.changes[1].paths[0].affectedEvidenceIds = @()
        Resolve-FixturePlan $bad
    } 'Incomplete.*impact.*global.json'
    $next = Commit-Fixture 'docs/notes.md' 'second documentation revision'
    $different = Copy-TestPlan
    $different.Remove('mergeSha')
    $different.candidateSha = $next
    $different.artifacts[0].sourceSha = $next
    $different.reviewedBaseSha = $candidate
    $different.changes = @($different.changes[0], $different.changes[2], @{
        fromSha = $candidate; paths = @(@{ path = 'docs/notes.md'; status = 'M'; category = 'documentation'
            rationale = 'The second edit fixes typography without changing the audited provenance.'
            affectedEvidenceIds = @(); overlapRationale = 'The first provenance text is present at this starting blob. The end blob changes typography only.' })
    })
    foreach ($delta in $different.changes) {
        $delta.toSha = $next
        if ($delta.fromSha -cne $candidate) {
            ($delta.paths | Where-Object path -CEQ 'docs/notes.md').overlapRationale =
                'The starting blob is absent. This net addition includes the provenance text that the doc review covers.'
        }
    }
    foreach ($item in $different.evidence | Where-Object disposition -CEQ 'REUSE_EVIDENCE') { $item.deltaTo = $next }
    Set-FixtureUnaffectedIds $different
    Test-Case 'same path with different blob changes may have different reviewed impacts' {
        Assert-Test (Resolve-FixturePlan $different).executionEligible 'A reviewed different Git transition failed.'
    }
    Test-Case 'different overlapping endpoints with divergent impact need review' {
        $ambiguous = $different | ConvertTo-Json -Depth 40 | ConvertFrom-Json -AsHashtable
        $ambiguous.changes[-1].paths[0].Remove('overlapRationale')
        Resolve-FixturePlan $ambiguous
    } 'overlap rationale.*docs/notes.md'
    Test-Case 'unknown change category' {
        $bad = Copy-TestPlan
        $bad.changes[0].paths[0].category = 'unknown'
        Resolve-FixturePlan $bad
    } 'Unknown change category'
    Test-Case 'reuse affected by shared harness' {
        $bad = Copy-TestPlan
        $bad.changes[0].paths[0].affectedEvidenceIds = @('business')
        Set-FixtureUnaffectedIds $bad
        Resolve-FixturePlan $bad
    } 'affects reused evidence'
    Test-Case 'post-test code change requires re-execution' {
        $bad = Copy-TestPlan
        $bad.evidence[2].testedSha = $base
        $bad.evidence[2].deltaFrom = $base
        $bad.changes = @($bad.changes[0], $bad.changes[1])
        $bad.changes[0].paths[1].affectedEvidenceIds += 'older-provenance'
        $bad.changes[1].paths[0].affectedEvidenceIds += 'older-provenance'
        Set-FixtureUnaffectedIds $bad
        Resolve-FixturePlan $bad
    } 'affects reused evidence'
    Test-Case 'unknown suite ID' {
        $bad = Copy-TestPlan
        $bad.suites[0].id = 'undefined'
        Resolve-FixturePlan $bad
    } 'Unsupported suite'
    Test-Case 'unknown suite prerequisite ID' {
        $bad = Copy-TestPlan
        $bad.suites[0].artifactIds += 'undefined'
        Resolve-FixturePlan $bad
    } 'artifact.*requirements'
    Test-Case 'omitted baseline' {
        $bad = Copy-TestPlan
        $bad.artifacts = @($bad.artifacts[0])
        Resolve-FixturePlan $bad
    } 'Missing required artifact'
    Test-Case 'unsupported suite arguments' {
        $bad = Copy-TestPlan
        $bad.suites[0].arguments.mode = 'skip'
        Resolve-FixturePlan $bad
    } 'Unsupported argument'
    Test-Case 'duplicated evidence bytes' {
        $bad = Copy-TestPlan
        $bad.evidence[2].receiptSha256 = $priorHash
        Resolve-FixturePlan $bad
    } 'Duplicate.*receipt'
    Test-Case 'missing archive cannot become independently rehashed' {
        $bad = Copy-TestPlan
        $bad.evidence[1].archivePath = 'missing.zip'
        $result = Compose-Fixture $bad 'missing-archive' $executions
        Assert-Test ($result.localStatus -eq 'NOT_VERIFIED' -and !$result.reusedEvidence[0].archiveRehashed) 'Missing archive was treated as proof.'
    }
    Test-Case 'altered reused receipt leaves local acceptance unverified' {
        $bad = Copy-TestPlan
        $bad.evidence[1].receiptSha256 = 'a' * 64
        $result = Compose-Fixture $bad 'altered-receipt' $executions
        Assert-Test ($result.localStatus -eq 'NOT_VERIFIED' -and $result.unmetRequirements[0].reason -match 'hash') 'Altered receipt was treated as proof.'
    }
    Test-Case 'missing reused receipt leaves local acceptance unverified' {
        $bad = Copy-TestPlan
        $bad.evidence[1].receiptPath = 'missing.json'
        $result = Compose-Fixture $bad 'missing-receipt' $executions
        Assert-Test ($result.localStatus -eq 'NOT_VERIFIED' -and $result.unmetRequirements[0].reason -match 'missing') 'Missing receipt was treated as proof.'
    }
    Test-Case 'unresolved historical failure cannot be inherited' {
        $bad = Copy-TestPlan
        $inherited.failures[0].resolution = ''
        $bad.evidence[1].receiptPath = 'unresolved.json'
        $bad.evidence[1].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'unresolved.json') $inherited
        $inherited.failures[0].resolution = 'Synthetic retry resolved the failure.'
        $result = Compose-Fixture $bad 'unresolved-failure' $executions
        Assert-Test ($result.localStatus -eq 'NOT_VERIFIED' -and $result.unmetRequirements[0].reason -match 'unresolved') 'Unresolved failure was suppressed.'
    }
    Test-Case 'validation alone cannot claim execution' {
        $result = Write-RequalificationReceipt $plan @() (Join-Path $report.FullName 'validation-only') `
            -Repository $fixture.FullName -RegistryPath $registryPath -EvidenceRoot $report.FullName -ValidateOnly
        Assert-Test ($result.validatedOnly -and $result.localStatus -eq 'NOT_VERIFIED' -and $result.executionSummary.total -eq 0 -and
            $result.requiredCi.status -eq 'NOT_VERIFIED') 'Validation invented a candidate run or CI.'
    }
    Test-Case 'candidate execution and reuse remain separate with original metadata' {
        $result = Compose-Fixture $plan 'complete-local' $executions
        Assert-Test ($result.localStatus -eq 'PASS' -and $result.requiredCi.status -eq 'NOT_VERIFIED') 'Required CI is independent of local coverage.'
        Assert-Test ($result.executionSummary.total -eq 2 -and $result.reusedEvidence.Count -eq 2) 'Reuse inflated execution count.'
        $business = $result.reusedEvidence | Where-Object evidenceId -eq 'business'
        Assert-Test ($business.receipt.testedSha -eq $original -and $business.receipt.counts.passed -eq 5 -and $business.receipt.environment.os -eq 'synthetic') 'Original receipt metadata was rewritten.'
        Assert-Test ($business.archiveRehashed -and $business.receipt.limitations.Count -eq 1 -and $business.receipt.failures.Count -eq 1) 'Archive limits or failed attempts were lost.'
    }
    Test-Case 'unexpected required skip is a coverage failure' {
        $guardReceipt.status = 'SKIPPED'
        $guardReceipt.counts.skipped = 1
        try {
            $hash = Write-FixtureJson $guardPath $guardReceipt
            $result = Compose-Fixture $plan 'skipped-execution' @(@{ evidenceId = 'guard'; receiptSha256 = $hash }, $executions[1])
            Assert-Test ($result.localStatus -ne 'PASS' -and $result.executionSummary.passed -eq 1) 'Skipped check was counted as an execution PASS.'
        } finally {
            $guardReceipt.status = 'PASS'
            $guardReceipt.counts.skipped = 0
            [IO.File]::WriteAllBytes($guardPath, $guardReceiptBytes)
        }
    }
    Test-Case 'old execution cannot be reported as candidate' {
        $guardReceipt.testedSha = $tested
        try {
            $hash = Write-FixtureJson $guardPath $guardReceipt
            $result = Compose-Fixture $plan 'old-execution' @(@{ evidenceId = 'guard'; receiptSha256 = $hash }, $executions[1])
            Assert-Test ($result.localStatus -eq 'NOT_VERIFIED' -and $result.executionSummary.total -eq 1) 'Older execution was presented as candidate evidence.'
        } finally {
            $guardReceipt.testedSha = $candidate
            [IO.File]::WriteAllBytes($guardPath, $guardReceiptBytes)
        }
    }
    Test-Case 'execution must use the declared historical baseline' {
        $guardReceipt.execution.artifacts.previous = $base
        try {
            $hash = Write-FixtureJson $guardPath $guardReceipt
            $result = Compose-Fixture $plan 'wrong-execution-baseline' @(@{ evidenceId = 'guard'; receiptSha256 = $hash }, $executions[1])
            Assert-Test ($result.localStatus -eq 'NOT_VERIFIED' -and $result.unmetRequirements[0].reason -match 'artifact') 'Incorrect historical baseline was accepted.'
        } finally {
            $guardReceipt.execution.artifacts.previous = $original
            [IO.File]::WriteAllBytes($guardPath, $guardReceiptBytes)
        }
    }
    Test-Case 'raw evidence hash must match the execution manifest' {
        Set-Content -LiteralPath $guardLogPath 'altered guard observations'
        try {
            $result = Compose-Fixture $plan 'changed-execution-log' $executions
            Assert-Test ($result.localStatus -eq 'NOT_VERIFIED' -and $result.unmetRequirements[0].reason -match 'log hash') 'Altered raw log was accepted.'
        } finally {
            Set-Content -LiteralPath $guardLogPath $observedGuardInput
        }
    }
    function Assert-EvidenceUnverified($Result, [string]$Reason) {
        $observed = @($Result.unmetRequirements | ForEach-Object reason) -join ' | '
        Assert-Test ($Result.localStatus -eq 'NOT_VERIFIED' -and $observed -match $Reason) "Expected NOT_VERIFIED for '$Reason'. Observed $($Result.localStatus): $observed"
    }

    Test-Case 'inherited raw bytes are checked with an intact receipt' {
        $bytes = [IO.File]::ReadAllBytes($businessLog)
        try {
            Set-Content -LiteralPath $businessLog 'altered business assertions'
            Assert-EvidenceUnverified (Compose-Fixture $plan 'altered-inherited-raw' $executions) 'log hash mismatch'
        } finally { [IO.File]::WriteAllBytes($businessLog, $bytes) }
    }
    Test-Case 'mandatory inherited raw log missing' {
        $bytes = [IO.File]::ReadAllBytes($businessLog)
        try {
            [IO.File]::Delete($businessLog)
            Assert-EvidenceUnverified (Compose-Fixture $plan 'missing-inherited-raw' $executions) 'log missing'
        } finally { [IO.File]::WriteAllBytes($businessLog, $bytes) }
    }
    Test-Case 'inherited receipt cannot use another suite' {
        $bad = Copy-TestPlan
        $wrong = $inherited.Clone()
        $wrong.suiteId = 'historical-guard'
        $bad.evidence[1].receiptPath = 'wrong-suite.json'
        $bad.evidence[1].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'wrong-suite.json') $wrong
        Assert-EvidenceUnverified (Compose-Fixture $bad 'wrong-inherited-suite' $executions) 'suite identity'
    }
    Test-Case 'inherited artifact must use original source identity' {
        $bad = Copy-TestPlan
        $wrong = $inherited.Clone()
        $wrong.execution = $inherited.execution.Clone()
        $wrong.execution.artifacts = @{ candidate = $candidate }
        $bad.evidence[1].receiptPath = 'wrong-artifacts.json'
        $bad.evidence[1].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'wrong-artifacts.json') $wrong
        Assert-EvidenceUnverified (Compose-Fixture $bad 'wrong-inherited-artifacts' $executions) 'artifact source'
    }
    Test-Case 'an archive hash cannot fill missing mandatory execution metadata' {
        $bad = Copy-TestPlan
        $legacy = $inherited.Clone()
        $legacy.Remove('execution')
        $bad.evidence[1].receiptPath = 'archive-only.json'
        $bad.evidence[1].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'archive-only.json') $legacy
        $result = Compose-Fixture $bad 'archive-only' $executions
        Assert-EvidenceUnverified $result 'execution metadata'
        Assert-Test ($result.reusedEvidence[0].archiveRehashed -and !$result.reusedEvidence[0].rawEvidenceRehashed) 'Archive and raw proof were conflated.'
    }
    Test-Case 'one archive contains independently sourced assertions' {
        $variant = Copy-TestPlan
        $prior = $priorDocs.Clone()
        $prior.archiveSha256 = $archiveHash
        $variant.evidence[2].receiptPath = 'shared-archive.json'
        $variant.evidence[2].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'shared-archive.json') $prior
        $variant.evidence[2].archivePath = 'old-archive.bin'
        $variant.evidence[2].archiveSha256 = $archiveHash
        $result = Compose-Fixture $variant 'shared-archive' $executions
        Assert-Test ($result.localStatus -eq 'PASS' -and @($result.reusedEvidence | Where-Object archiveRehashed).Count -eq 2) 'Independent obligations sharing an archive were not accepted.'
    }
    Test-Case 'two inherited envelopes cannot count the same assertions' {
        $bad = Copy-TestPlan
        $duplicate = $priorDocs.Clone()
        $duplicate.execution = $priorDocs.execution.Clone()
        $duplicate.execution.logs = $inherited.execution.logs
        $bad.evidence[2].receiptPath = 'duplicate-inherited.json'
        $bad.evidence[2].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'duplicate-inherited.json') $duplicate
        Assert-EvidenceUnverified (Compose-Fixture $bad 'duplicate-inherited' $executions) 'Duplicate raw execution evidence'
    }
    Test-Case 'new and inherited envelopes cannot count the same assertions' {
        $bad = Copy-TestPlan
        $duplicate = $priorDocs.Clone()
        $duplicate.execution = $priorDocs.execution.Clone()
        $duplicate.execution.logs = $docReceipt.execution.logs
        $bad.evidence[2].receiptPath = 'duplicate-cross.json'
        $bad.evidence[2].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'duplicate-cross.json') $duplicate
        Assert-EvidenceUnverified (Compose-Fixture $bad 'duplicate-cross' $executions) 'Duplicate raw execution evidence'
    }
    Test-Case 'new envelopes cannot count the same assertions' {
        $duplicate = $docReceipt.Clone()
        $duplicate.execution = $docReceipt.execution.Clone()
        $duplicate.execution.logs = $guardReceipt.execution.logs
        try {
            $hash = Write-FixtureJson (Join-Path $report.FullName 'current-docs.json') $duplicate
            Assert-EvidenceUnverified (Compose-Fixture $plan 'duplicate-new' @($executions[0], @{ evidenceId = 'doc-review'; receiptSha256 = $hash })) 'Duplicate raw execution evidence'
        } finally { $null = Write-FixtureJson (Join-Path $report.FullName 'current-docs.json') $docReceipt }
    }
    Test-Case 'a shared raw log can support disjoint reviewed assertion scopes' {
        $variant = Copy-TestPlan
        $prior = $priorDocs.Clone()
        $prior.execution = $priorDocs.execution.Clone()
        $prior.execution.logs = @($inherited.execution.logs[0])
        $variant.evidence[2].receiptPath = 'shared-proof.json'
        $variant.evidence[2].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'shared-proof.json') $prior
        $variant.evidence[1].rawEvidenceCoverage = @{ 'business.log' = @{ assertionIds = @('stock-ledger'); rationale = 'Shared output lines covering stock.' } }
        $variant.evidence[2].rawEvidenceCoverage = @{ 'business.log' = @{ assertionIds = @('session-provenance'); rationale = 'Shared output lines covering session origin.' } }
        $result = Compose-Fixture $variant 'shared-proof' $executions
        Assert-Test ($result.localStatus -eq 'PASS') 'Reviewed disjoint coverage in one raw log was not accepted.'
        $variant.evidence[2].rawEvidenceCoverage['business.log'].assertionIds = @('stock-ledger')
        Assert-EvidenceUnverified (Compose-Fixture $variant 'overlapping-shared-proof' $executions) 'Duplicate raw execution evidence'
    }
    Test-Case 'independent runs may produce identical raw bytes' {
        $variant = Copy-TestPlan
        $prior = $priorDocs.Clone()
        $prior.execution = $priorDocs.execution.Clone()
        Copy-Item -LiteralPath $businessLog -Destination (Join-Path $report.FullName 'copied-independent.log')
        $prior.execution.logs = @(@{ path = 'copied-independent.log'; sha256 = $inherited.execution.logs[0].sha256 })
        $variant.evidence[2].receiptPath = 'independent-matching-bytes.json'
        $variant.evidence[2].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'independent-matching-bytes.json') $prior
        Assert-Test ((Compose-Fixture $variant 'independent-matching-bytes' $executions).localStatus -eq 'PASS') 'Separate recorded runs were mistaken for a duplicate.'
    }
    Test-Case 'same logical invocation cannot be counted with a different log' {
        $variant = Copy-TestPlan
        $prior = $priorDocs.Clone()
        $prior.execution = $priorDocs.execution.Clone()
        $prior.execution.startedUtc = $inherited.execution.startedUtc
        $prior.execution.endedUtc = $inherited.execution.endedUtc
        $prior.execution.commands = $inherited.execution.commands
        $variant.evidence[2].receiptPath = 'logical-duplicate.json'
        $variant.evidence[2].receiptSha256 = Write-FixtureJson (Join-Path $report.FullName 'logical-duplicate.json') $prior
        Assert-EvidenceUnverified (Compose-Fixture $variant 'logical-duplicate' $executions) 'Duplicate logical execution'
    }
    Test-Case 'runtime manifest proof is distinct from published payload verification' {
        $result = Compose-Fixture $plan 'manifest-levels' $executions
        $prior = $result.reusedEvidence[0]
        Assert-Test ($result.localStatus -eq 'PASS' -and $prior.receiptRehashed -and $prior.rawEvidenceRehashed -and
            $prior.publishManifests.Count -eq 1 -and $prior.publishManifests[0].manifestRehashed -and
            !$prior.publishedPayloadRehashed) 'Manifest verification obscured published payload limits.'
        $missing = Copy-TestPlan
        $missing.evidence[1].Remove('publishManifests')
        Assert-EvidenceUnverified (Compose-Fixture $missing 'missing-required-manifest' $executions) 'publish manifest references'
    }
    Test-Case 'unknown revision or altered merge tree' {
        $bad = Copy-TestPlan
        $bad.mergeSha = $tested
        Resolve-FixturePlan $bad
    } 'merge.*tree'
    Test-Case 'MAINT-01 worked fixture preserves historical verification limits' {
        $precedent = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fixtures/maint01-plan.json') -Raw | ConvertFrom-Json -AsHashtable
        $maintRegistry = Join-Path $report.FullName 'maint-registry.json'
        $null = Write-FixtureJson $maintRegistry @{ schemaVersion = 1; artifacts = @{}; suites = @{
                'maint-fixture-scope' = @{ runner = 'synthetic scope fixture'; arguments = @{}; artifactIds = @() }
            } }
        $maintEvidence = foreach ($check in $precedent.finalAffectedChecks) {
            @{ id = $check; gateIds = @('MAINT-fixture'); disposition = 'EXECUTE'; suiteId = 'maint-fixture-scope'
                rationale = 'Affected check identified by the MAINT-01 closeout. This fixture does not run it.'; receiptPath = "maint-final-$check.json" }
        }
        foreach ($reused in $precedent.reused) {
            $id = $reused.caseId
            $hash = Write-FixtureJson (Join-Path $report.FullName "maint-synthetic-$id.json") @{
                schemaVersion = 1; testedSha = $precedent.testedSha; evidenceId = $id; suiteId = 'synthetic prior receipt'; status = 'PASS'
                counts = @{ passed = 1; failed = 0; skipped = 0 }; environment = $environment; limitations = @($reused.inspectionLimit)
                failures = @(); archiveSha256 = $reused.archiveSha256
            }
            $maintEvidence += @{ id = $id; gateIds = @('MAINT-fixture'); disposition = 'REUSE_EVIDENCE'; rationale = $reused.rationale
                testedSha = $precedent.testedSha; deltaFrom = $precedent.testedSha; deltaTo = $precedent.candidateSha; environment = $environment
                receiptPath = "maint-synthetic-$id.json"; receiptSha256 = $hash; archiveSha256 = $reused.archiveSha256 }
        }
        $maintPlan = @{
            schemaVersion = 1; increment = 'MAINT01-synthetic-disposition'; environment = $environment; workload = @{}
            candidateSha = $precedent.candidateSha; reviewedBaseSha = $precedent.testedSha; mergeSha = $precedent.mergeSha
            review = @{ reviewer = 'synthetic fixture'; rationale = $precedent.purpose }; requiredCiJobs = @('historic workflow')
            changes = @(@{ fromSha = $precedent.testedSha; toSha = $precedent.candidateSha; paths = $precedent.changes })
            evidence = $maintEvidence; artifacts = @(); suites = @(@{ id = 'maint-fixture-scope'; arguments = @{}
                    evidenceIds = $precedent.finalAffectedChecks; artifactIds = @() })
        }
        Set-FixtureUnaffectedIds $maintPlan
        $result = Write-RequalificationReceipt $maintPlan @() (Join-Path $report.FullName 'maint-validation') -Repository $root `
            -RegistryPath $maintRegistry -EvidenceRoot $report.FullName -ValidateOnly
        Assert-Test ($result.git.candidateTree -eq $precedent.tree -and $result.git.mergeTree -eq $precedent.tree) 'Historical Git tree relation differs.'
        Assert-Test (!$result.executionEligible -and $result.localStatus -eq 'NOT_VERIFIED' -and $result.executionSummary.total -eq 0 -and
            $result.suites['maint-fixture-scope'].evidenceIds.Count -eq 6) 'MAINT-01 fixture changed scope or claimed current historical execution.'
        Assert-Test ($result.reusedEvidence.Count -eq 2 -and $result.reusedEvidence[0].evidenceId -eq 'MAINT-04' -and
            !@($result.reusedEvidence | Where-Object { $_.archiveRehashed -or $_.status -ne 'NOT_VERIFIED' }).Count) 'Unavailable historical archive claimed as rehashed.'
    }
} catch {
    $checks.Add(@{ name = 'fixture setup'; status = 'FAIL'; observed = ($_ | Out-String).Trim() })
} finally {
    $head = & git -C $root rev-parse HEAD
    @{ head = $head; checks = $checks } | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath (Join-Path $report.FullName 'plan-test.json')
    foreach ($check in $checks) { Write-Host "$($check.status) $($check.name) $($check.observed)" }
}
if (!$checks.Count -or @($checks | Where-Object status -ne 'PASS').Count) { throw "Requalification plan regression failed. See $report." }
