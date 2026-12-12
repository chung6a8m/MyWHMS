. (Join-Path $PSScriptRoot 'QualificationBuildIdentity.ps1')
. (Join-Path $PSScriptRoot 'QualificationStorage.ps1')
$script:QualificationCacheDriver = Join-Path $PSScriptRoot 'Invoke-BuildSmoke.ps1'

function Initialize-QualificationCache([string]$CacheRoot, [switch]$Existing) {
    $root = Get-QualificationPlainDirectory $CacheRoot -Existing:$Existing
    $marker = Join-Path $root 'qualification-cache.json'
    $signature = '{"schemaVersion":1,"purpose":"MyWHMS qualification publish cache"}'
    if (!$Existing) {
        $null = [IO.Directory]::CreateDirectory($root)
        if (![IO.File]::Exists($marker)) {
            if ((Get-ChildItem -LiteralPath $root -Force | Where-Object Name -CNE 'qualification-cache.json' | Select-Object -First 1)) {
                throw "Refusing to adopt a non-empty qualification cache root: $root."
            }
            try {
                $stream = [IO.File]::Open($marker, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
                try { $stream.Write([Text.Encoding]::UTF8.GetBytes($signature)) }
                finally { $stream.Dispose() }
            } catch [IO.IOException] {
                if (![IO.File]::Exists($marker)) { throw }
            }
        }
    }
    if (![IO.File]::Exists($marker)) { throw "Qualification cache ownership marker is missing at $marker." }
    $null = Get-QualificationPlainFile $marker
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        try { $actual = [IO.File]::ReadAllText($marker); break }
        catch [IO.IOException] {
            if ($timer.Elapsed.TotalSeconds -ge 10) { throw }
            Start-Sleep -Milliseconds 100
        }
    }
    if ($actual -cne $signature) { throw "Unrecognized qualification cache ownership marker at $marker." }
    foreach ($name in 'entries', 'locks', 'staging', 'diagnostics', 'quarantine') {
        $path = Get-QualificationPlainDirectory (Join-Path $root $name)
        if (!$Existing) { $null = [IO.Directory]::CreateDirectory($path) }
        $null = Get-QualificationPlainDirectory $path -Existing
    }
    $root
}

function Open-QualificationCacheLock([string]$CacheRoot, [string]$Key, [switch]$Exclusive,
    [ValidateRange(0, 3600)][int]$TimeoutSeconds = 1800) {
    if ($Key -cnotmatch '^[0-9a-f]{64}$') { throw 'Invalid qualification cache entry ID.' }
    $lockDirectory = Get-QualificationPlainDirectory (Join-Path $CacheRoot 'locks') -Existing
    $path = Join-Path $lockDirectory "$Key.lock"
    if (![IO.File]::Exists($path)) {
        try { [IO.File]::Open($path, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None).Dispose() }
        catch [IO.IOException] { if (![IO.File]::Exists($path)) { throw } }
    }
    $null = Get-QualificationPlainFile $path
    $access = if ($Exclusive) { [IO.FileAccess]::ReadWrite } else { [IO.FileAccess]::Read }
    $share = if ($Exclusive) { [IO.FileShare]::None } else { [IO.FileShare]::Read }
    $timer = [Diagnostics.Stopwatch]::StartNew()
    # FileStream reports sharing/lock violations on Windows and EWOULDBLOCK for Unix flock.
    $contentionCodes = if ($IsWindows) { 32, 33 } elseif ($IsMacOS) { 35 } else { 11 }
    while ($true) {
        try { return [IO.File]::Open($path, [IO.FileMode]::Open, $access, $share) }
        catch [IO.IOException] {
            if (($_.Exception.HResult -band 0xffff) -notin $contentionCodes) { throw }
            $remaining = ($TimeoutSeconds * 1000) - $timer.ElapsedMilliseconds
            if ($remaining -le 0) {
                throw [TimeoutException]::new("Qualification cache entry $Key is leased or being prepared.", $_.Exception)
            }
            Start-Sleep -Milliseconds ([Math]::Min(200, $remaining))
        }
    }
}

