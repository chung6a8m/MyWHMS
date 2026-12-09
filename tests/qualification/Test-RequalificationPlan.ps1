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

function Write-FixtureJson([string]$Path, [System.Collections.IDictionary]$Value) {
    $Value | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $Path
    (Get-FileHash -LiteralPath $Path).Hash.ToLowerInvariant()
}

try {
    $null = Invoke-FixtureGit @('init', '--quiet')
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
    $priorHash = Write-FixtureJson (Join-Path $report.FullName 'before.json') $inherited
    $priorDocsHash = Write-FixtureJson (Join-Path $report.FullName 'guard.json') @{
        schemaVersion = 1; testedSha = $tested; evidenceId = 'older-provenance'; suiteId = 'historical-guard'; status = 'PASS'
        counts = @{ passed = 1; failed = 0; skipped = 0 }; environment = $environment
        limitations = @('Only the documented provenance assertions.'); failures = @()
    }
    $plan = @{
        schemaVersion = 1; increment = 'DEV02-A-FIXTURE'; candidateSha = $candidate; reviewedBaseSha = $base
        environment = $environment; review = @{ reviewer = 'fixture reviewer'; rationale = 'Synthetic review decisions' }
        mergeSha = $merge; requiredCiJobs = @('fixture-hosted-job'); workload = @{ purpose = 'fixture' }
        evidence = @(
            @{ id = 'guard'; gateIds = @('G-FIXTURE'); disposition = 'EXECUTE'; rationale = 'Shared guard and toolchain change.'
                suiteId = 'guard'; receiptPath = 'current-guard.json' }
            @{ id = 'business'; gateIds = @('G-FIXTURE'); disposition = 'REUSE_EVIDENCE'; rationale = 'Fixture does not share the changed parser.'
                testedSha = $original; deltaFrom = $original; deltaTo = $candidate; environment = $environment
                receiptPath = 'before.json'; receiptSha256 = $priorHash; archivePath = 'old-archive.bin'; archiveSha256 = $archiveHash }
            @{ id = 'older-provenance'; gateIds = @('G-FIXTURE'); disposition = 'REUSE_EVIDENCE'; rationale = 'Documentation leaves the receipt inputs unchanged.'
                testedSha = $tested; deltaFrom = $tested; deltaTo = $candidate; environment = $environment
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
    Test-Case 'review base does not cover earlier shared harness change' {
        $bad = Copy-TestPlan
        $bad.changes[0].paths = $bad.changes[0].paths | Where-Object path -ne 'tests/SharedFixture.ps1'
        Resolve-FixturePlan $bad
    } 'omits.*tests/SharedFixture.ps1'
    Test-Case 'unknown change category' {
        $bad = Copy-TestPlan
        $bad.changes[0].paths[0].category = 'unknown'
        Resolve-FixturePlan $bad
    } 'Unknown change category'
    Test-Case 'reuse affected by shared harness' {
        $bad = Copy-TestPlan
        $bad.changes[0].paths[0].affectedEvidenceIds = @('business')
        Resolve-FixturePlan $bad
    } 'affects reused evidence'
    Test-Case 'post-test code change requires re-execution' {
        $bad = Copy-TestPlan
        $bad.evidence[2].testedSha = $base
        $bad.evidence[2].deltaFrom = $base
        $bad.changes = @($bad.changes[0], $bad.changes[1])
        $bad.changes[1].paths[0].affectedEvidenceIds += 'older-provenance'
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
