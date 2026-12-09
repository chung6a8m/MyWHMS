#Requires -Version 7.0
[CmdletBinding()]
param([string]$ReportDirectory = (Join-Path ([IO.Path]::GetTempPath()) "whms-cache-test-$([guid]::NewGuid().ToString('N'))"),
    [switch]$ConcurrentReader)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/QualificationCache.ps1')
. (Join-Path $PSScriptRoot 'QualificationPublishFixture.ps1')

function Assert-CacheTest($Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}

function Assert-CacheThrows([scriptblock]$Action, [string]$Contains) {
    try { $null = & $Action }
    catch {
        if ($_.Exception.Message -like "*$Contains*") { return }
        throw
    }
    throw "Expected rejection containing '$Contains'."
}

$oldSource = '4dfd1d1'
$request = @{ Repository = $repository; SourceRef = $oldSource; ToolchainSourceRef = '1af98ab'; Configuration = 'Release' }
if ($ConcurrentReader) {
    $request.ToolchainSourceRef = '922cabf'
    $artifact = Get-VerifiedQualificationPublish $request (Join-Path $ReportDirectory 'cache') (Join-Path $ReportDirectory 'scratch')
    try {
        $target = Join-Path $ReportDirectory 'concurrent-copy'
        $null = Copy-QualifiedPublish $artifact.publishPath $target $artifact.identity.inputs.sourceSha $artifact.identity
        "$($artifact.disposition):$([IO.File]::ReadAllText((Join-Path $target 'MyWHMS.Web.dll')))"
    } finally { $artifact.lease.Dispose() }
    return
}
$identity = Get-QualificationBuildIdentity $request
Assert-CacheTest ($identity.inputs.pins.sdk -ceq '10.0.405' -and $identity.inputs.pins.runtime -ceq '10.0.16') 'Active .NET pins were not selected.'
Assert-CacheTest ($identity.sourceDeclaredPins.sdk -ceq '10.0.404' -and $identity.sourceDeclaredPins.runtime -ceq '10.0.15') 'Original declarations were lost.'
Assert-CacheTest ($identity.inputs.overlay.edits.Count -eq 2) 'Expected exactly the two .NET value edits.'
$request.ToolchainSourceRef = '922cabf'
$docsRevision = Get-QualificationBuildIdentity $request
Assert-CacheTest ($docsRevision.key -ceq $identity.key -and $docsRevision.activeToolchainSourceSha -cne $identity.activeToolchainSourceSha) 'A documentation-only policy revision invalidated the artifact.'
$request.ToolchainSourceRef = '4dfd1d1'
Assert-CacheTest ((Get-QualificationBuildIdentity $request).key -cne $identity.key) 'Changed effective .NET pins did not invalidate the artifact.'
$request.ToolchainSourceRef = '922cabf'
$request.SourceRef = '1af98ab'
Assert-CacheTest ((Get-QualificationBuildIdentity $request).key -cne $identity.key) 'Changed source did not invalidate the artifact.'
foreach ($field in 'platform', 'buildProperties', 'buildDrivers', 'dependencyInputs', 'generatorInputs', 'overlay') {
    $changed = $identity | ConvertTo-Json -Depth 40 | ConvertFrom-Json -AsHashtable
    $changed.inputs[$field] = 'tampered'
    Assert-CacheThrows { Assert-QualificationBuildContext $changed $identity } 'effective input'
}

$root = Initialize-QualificationCache (Join-Path $ReportDirectory 'cache')
$entry = Join-Path $root "entries/$($identity.key)"
$publish = Join-Path $entry 'published'
$null = [IO.Directory]::CreateDirectory($publish)
$payload = Join-Path $publish 'MyWHMS.Web.dll'
[IO.File]::WriteAllText($payload, 'fixture bytes')
$runtime = Join-Path $publish 'MyWHMS.Web.runtimeconfig.json'
@{ runtimeOptions = @{ tfm = 'net10.0'; rollForward = 'Disable'; frameworks = @(
        @{ name = 'Microsoft.NETCore.App'; version = '10.0.16' },
        @{ name = 'Microsoft.AspNetCore.App'; version = '10.0.16' }) } } |
    ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $runtime
