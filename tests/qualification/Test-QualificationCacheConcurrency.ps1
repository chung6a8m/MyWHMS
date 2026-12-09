#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateRange(1, 100)][int]$Repetitions = 10,
    [ValidateSet('A', 'B', 'D', 'E')][string[]]$Cases = @('A', 'B', 'D', 'E'),
    [ValidateSet('A', 'B')][string]$Worker,
    [ValidateSet('A', 'B', 'D', 'E')][string]$Case
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/QualificationCache.ps1')
. (Join-Path $PSScriptRoot 'QualificationPublishFixture.ps1')
$request = @{ Repository = $repository; SourceRef = '4dfd1d1'; ToolchainSourceRef = '922cabf'; Configuration = 'Release' }
$identity = Get-QualificationBuildIdentity $request
$head = git -C $repository rev-parse HEAD

function Signal([string]$Name) { [IO.File]::WriteAllText((Join-Path $run "$Name.signal"), '') }
function Test-Signal([string]$Name) { [IO.File]::Exists((Join-Path $run "$Name.signal")) }

function Wait-Condition([scriptblock]$Condition, [string]$Description) {
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    while (!(& $Condition)) {
        if ($deadline.Elapsed.TotalSeconds -ge 25) { throw "Fixture deadline expired waiting for $Description." }
        Microsoft.PowerShell.Utility\Start-Sleep -Milliseconds 20
    }
}

function Write-Event([string]$Name, [string]$Detail) {
    $event = @{ event = $Name; detail = $Detail; pid = $PID; utc = [DateTime]::UtcNow.ToString('o') }
    [IO.File]::AppendAllText((Join-Path $run "$Worker.events.jsonl"), (($event | ConvertTo-Json -Compress) + [Environment]::NewLine))
}