function Assert-QualificationCacheEntry([string]$EntryDirectory, [System.Collections.IDictionary]$Identity,
    [string]$EntryId) {
    $path = Get-QualificationPlainDirectory $EntryDirectory -Existing
    if (!$EntryId) { $EntryId = [IO.Path]::GetFileName($path) }
    if ($EntryId -cnotmatch '^[0-9a-f]{64}$') { throw 'Invalid qualification cache entry ID.' }
    $marker = Get-QualificationPlainFile (Join-Path $path 'entry.json')
    $children = @(Get-ChildItem -LiteralPath $path -Force | Select-Object -ExpandProperty Name)
    if ($children.Count -ne 3 -or 'published' -cnotin $children -or 'publish-provenance.json' -cnotin $children) {
        throw "Unexpected file or directory in owned qualification entry $EntryId."
    }
    $entry = [IO.File]::ReadAllText($marker) | ConvertFrom-Json -AsHashtable
    if ($entry.schemaVersion -ne 1 -or $entry.entryId -cne $EntryId -or $entry.manifestSha256 -cnotmatch '^[0-9A-F]{64}$') {
        throw "Invalid qualification cache completion marker at $marker."
    }
    $manifest = Get-QualificationPlainFile (Join-Path $path 'publish-provenance.json')
    if (!$Identity) { $Identity = ([IO.File]::ReadAllText($manifest) | ConvertFrom-Json -AsHashtable).buildContext }
    if (!$Identity -or $Identity.key -cne $EntryId) { throw "Qualification entry $EntryId lacks matching effective inputs." }
    $publish = Join-Path $path 'published'
    $receipt = Read-QualifiedPublish $publish $Identity.inputs.sourceSha $Identity
    if ($receipt.manifestSha256 -cne $entry.manifestSha256) { throw "Qualification cache manifest fingerprint mismatch at $manifest." }
    [ordered]@{ entryDirectory = $path; publishPath = $publish; manifestPath = $manifest; manifestSha256 = $receipt.manifestSha256 }
}