$manifest = Join-Path $entry 'publish-provenance.json'
Assert-CacheThrows { Write-PublishProvenance $manifest $identity.inputs.sourceSha $publish $identity } 'observed SDK'
Add-QualificationFixtureBuildObservation $identity $publish
Write-PublishProvenance $manifest $identity.inputs.sourceSha $publish $identity
Assert-CacheThrows { Assert-QualificationCacheEntry $entry $identity } 'entry.json'
@{ schemaVersion = 1; entryId = $identity.key; manifestSha256 = (Get-FileHash -LiteralPath $manifest).Hash } |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $entry 'entry.json')
$null = Assert-QualificationCacheEntry $entry $docsRevision
$marker = Join-Path $entry 'entry.json'
$completion = Get-Content -LiteralPath $marker -Raw
$mismatch = $completion | ConvertFrom-Json -AsHashtable
$mismatch.manifestSha256 = '0' * 64
$mismatch | ConvertTo-Json | Set-Content -LiteralPath $marker
Assert-CacheThrows { Assert-QualificationCacheEntry $entry $identity } 'manifest fingerprint mismatch'
Set-Content -LiteralPath $marker -Value $completion -NoNewline
Assert-CacheThrows { Copy-QualifiedPublish $publish (Join-Path $ReportDirectory 'no-context') $identity.inputs.sourceSha } 'expected effective context'
$different = $identity | ConvertTo-Json -Depth 40 | ConvertFrom-Json -AsHashtable
$different.inputs.platform = @{ os = 'test' }
$different.key = Get-QualificationValueHash $different.inputs
Assert-CacheThrows { Copy-QualifiedPublish $publish (Join-Path $ReportDirectory 'wrong-context') $identity.inputs.sourceSha $different } 'effective input'

$first = Join-Path $ReportDirectory 'copy1'
$second = Join-Path $ReportDirectory 'copy2'
$a = Open-QualificationCacheLock $root $identity.key
$b = Open-QualificationCacheLock $root $identity.key
try {
    $null = Copy-QualifiedPublish $publish $first $identity.inputs.sourceSha $identity
    $null = Copy-QualifiedPublish $publish $second $identity.inputs.sourceSha $docsRevision
    [IO.File]::WriteAllText((Join-Path $first 'MyWHMS.Web.dll'), 'copy mutation')
    Assert-CacheTest ([IO.File]::ReadAllText((Join-Path $second 'MyWHMS.Web.dll')) -ceq 'fixture bytes') 'One copy changed another.'
    Assert-CacheThrows { Open-QualificationCacheLock $root $identity.key -Exclusive -TimeoutSeconds 0 } 'leased'
    $null = Assert-QualificationCacheEntry $entry $identity
} finally {
    $b.Dispose()
    $a.Dispose()
}
$exclusive = Open-QualificationCacheLock $root $identity.key -Exclusive -TimeoutSeconds 0
$exclusive.Dispose()

[IO.File]::WriteAllText($payload, 'mutated output')
Assert-CacheThrows { Assert-QualificationCacheEntry $entry $identity } 'fingerprint mismatch'
[IO.File]::Delete($payload)
Assert-CacheThrows { Assert-QualificationCacheEntry $entry $identity } 'fingerprint mismatch'
[IO.File]::WriteAllText($payload, 'fixture bytes')
$added = Join-Path $publish 'added.txt'
[IO.File]::WriteAllText($added, 'unexpected')
Assert-CacheThrows { Assert-QualificationCacheEntry $entry $identity } 'fingerprint mismatch'
[IO.File]::Delete($added)
$external = Join-Path $ReportDirectory 'external.bin'
[IO.File]::WriteAllText($external, 'fixture bytes')
[IO.File]::Delete($payload)
$null = New-Item -ItemType HardLink -Path $payload -Target $external
Assert-CacheThrows { Assert-QualificationCacheEntry $entry $identity } 'linked file'
[IO.File]::Delete($payload)
[IO.File]::WriteAllText($payload, 'fixture bytes')
$null = Assert-QualificationCacheEntry $entry $identity

