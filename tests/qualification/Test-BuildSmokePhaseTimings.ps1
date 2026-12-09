#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$driver = Join-Path $repository 'scripts/build/Invoke-BuildSmoke.ps1'
$head = git -C $repository rev-parse --verify HEAD
if ($LASTEXITCODE -ne 0) { throw 'Could not resolve HEAD for the build smoke timing fixture.' }

# This fails after the source export and before restore or compilation.
function dotnet { '0.0.0' }

$fixture = [IO.Directory]::CreateTempSubdirectory('mywhms-build-timing-')
try {
    $timed = Join-Path $fixture.FullName 'timed'
    $untimed = Join-Path $fixture.FullName 'untimed'
    foreach ($entry in @(@{ ReportDirectory = $timed; RecordPhaseTimings = $true }, @{ ReportDirectory = $untimed })) {
        $failure = try {
            & $driver -Qualification -BaselineRef $head @entry
            $null
        } catch { $_ }
        if ($failure.Exception.Message -notmatch '^Use exact SDK ') {
            throw "The original SDK pin failure did not propagate: $failure"
        }
    }

    $timingsFile = Join-Path $timed 'build-phases.json'
    if (!(Test-Path -LiteralPath $timingsFile -PathType Leaf)) { throw 'Opt-in did not retain build phase timings.' }
    $timings = Get-Content -LiteralPath $timingsFile -Raw | ConvertFrom-Json -AsHashtable
    if ($timings.schemaVersion -ne 1 -or $timings.head -cne $head -or $timings.status -cne 'FAIL' -or
        ($timings.phases.name -join ',') -cne 'source-export,toolchain-check,scratch-cleanup' -or
        ($timings.phases.status -join ',') -cne 'PASS,FAIL,PASS' -or
        ($timings.phases | Where-Object { !$_.startedUtc -or !$_.endedUtc -or $_.elapsedMilliseconds -lt 0 })) {
        throw 'The timing receipt did not preserve the failed, completed and unexecuted phase boundaries.'
    }
    if ($timings.scratchBeforeCleanup.logicalBytes -le 0 -or $timings.scratchAfterCleanup.logicalBytes -ne 0) {
        throw 'Build scratch measurements did not distinguish retained source before and after cleanup.'
    }
    $timingsHash = (Get-FileHash -LiteralPath $timingsFile).Hash
    $failure = try { & $driver -Qualification -BaselineRef $head -ReportDirectory $timed -RecordPhaseTimings } catch { $_ }
    if ($failure.Exception.Message -cne 'Choose a new report directory for build phase timings.' -or
        (Get-FileHash -LiteralPath $timingsFile).Hash -cne $timingsHash) {
        throw 'A retry attempted to overwrite the existing failed build timing receipt.'
    }
    if (Test-Path -LiteralPath (Join-Path $untimed 'build-phases.json')) { throw 'Untimed builds unexpectedly wrote a timing receipt.' }
    'Build smoke timing regression passed.'
} finally {
    $fixture.Delete($true)
}