function Get-VerifiedQualificationPublish([System.Collections.IDictionary]$Request, [string]$CacheRoot, [string]$ScratchRoot,
    [string]$ReportDirectory, [ValidateRange(0, 3600)][int]$ContentionTimeoutSeconds = 1800) {
    $paths = @($Request.Repository, $CacheRoot, $ScratchRoot)
    if ($ReportDirectory) { $paths += $ReportDirectory }
    Assert-QualificationDisjointDirectories $paths
    $identity = Get-QualificationBuildIdentity $Request
    Assert-QualificationToolchainEnvironment
    Assert-QualificationInstalledToolchain $identity.inputs.pins
    $cache = Initialize-QualificationCache $CacheRoot
    $entries = Join-Path $cache 'entries'
    $path = Assert-QualificationDirectChild (Join-Path $entries $identity.key) $entries
    $disposition = 'HIT'
    $diagnostics = $null
    $coordination = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        $lease = $null
        $exclusive = $null
        $contention = $null
        try { $lease = Open-QualificationCacheLock $cache $identity.key -TimeoutSeconds 0 }
        catch [TimeoutException] { $contention = $_.Exception }
        if ($lease) {
            try {
                $artifact = Assert-QualificationCacheEntry $path $identity
            } catch {
                $lease.Dispose()
                $artifact = $null
            }
            if ($artifact) {
                $artifact.identity = $identity
                $artifact.disposition = $disposition
                $artifact.diagnosticsDirectory = $diagnostics
                $artifact.lease = $lease
                return $artifact
            }

            # The shared lease is gone before writer election. A waiting caller rechecks
            # via a shared lease so completed entries remain available to concurrent readers.
            try { $exclusive = Open-QualificationCacheLock $cache $identity.key -Exclusive -TimeoutSeconds 0 }
            catch [TimeoutException] { $contention = $_.Exception }
        }

        if (!$exclusive) {
            $remaining = ($ContentionTimeoutSeconds * 1000) - $coordination.ElapsedMilliseconds
            if ($remaining -le 0) {
                throw [TimeoutException]::new(
                    "Qualification cache entry $($identity.key) is leased or being prepared (contention budget: ${ContentionTimeoutSeconds}s).", $contention)
            }
            # Stagger competing cold readers so they do not repeat the same upgrade timing.
            Start-Sleep -Milliseconds ([Math]::Min((Get-Random -Minimum 75 -Maximum 201), $remaining))
            continue
        }
        try {
            # Another writer may have published between releasing the read lease and acquiring this one.
            $invalid = $null
            if ([IO.Directory]::Exists($path)) {
                try { $null = Assert-QualificationCacheEntry $path $identity; continue }
                catch { $invalid = $_.Exception.Message }
            }

            $coordination.Stop()
            $runId = "$($identity.key)-$([guid]::NewGuid().ToString('N'))"
            $diagnosticRoot = if ($ReportDirectory) { Get-QualificationPlainDirectory $ReportDirectory }
                else { Join-Path $cache 'diagnostics' }
            $null = [IO.Directory]::CreateDirectory($diagnosticRoot)
            $diagnostics = Assert-QualificationDirectChild (Join-Path $diagnosticRoot $runId) $diagnosticRoot
            $null = [IO.Directory]::CreateDirectory($diagnostics)
            $stageRoot = Join-Path $cache 'staging'
            $stage = Assert-QualificationDirectChild (Join-Path $stageRoot $runId) $stageRoot
            $null = [IO.Directory]::CreateDirectory($stage)
            $disposition = if ($invalid) { 'REBUILT_CORRUPT' } else { 'MISS' }
            try {
                if ($invalid) {
                    $invalid | Set-Content -LiteralPath (Join-Path $diagnostics 'invalid-entry.txt')
                    $quarantineRoot = Join-Path $cache 'quarantine'
                    $quarantine = Assert-QualificationDirectChild (Join-Path $quarantineRoot $runId) $quarantineRoot
                    [IO.Directory]::Move((Assert-QualificationDirectChild $path $entries), $quarantine)
                }
                & $script:QualificationCacheDriver -Qualification -BaselineRef $identity.inputs.sourceSha `
                    -ToolchainSourceRef $identity.activeToolchainSourceSha -ScratchRoot $ScratchRoot `
                    -ReportDirectory $diagnostics -RecordPhaseTimings -BuildProfile $identity.inputs.buildProfile.name *> (Join-Path $diagnostics 'build.log')
                $published = Get-QualificationPlainDirectory (Join-Path $diagnostics 'published') -Existing
                $manifest = Get-QualificationPlainFile (Join-Path $diagnostics 'publish-provenance.json')
                $destination = Join-Path $stage 'published'
                try { [IO.Directory]::Move($published, $destination) }
                catch [IO.IOException] {
                    if (![IO.Directory]::Exists($published) -or [IO.Directory]::Exists($destination)) { throw }
                    # An external report may be on another disk or filesystem.
                    $null = Copy-QualifiedPublish $published $destination $identity.inputs.sourceSha $identity
                    Remove-QualificationDirectory $published $diagnostics
                }
                [IO.File]::Copy($manifest, (Join-Path $stage 'publish-provenance.json'))
                $entry = [ordered]@{ schemaVersion = 1; entryId = $identity.key; manifestSha256 = (Get-FileHash -LiteralPath $manifest).Hash }
                [IO.File]::WriteAllText((Join-Path $stage 'entry.json'), ($entry | ConvertTo-Json))
                $null = Assert-QualificationCacheEntry $stage $identity -EntryId $identity.key
                [IO.Directory]::Move((Assert-QualificationDirectChild $stage $stageRoot), (Assert-QualificationDirectChild $path $entries))
            } catch {
                $_ | Out-File -LiteralPath (Join-Path $diagnostics 'failure.log')
                # Failed writes remain identifiable in staging and cannot be read as cache entries.
                throw "Qualification cache build failed for $($identity.inputs.sourceSha). Diagnostics: $diagnostics. $($_.Exception.Message)"
            }
        } finally {
            $exclusive.Dispose()
            $coordination.Start()
        }
    }
}
