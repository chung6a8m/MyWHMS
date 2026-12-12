#Requires -Version 7.0
param([Parameter(Mandatory)][string]$ReportDirectory)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$report = [IO.Path]::GetFullPath($ReportDirectory)
$null = New-Item -ItemType Directory -Path $report
$gitFixture = Join-Path $report 'source'
$app = Join-Path $report 'runtime/published'
$null = New-Item -ItemType Directory -Path "$gitFixture/tests/session", "$gitFixture/scripts/build", $app
Copy-Item -LiteralPath "$root/tests/session/Invoke-SessionHttp.ps1" -Destination "$gitFixture/tests/session/"
foreach ($file in 'scripts/build/QualificationProvenance.ps1', 'scripts/build/BuildProfiles.ps1', 'scripts/build/AcceptancePublish.ps1', 'scripts/build/ToolchainPins.ps1',
    'global.json', 'src/MyWHMS.Web/MyWHMS.Web.csproj') {
    $destination = Join-Path $gitFixture $file
    $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $destination))
    Copy-Item -LiteralPath (Join-Path $root $file) -Destination $destination
}
. "$gitFixture/scripts/build/QualificationProvenance.ps1"
. "$gitFixture/scripts/build/ToolchainPins.ps1"
. "$root/tests/qualification/QualificationProvenanceFixture.ps1"
. "$root/tests/qualification/QualificationPublishFixture.ps1"

function Invoke-Git([string[]]$Arguments) {
    & git -C $gitFixture @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Fixture git exited $LASTEXITCODE." }
}

Invoke-Git @('init', '--quiet')
Invoke-Git @('add', '.')
Invoke-Git @('-c', 'user.name=Session Fixture', '-c', 'user.email=fixture@example.test',
    '-c', 'commit.gpgsign=false', 'commit', '--quiet', '-m', 'Pin qualification inputs')
$head = Invoke-Git @('rev-parse', 'HEAD')
$manifest = Join-Path (Split-Path -Parent $app) 'publish-provenance.json'
$runtimeFile = Join-Path $app 'MyWHMS.Web.dll'
Set-Content -LiteralPath $runtimeFile -Value 'Synthetic runtime A'
$pins = Get-WhmsToolchainPins $gitFixture
Write-TestQualificationRuntimeConfig $app $pins
$context = New-TestQualificationContext $head $pins

function Assert-RejectedBeforeSql([string]$Case, [string]$ExpectedError,
    [string]$ExpectedHead = $head, [switch]$Baseline, $ExpectedContext = $context) {
    $caseReport = Join-Path $report $Case
    $caught = $false
    try {
        & "$gitFixture/tests/session/Invoke-SessionHttp.ps1" -ApplicationDirectory $app `
            -ReportDirectory $caseReport -ExpectedHead $ExpectedHead -Baseline:$Baseline -ExpectedBuildContext $ExpectedContext
    } catch {
        $caught = $true
    }
    $receiptPath = Join-Path $caseReport 'session-qualification.json'
    if (!$caught -or !(Test-Path -LiteralPath $receiptPath)) {
        throw "$Case did not retain a failure receipt."
    }
    $receipt = Get-Content -LiteralPath $receiptPath -Raw | ConvertFrom-Json
    if ($receipt.status -cne 'failed' -or $receipt.stage -cne 'provenance' -or
        $receipt.sqlStarted -cne $false -or $receipt.error -notlike "*$ExpectedError*") {
        throw "$Case did not reject the expected input before SQL setup."
    }
    "PASS $Case"
}

Assert-RejectedBeforeSql 'missing-manifest' 'manifest is missing'
Write-PublishProvenance $manifest ('0' * 40) $app
Assert-RejectedBeforeSql 'stale-manifest' 'Publish provenance HEAD mismatch'
[IO.File]::Delete($manifest)
Write-PublishProvenance $manifest $head $app
Assert-RejectedBeforeSql 'legacy-runtime' 'version-1 historical publish cannot satisfy'
[IO.File]::Delete($manifest)
Add-QualificationFixtureBuildObservation $context $app
Write-PublishProvenance $manifest $head $app $context
Assert-RejectedBeforeSql 'wrong-effective-inputs' 'effective inputs differ' -ExpectedContext (New-TestQualificationContext $head $pins 'different-build-input')
Assert-RejectedBeforeSql 'baseline-uses-pinned-base' 'Publish provenance HEAD mismatch' -Baseline
Assert-RejectedBeforeSql 'stale-checkout' 'Qualification HEAD changed' ('0' * 40)
Assert-RejectedBeforeSql 'malformed-fixture-sha' 'full lowercase commit SHA' 'invalid'

Set-Content -LiteralPath $runtimeFile -Value 'Synthetic runtime B'
Assert-RejectedBeforeSql 'mixed-runtime-file' 'Publish fingerprint mismatch'
Set-Content -LiteralPath $runtimeFile -Value 'Synthetic runtime A'
Set-Content -LiteralPath "$app/untracked-runtime.js" -Value 'Extra runtime file'
Assert-RejectedBeforeSql 'extra-runtime-file' 'Publish fingerprint mismatch'
[IO.File]::Delete("$app/untracked-runtime.js")

Set-Content -LiteralPath "$gitFixture/tests/session/dirty.txt" -Value 'Uncommitted fixture input'
Assert-RejectedBeforeSql 'dirty-fixture-input' 'Qualification inputs differ'
