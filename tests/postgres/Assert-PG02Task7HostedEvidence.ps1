[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReportDirectory,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string]$ExpectedSourceSha
)

$ErrorActionPreference = 'Stop'
# Interim Task 7 hosted diagnostic only. Never rewrite original JSON/JSONL or body bytes.
function Require([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}
function Read-Receipt([string]$Relative) {
    Get-Content -LiteralPath (Join-Path $ReportDirectory $Relative) -Raw | ConvertFrom-Json -AsHashtable -Depth 100
}
function Hash-File([string]$Path) {
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}
function Same-Vector($Expected, $Actual) {
    return (@($Expected).Count -eq @($Actual).Count -and
        @($Actual | Sort-Object -CaseSensitive -Unique).Count -eq @($Actual).Count -and
        !(Compare-Object @($Expected | Sort-Object -CaseSensitive) @($Actual | Sort-Object -CaseSensitive) -CaseSensitive))
}

$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$head = git -C $repo rev-parse HEAD
Require ($LASTEXITCODE -eq 0 -and $head -ceq $ExpectedSourceSha) 'Unexpected checked-out source.'
$adapter = Read-Receipt 'postgres-smoke.json'
$fixture = Read-Receipt 'fixture.json'
$service = Get-Content -LiteralPath (Join-Path $ReportDirectory '../service-identity.json') -Raw | ConvertFrom-Json -AsHashtable
Require ($service.sourceSha -ceq $head -and $service.health -ceq 'healthy') 'Service identity mismatch.'
foreach ($receipt in @($adapter, $fixture)) {
    Require ($receipt.status -ceq 'FOCUSED_PASS' -and $receipt.stage -ceq 'PG02' -and $receipt.checkSet -ceq 'Http' -and
        $receipt.buildProfile -ceq 'Default' -and $receipt.artifactSourceSha -ceq $head -and $receipt.fixtureSourceSha -ceq $head -and
        $receipt.qualificationEligible -eq $false -and $receipt.compositeQualificationEligible -eq $false) 'Incorrect focused receipt or eligibility.'
    Require ($receipt.hosted.'PG02-12' -ceq 'PENDING' -and $receipt.hosted.'PG02-13' -ceq 'PENDING' -and
        $receipt.hosted.'PG02-14' -ceq 'PENDING_COMPOSITE') 'Full or composite obligations must remain pending.'
}
Require ($adapter.compileExit -eq 0 -and $adapter.fixtureExit -eq 0 -and $adapter.errors.Count -eq 0 -and
    $adapter.scratchCleanup -ceq 'REMOVED' -and $adapter.partialLogHashes.Count -eq 0) 'Adapter compilation, execution, or cleanup incomplete.'
Require ($fixture.executionEnvironment -ceq 'HOSTED' -and $fixture.executionIdentity.runId -ceq $env:GITHUB_RUN_ID -and
    $fixture.executionIdentity.runAttempt -ceq $env:GITHUB_RUN_ATTEMPT -and $fixture.executionIdentity.sourceSha -ceq $env:GITHUB_SHA -and
    $fixture.executionIdentity.repository -ceq $env:GITHUB_REPOSITORY -and $fixture.executionIdentity.workflow -ceq $env:GITHUB_WORKFLOW -and
    $fixture.executionIdentity.job -ceq $env:GITHUB_JOB) 'Hosted execution identity mismatch.'
Require ($adapter.fixtureReceiptSha256 -ceq (Hash-File (Join-Path $ReportDirectory 'fixture.json')) -and
    $adapter.currentArtifact.assemblySha256 -ceq $fixture.facts.artifacts.'MyWHMS.Web.dll' -and
    $adapter.fixtureAssemblySha256 -ceq $fixture.facts.artifacts.'PostgresFixture.dll') 'Artifact/receipt digest mismatch.'
Require ($null -eq $fixture.primaryFailure -and $fixture.cleanupFailures.Count -eq 0 -and
    $fixture.completenessErrors.Count -eq 0 -and $fixture.undrainedLogs.Count -eq 0) 'Fixture failure or incomplete cleanup.'

$assertions = @($fixture.assertions | ForEach-Object { "$($_.case)/$($_.id)" })
Require ($fixture.requiredVector.Count -eq 128 -and $fixture.outstandingFull.Count -eq 463 -and
    (Same-Vector $fixture.requiredVector $fixture.checkedVector) -and (Same-Vector $fixture.requiredVector $assertions) -and
    (Same-Vector $fixture.checkedVector $adapter.checkedVector) -and (Same-Vector $fixture.outstandingFull $adapter.outstandingFull) -and
    @($fixture.assertions | Where-Object { $_.passed -ne $true }).Count -eq 0 -and
    $assertions -ccontains 'PG02-14/closed-required-ledger') 'Task 7 parent vector or remediation guard incomplete.'

$inputPaths = @(Get-ChildItem -LiteralPath (Join-Path $repo 'tests/postgres') -File | Where-Object Extension -In '.cs', '.csproj' |
    ForEach-Object { "tests/postgres/$($_.Name)" })
Require (Same-Vector $inputPaths @($adapter.fixtureInputs | ForEach-Object { $_.path })) 'Fixture source input inventory mismatch.'
foreach ($inputFile in $adapter.fixtureInputs) {
    Require ($inputFile.sha256 -ceq (Hash-File (Join-Path $repo $inputFile.path))) 'Fixture input digest mismatch.'
}
Require ($adapter.adapterSha256 -ceq (Hash-File (Join-Path $repo 'scripts/build/Invoke-PostgresSmoke.ps1'))) 'Adapter source digest mismatch.'

$ledger = Read-Receipt 'http-child-ledger.json'
$summary = Read-Receipt 'http-child-summary.json'
$ledgerHash = Hash-File (Join-Path $ReportDirectory 'http-child-ledger.json')
$obsPath = Join-Path $ReportDirectory 'http-child-observations.jsonl'
$observationsHash = Hash-File $obsPath
$observations = @(Get-Content -LiteralPath $obsPath | ForEach-Object { ConvertFrom-Json -InputObject $_ -AsHashtable -Depth 100 })
$required = @(foreach ($child in $ledger.children) {
    foreach ($step in $child.observations) { "$($child.group)/$($child.id)::$step" }
})
$actual = @($observations | ForEach-Object { "$($_.group)/$($_.child)::$($_.step)" })
Require ($ledger.fixtureSourceSha -ceq $head -and $ledger.children.Count -eq 301 -and $required.Count -eq 1546 -and
    $summary.ledgerHash -ceq $ledgerHash -and $fixture.facts.httpChildLedger.sha256 -ceq $ledgerHash -and
    $summary.observationsSha256 -ceq $observationsHash -and $summary.checkedObservations -eq 1546 -and
    (Same-Vector $required $actual) -and @($observations | Where-Object { $_.passed -ne $true }).Count -eq 0) 'Closed HTTP child ledger mismatch.'

$bodyIndex = Read-Receipt 'http-business-index.json'
Require ($bodyIndex.schema -ceq 'pg02-business-entity-bytes-v1' -and $bodyIndex.originalEntityBytes -eq $true -and
    $bodyIndex.authBodiesRetained -eq $false -and $bodyIndex.credentialsOrCookieHashesRetained -eq $false -and
    $bodyIndex.responses.Count -gt 0) 'HTTP body index is missing or not a safe original-body index.'
$bodyFiles = @(Get-ChildItem -LiteralPath (Join-Path $ReportDirectory 'http-business') -File -Recurse |
    ForEach-Object { [IO.Path]::GetRelativePath($ReportDirectory, $_.FullName).Replace('\', '/') })
Require (Same-Vector @($bodyIndex.responses | ForEach-Object { $_.path }) $bodyFiles) 'Original HTTP body inventory mismatch.'
foreach ($body in $bodyIndex.responses) {
    Require ($body.path -cmatch '^http-business/[0-9]{6}\.(json|js|xlsx|body)$') 'Unexpected HTTP body path.'
    $path = Join-Path $ReportDirectory $body.path
    Require ((Get-Item -LiteralPath $path).Length -eq $body.byteCount -and (Hash-File $path) -ceq $body.sha256) 'Original HTTP body length/digest mismatch.'
}

# Hash the original retained inputs without projecting numerical values through another serializer.
[ordered]@{
    schema = 'pg02-task7-hosted-focused-reconciliation-v1'; status = 'FOCUSED_PASS'; stage = 'PG02'; checkSet = 'Http'
    qualificationEligible = $false; compositeQualificationEligible = $false
    sourceSha = $head; githubSha = $env:GITHUB_SHA; runId = $env:GITHUB_RUN_ID; runAttempt = $env:GITHUB_RUN_ATTEMPT
    parentAssertions = $assertions.Count; children = $ledger.children.Count; observations = $actual.Count
    outstandingFull = $fixture.outstandingFull.Count; fixtureInputCount = $inputPaths.Count; originalHttpBodies = $bodyFiles.Count
    fixtureReceiptSha256 = $adapter.fixtureReceiptSha256
    adapterReceiptSha256 = Hash-File (Join-Path $ReportDirectory 'postgres-smoke.json')
    httpChildLedgerSha256 = $ledgerHash; httpChildObservationsSha256 = $observationsHash
    httpBusinessIndexSha256 = Hash-File (Join-Path $ReportDirectory 'http-business-index.json')
} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'pg02-task7-hosted-reconciliation.json') -Encoding utf8
Write-Host 'PG02/Http hosted focused evidence reconciled: 128 parents, 301 children, 1546 observations. Full and composite gates remain pending.'