if ($Worker) {
    $run = $ReportDirectory
    $entry = Join-Path $run "cache/entries/$($identity.key)"
    $actualOpen = ${function:Open-QualificationCacheLock}
    $script:firstShared = $true
    # Observe actual leases. In case A hold B's first cold read until A tries to become the writer.
    function Open-QualificationCacheLock($CacheRoot, $Key, [switch]$Exclusive, [int]$TimeoutSeconds = 1800) {
        $mode = if ($Exclusive) { 'exclusive' } else { 'shared' }
        if ($script:firstShared -and $Case -ceq 'A' -and $Worker -ceq 'A') {
            Wait-Condition { Test-Signal 'B-reader-held' } 'B to hold its first shared lease'
        }
        Write-Event 'lease-attempt' $mode
        try { $handle = & $actualOpen $CacheRoot $Key -Exclusive:$Exclusive -TimeoutSeconds $TimeoutSeconds }
        catch { Write-Event 'lease-rejected' "$mode $($_.Exception.Message)"; throw }
        Write-Event 'lease-acquired' $mode
        $lease = [pscustomobject]@{ Handle = $handle; Mode = $mode }
        $lease | Add-Member -MemberType ScriptMethod -Name Dispose -Value {
            $this.Handle.Dispose()
            Write-Event 'lease-released' $this.Mode
        }
        if (!$Exclusive -and $script:firstShared) {
            $script:firstShared = $false
            if ($Case -ceq 'A' -and $Worker -ceq 'B') {
                Signal 'B-reader-held'
                try { Wait-Condition { Test-Signal 'release-first-read' } 'release of B first read' }
                catch { $lease.Dispose(); throw }
            }
        }
        $lease
    }

    function Start-Sleep([int]$Milliseconds) {
        if (!$script:waitElapsed) { $script:waitElapsed = [Diagnostics.Stopwatch]::StartNew() }
        Write-Event 'contention-wait' "$Milliseconds ms"
        Signal "$Worker-waiting"
        Microsoft.PowerShell.Utility\Start-Sleep -Milliseconds $Milliseconds
    }

    $script:QualificationCacheDriver = {
        param([switch]$Qualification, [string]$BaselineRef, [string]$ToolchainSourceRef,
            [string]$ScratchRoot, [string]$ReportDirectory, [switch]$RecordPhaseTimings)
        $publish = Join-Path $ReportDirectory 'published'
        $null = [IO.Directory]::CreateDirectory($publish)
        $counter = [IO.File]::Open((Join-Path $run "preparation-$Worker-$([guid]::NewGuid().ToString('N')).json"),
            [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
        try {
            $data = @{ worker = $Worker; pid = $PID; key = $identity.key; source = $BaselineRef; toolchain = $ToolchainSourceRef }
            $counter.Write([Text.Encoding]::UTF8.GetBytes(($data | ConvertTo-Json)))
        } finally { $counter.Dispose() }
        Write-Event 'preparation-started' $ReportDirectory
        [IO.File]::WriteAllText((Join-Path $publish 'MyWHMS.Web.dll'), 'synthetic qualified payload')
        if ($Worker -ceq 'A' -and $Case -cne 'A') {
            Signal 'writer-building'
            Wait-Condition { Test-Signal 'release-writer' } 'release of the active writer'
            if ($Case -ceq 'D') {
                if ([IO.Directory]::Exists($entry)) { throw 'Completed entry appeared ahead of atomic publication.' }
                Write-Event 'injected-build-failure' 'completed entry absent'
                throw 'Injected writer failure before atomic publication.'
            }
        }
        @{ runtimeOptions = @{ tfm = 'net10.0'; rollForward = 'Disable'; frameworks = @(
            @{ name = 'Microsoft.NETCore.App'; version = '10.0.16' },
            @{ name = 'Microsoft.AspNetCore.App'; version = '10.0.16' }) } } |
            ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $publish 'MyWHMS.Web.runtimeconfig.json')
        Add-QualificationFixtureBuildObservation $identity $publish
        Write-PublishProvenance (Join-Path $ReportDirectory 'publish-provenance.json') $BaselineRef $publish $identity
        Write-Event 'preparation-finished' $ReportDirectory
    }

    $result = [ordered]@{ pid = $PID; key = $identity.key; testedSha = $head; startUtc = [DateTime]::UtcNow.ToString('o')
        disposition = $null; manifestSha256 = $null; copyInventory = $null; error = $null }
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    $exitCode = 0
    try {
        Signal "$Worker-ready"
        Wait-Condition { Test-Signal "start-$Worker" } "start of worker $Worker"
        $budget = if ($Case -ceq 'E' -and $Worker -ceq 'B') { @{ ContentionTimeoutSeconds = 1 } } else { @{} }
        $artifact = Get-VerifiedQualificationPublish $request (Join-Path $run 'cache') (Join-Path $run "$Worker-scratch") @budget
        try {
            $result.disposition = $artifact.disposition
            $result.manifestSha256 = $artifact.manifestSha256
            $copy = Join-Path $run "$Worker-copy"
            $null = Copy-QualifiedPublish $artifact.publishPath $copy $artifact.identity.inputs.sourceSha $artifact.identity
            $result.copyInventory = @(Get-ChildItem -File -LiteralPath $copy | ForEach-Object {
                @{ name = $_.Name; sha256 = (Get-FileHash -LiteralPath $_.FullName).Hash }
            })
            Signal "$Worker-copied"
            Wait-Condition { Test-Signal 'release-copies' } 'release of checked copies'
        } finally { $artifact.lease.Dispose() }
    } catch {
        $result.error = $_.Exception.Message
        [Console]::Error.WriteLine(($_ | Out-String))
        $exitCode = 1
    } finally {
        $result.endUtc = [DateTime]::UtcNow.ToString('o')
        $result.elapsedMilliseconds = $elapsed.ElapsedMilliseconds
        if ($script:waitElapsed) { $result.millisecondsSinceFirstWait = $script:waitElapsed.ElapsedMilliseconds }
        $result | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $run "$Worker.result.json")
    }
    exit $exitCode
}

function Start-Worker([string]$Role) {
    $start = [Diagnostics.ProcessStartInfo]::new((Get-Process -Id $PID).Path)
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($argument in '-NoProfile', '-File', $PSCommandPath, '-ReportDirectory', $run, '-Case', $Case, '-Worker', $Role) {
        $start.ArgumentList.Add($argument)
    }
    $process = [Diagnostics.Process]::Start($start)
    @{ process = $process; stdout = $process.StandardOutput.ReadToEndAsync(); stderr = $process.StandardError.ReadToEndAsync() }
}

function Get-FixtureInventory {
    @(Get-ChildItem -LiteralPath $run -Recurse -Force | ForEach-Object {
        @{ path = [IO.Path]::GetRelativePath($run, $_.FullName); directory = $_.PSIsContainer
            bytes = if (!$_.PSIsContainer) { $_.Length } }
    })
}

function Assert-Fixture($Condition, [string]$Message) { if (!$Condition) { throw $Message } }

