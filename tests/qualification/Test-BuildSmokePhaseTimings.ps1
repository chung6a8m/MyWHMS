#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$driver = Join-Path $repository 'scripts/build/Invoke-BuildSmoke.ps1'
$head = git -C $repository rev-parse --verify HEAD
if ($LASTEXITCODE -ne 0) { throw 'Could not resolve HEAD for the build smoke timing fixture.' }

$fixture = [IO.Directory]::CreateTempSubdirectory('mywhms-build-timing-')
$original = @{ PATH = $env:PATH; TEMP = $env:TEMP; TMP = $env:TMP }
foreach ($name in 'NPM_CONFIG_USERCONFIG', 'NPM_CONFIG_GLOBALCONFIG', 'NODE_ENV') {
    $original[$name] = [Environment]::GetEnvironmentVariable($name)
}
try {
    # Use an application on PATH so the driver's exact executable selection is exercised.
    $pinFailure = Join-Path $fixture.FullName $(if ($IsWindows) { 'dotnet.cmd' } else { 'dotnet' })
    if ($IsWindows) { [IO.File]::WriteAllText($pinFailure, "@echo off`r`necho 0.0.0`r`n") }
    else {
        [IO.File]::WriteAllText($pinFailure, "#!/bin/sh`nprintf '0.0.0\n'`n")
        chmod +x $pinFailure
        if ($LASTEXITCODE) { throw 'Could not make the dotnet timing fixture executable.' }
    }
    $env:PATH = "$($fixture.FullName)$([IO.Path]::PathSeparator)$($original.PATH)"
    $env:TEMP = Join-Path $fixture.FullName ('prior-temp-' + ('a' * 80))
    $env:TMP = Join-Path $fixture.FullName ('prior-tmp-' + ('b' * 80))
    $priorTemp = $env:TEMP
    $priorTmp = $env:TMP
    Remove-Item -LiteralPath Env:NPM_CONFIG_USERCONFIG -ErrorAction SilentlyContinue
    $env:NPM_CONFIG_GLOBALCONFIG = Join-Path $fixture.FullName 'fixture-global.npmrc'
    $priorGlobalNpm = $env:NPM_CONFIG_GLOBALCONFIG
    $env:NODE_ENV = 'production'
    $scratch = Join-Path $fixture.FullName 's'
    $timed = Join-Path $fixture.FullName 'timed'
    $untimed = Join-Path $fixture.FullName 'untimed'
    foreach ($entry in @(@{ ReportDirectory = $timed; RecordPhaseTimings = $true }, @{ ReportDirectory = $untimed })) {
        $failure = try {
            & $driver -Qualification -BaselineRef $head -ScratchRoot $scratch @entry
            $null
        } catch { $_ }
        if ($failure.Exception.Message -notmatch '^Use exact SDK ') {
            throw "The original SDK pin failure did not propagate: $failure"
        }
        if ($env:TEMP -cne $priorTemp -or $env:TMP -cne $priorTmp -or (Get-ChildItem -LiteralPath $scratch -Force)) {
            throw 'The failed build did not restore process TEMP/TMP or clean its owned scratch child.'
        }
        if ((Test-Path -LiteralPath Env:NPM_CONFIG_USERCONFIG) -or
            $env:NPM_CONFIG_GLOBALCONFIG -cne $priorGlobalNpm -or $env:NODE_ENV -cne 'production') {
            throw 'The failed build did not restore exact frontend environment presence and values.'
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
    $failure = try { & $driver -Qualification -BaselineRef $head -ReportDirectory $timed -ScratchRoot $scratch -RecordPhaseTimings } catch { $_ }
    if ($failure.Exception.Message -cne 'Choose a new report directory for build phase timings.' -or
        (Get-FileHash -LiteralPath $timingsFile).Hash -cne $timingsHash) {
        throw 'A retry attempted to overwrite the existing failed build timing receipt.'
    }
    if (Test-Path -LiteralPath (Join-Path $untimed 'build-phases.json')) { throw 'Untimed builds unexpectedly wrote a timing receipt.' }
    'Build smoke timing regression passed.'
} finally {
    foreach ($name in $original.Keys) {
        if ($null -eq $original[$name]) {
            Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue
        } else {
            [Environment]::SetEnvironmentVariable($name, $original[$name])
        }
    }
    $fixture.Delete($true)
}