$request.SourceRef = $oldSource
$scratch = Join-Path $ReportDirectory 'scratch'
$interrupted = Join-Path $root "staging/$($identity.key)-$([guid]::NewGuid().ToString('N'))"
$null = [IO.Directory]::CreateDirectory((Join-Path $interrupted 'published'))
[IO.File]::WriteAllText((Join-Path $interrupted 'published/MyWHMS.Web.dll'), 'unfinished output')
$acquired = Get-VerifiedQualificationPublish $request $root $scratch
try {
    Assert-CacheTest ($acquired.disposition -ceq 'HIT' -and $acquired.manifestSha256 -ceq (Get-FileHash -LiteralPath $manifest).Hash) 'The same historical source with a docs-only active pin revision did not hit.'
    $start = [Diagnostics.ProcessStartInfo]::new((Get-Process -Id $PID).Path)
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($argument in '-NoProfile', '-File', $PSCommandPath, '-ReportDirectory', $ReportDirectory, '-ConcurrentReader') {
        $start.ArgumentList.Add($argument)
    }
    $reader = [Diagnostics.Process]::Start($start)
    try {
        $stdout = $reader.StandardOutput.ReadToEndAsync()
        $stderr = $reader.StandardError.ReadToEndAsync()
        if (!$reader.WaitForExit(20000)) {
            $reader.Kill($true)
            throw 'Concurrent reader did not complete while the first process held its lease.'
        }
        Assert-CacheTest ($reader.ExitCode -eq 0) "Concurrent reader failed: $($stderr.GetAwaiter().GetResult())"
        Assert-CacheTest ($stdout.GetAwaiter().GetResult().Trim() -ceq 'HIT:fixture bytes') 'Concurrent reader saw incomplete or mutated output.'
    } finally { $reader.Dispose() }
    Assert-CacheTest ([IO.Directory]::Exists($interrupted)) 'A cache hit removed an interrupted stage owned by another writer.'
} finally { $acquired.lease.Dispose() }

# Exercise failure publication without performing an expensive app build in a guard fixture.
$savedDriver = $script:QualificationCacheDriver
$script:QualificationCacheDriver = Join-Path $ReportDirectory 'Fail-BuildFixture.ps1'
@'
param([switch]$Qualification, [string]$BaselineRef, [string]$ToolchainSourceRef, [string]$ScratchRoot,
    [string]$ReportDirectory, [switch]$RecordPhaseTimings)
$null = [IO.Directory]::CreateDirectory((Join-Path $ReportDirectory 'published'))
[IO.File]::WriteAllText((Join-Path $ReportDirectory 'published/partial.bin'), 'interrupted build fixture')
throw 'fixture interrupted before manifest publication'
'@ | Set-Content -LiteralPath $script:QualificationCacheDriver
$failedRoot = Join-Path $ReportDirectory 'failed-cache'
try {
    Assert-CacheThrows { Get-VerifiedQualificationPublish $request $failedRoot $scratch } 'fixture interrupted before manifest publication'
    Assert-CacheTest (!(Test-Path -LiteralPath (Join-Path $failedRoot "entries/$($identity.key)"))) 'A failed write exposed a completed entry.'
    Assert-CacheTest (@(Get-ChildItem -LiteralPath (Join-Path $failedRoot 'staging') -Directory).Count -eq 1) 'The interrupted stage was not inventoried.'
    Assert-CacheTest (@(Get-ChildItem -LiteralPath (Join-Path $failedRoot 'diagnostics') -Recurse -Filter 'failure.log').Count -eq 1) 'Failure diagnostics were not retained.'
    $failedLease = Open-QualificationCacheLock $failedRoot $identity.key -Exclusive -TimeoutSeconds 0
    $failedLease.Dispose()
} finally { $script:QualificationCacheDriver = $savedDriver }

Write-Host "Qualification cache guard regression passed. Fixtures retained at $ReportDirectory."