$null = New-Item -ItemType Directory -Path $ReportDirectory
foreach ($Case in $Cases) {
    $count = if ($Case -cin 'A', 'B') { $Repetitions } else { 1 }
    for ($repetition = 1; $repetition -le $count; $repetition++) {
        $run = (New-Item -ItemType Directory -Path (Join-Path $ReportDirectory "$Case-$repetition")).FullName
        $cache = Initialize-QualificationCache (Join-Path $run 'cache')
        $entry = Join-Path $cache "entries/$($identity.key)"
        $inventoryBefore = Get-FixtureInventory
        $children = [ordered]@{}
        $results = [ordered]@{}
        $expected = switch ($Case) {
            'D' { @{ A = 1; B = 0; preparations = 2; completed = 1; retainedStages = 1 } }
            'E' { @{ A = 0; B = 1; preparations = 1; completed = 1; retainedStages = 0 } }
            default { @{ A = 0; B = 0; preparations = 1; completed = 1; retainedStages = 0 } }
        }
        $startUtc = [DateTime]::UtcNow.ToString('o')
        $timer = [Diagnostics.Stopwatch]::StartNew()
        $coordinatorError = $null
        $receipt = [ordered]@{ caseId = $Case; repetition = $repetition; testedSha = $head; key = $identity.key
            expected = $expected; status = 'FAIL'; inventoryBefore = $inventoryBefore; isolatedCopies = $null }
        try {
            foreach ($role in 'A', 'B') { $children[$role] = Start-Worker $role }
            Wait-Condition { (Test-Signal 'A-ready') -and (Test-Signal 'B-ready') } 'both workers at the start barrier'
            Signal 'start-A'
            if ($Case -ceq 'A') {
                Signal 'start-B'
                Wait-Condition { (Test-Signal 'A-waiting') -or $children.A.process.HasExited } 'A waiting on the cold reader or exiting'
                Assert-Fixture (Test-Signal 'B-reader-held') 'The overlapping cold requests did not reach the shared-read barrier.'
                Assert-Fixture (!(Test-Path -LiteralPath $entry)) 'A completed entry appeared before writer election.'
                Signal 'release-first-read'
            } else {
                Wait-Condition { Test-Signal 'writer-building' } 'writer inside controlled preparation'
                Signal 'start-B'
                Wait-Condition { (Test-Signal 'B-waiting') -or $children.B.process.HasExited } 'B waiting on the active writer'
                if ($Case -ceq 'E') {
                    Wait-Condition { $children.B.process.HasExited } 'bounded B timeout while writer is held'
                } else {
                    Assert-Fixture (!$children.B.process.HasExited) 'B exited before the active writer could finish.'
                }
                Assert-Fixture (!(Test-Path -LiteralPath $entry) -and !(Test-Signal 'B-copied')) 'B observed partial output.'
                Assert-Fixture (@(Get-ChildItem -LiteralPath $run -Filter 'preparation-*.json').Count -eq 1) 'A second preparation started while A held the writer lease.'
                Signal 'release-writer'
            }
            foreach ($role in 'A', 'B') {
                if ($expected[$role] -eq 0) {
                    Wait-Condition { (Test-Signal "$role-copied") -or $children[$role].process.HasExited } "$role to copy or exit"
                }
            }
            if ((Test-Signal 'A-copied') -and (Test-Signal 'B-copied')) {
                $leaseBlocked = $false
                try { (Open-QualificationCacheLock $cache $identity.key -Exclusive -TimeoutSeconds 0).Dispose() }
                catch {
                    if ($_.Exception.Message -notlike '*leased or being prepared*') { throw }
                    $leaseBlocked = $true
                }
                Assert-Fixture $leaseBlocked 'Concurrent copies failed to protect the shared cache entry.'
                $before = Assert-QualificationCacheEntry $entry $identity
                $other = Join-Path $run 'B-copy/MyWHMS.Web.dll'
                $otherHash = (Get-FileHash -LiteralPath $other).Hash
                [IO.File]::WriteAllText((Join-Path $run 'A-copy/MyWHMS.Web.dll'), 'isolated mutation')
                $after = Assert-QualificationCacheEntry $entry $identity
                $receipt.isolatedCopies = @{ caseId = 'C'; leaseProtected = $leaseBlocked; sharedBefore = $before.manifestSha256
                    sharedAfter = $after.manifestSha256; otherBefore = $otherHash; otherAfter = (Get-FileHash -LiteralPath $other).Hash }
                Assert-Fixture ($before.manifestSha256 -ceq $after.manifestSha256 -and $otherHash -ceq $receipt.isolatedCopies.otherAfter) 'One run mutated the cache or another copy.'
            }
        } catch { $coordinatorError = $_.Exception.Message }
        finally {
            foreach ($signal in 'release-first-read', 'release-writer', 'release-copies') { Signal $signal }
            foreach ($role in $children.Keys) {
                $child = $children[$role]
                if (!$child.process.WaitForExit(10000)) { $child.process.Kill($true); $child.process.WaitForExit() }
                $child.stdout.GetAwaiter().GetResult() | Set-Content -LiteralPath (Join-Path $run "$role.stdout.log")
                $child.stderr.GetAwaiter().GetResult() | Set-Content -LiteralPath (Join-Path $run "$role.stderr.log")
                $workerResult = Join-Path $run "$role.result.json"
                $results[$role] = @{ pid = $child.process.Id; exitCode = $child.process.ExitCode
                    result = if ([IO.File]::Exists($workerResult)) { Get-Content -Raw -LiteralPath $workerResult | ConvertFrom-Json -AsHashtable } }
                $child.process.Dispose()
            }
        }
        try {
            $receipt.workers = $results
            $receipt.preparationRecords = @(Get-ChildItem -LiteralPath $run -Filter 'preparation-*.json' | Select-Object -ExpandProperty Name)
            $receipt.preparations = $receipt.preparationRecords.Count
            $receipt.retainedStages = @(Get-ChildItem -LiteralPath (Join-Path $cache 'staging') -Directory | Select-Object -ExpandProperty Name)
            $receipt.completedEntries = @(Get-ChildItem -LiteralPath (Join-Path $cache 'entries') -Directory | Select-Object -ExpandProperty Name)
            $receipt.failureLogs = @(Get-ChildItem -LiteralPath (Join-Path $cache 'diagnostics') -Recurse -Filter 'failure.log' | ForEach-Object { [IO.Path]::GetRelativePath($run, $_.FullName) })
            Assert-Fixture (!$coordinatorError) $coordinatorError
            foreach ($role in 'A', 'B') {
                Assert-Fixture ($results[$role].exitCode -eq $expected[$role] -and $results[$role].result.key -ceq $identity.key -and
                    $results[$role].result.testedSha -ceq $head) "Worker $role exit/identity mismatch: $($results[$role].result.error)"
            }
            Assert-Fixture ($receipt.preparations -eq $expected.preparations -and $receipt.retainedStages.Count -eq $expected.retainedStages -and
                $receipt.completedEntries.Count -eq $expected.completed) 'Preparation, staging or completion counts differ from the fixture expectation.'
            $valid = Assert-QualificationCacheEntry $entry $identity
            $expectedInventory = @(Get-ChildItem -File -LiteralPath $valid.publishPath)
            foreach ($role in 'A', 'B' | Where-Object { $expected[$_] -eq 0 }) {
                Assert-Fixture ($results[$role].result.manifestSha256 -ceq $valid.manifestSha256 -and
                    $expectedInventory.Count -eq 2 -and $results[$role].result.copyInventory.Count -eq $expectedInventory.Count) "Worker $role received an invalid artifact or copy."
                foreach ($file in $expectedInventory) {
                    $copied = $results[$role].result.copyInventory | Where-Object name -CEQ $file.Name
                    Assert-Fixture ($copied.sha256 -ceq (Get-FileHash -LiteralPath $file.FullName).Hash) "Worker $role copied unexpected bytes for $($file.Name)."
                }
            }
            if ($Case -cin 'A', 'B') {
                $dispositions = @($results.A.result.disposition, $results.B.result.disposition | Sort-Object) -join ','
                Assert-Fixture ($receipt.isolatedCopies -and $dispositions -ceq 'HIT,MISS') 'Expected verified MISS/HIT and two isolated copies.'
            }
            if ($Case -ceq 'D') {
                Assert-Fixture ($results.A.result.error -like '*Injected writer failure*' -and $receipt.failureLogs.Count -eq 1 -and
                    $results.B.result.disposition -ceq 'MISS') 'The waiting caller did not recover after an isolated failure.'
            }
            if ($Case -ceq 'E') {
                Assert-Fixture ($results.B.result.error -like "*$($identity.key)*leased or being prepared*" -and
                    !$results.B.result.disposition -and $results.B.result.millisecondsSinceFirstWait -ge 850 -and
                    $results.B.result.millisecondsSinceFirstWait -lt 5000) 'B did not report an explicit bounded lease timeout.'
            }
            $receipt.status = 'PASS'
            Write-Host "Case $Case repetition $repetition PASS ($($receipt.preparations) preparations)"
        } catch { $receipt.error = $_.Exception.Message; throw }
        finally {
            $receipt.startUtc = $startUtc
            $receipt.endUtc = [DateTime]::UtcNow.ToString('o')
            $receipt.elapsedMilliseconds = $timer.ElapsedMilliseconds
            $receipt.inventoryAfter = Get-FixtureInventory
            $receipt | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $run 'repetition.json')
        }
    }
}
