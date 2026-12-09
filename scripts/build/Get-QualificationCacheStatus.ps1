#Requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$CacheRoot)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'QualificationCache.ps1')
. (Join-Path $PSScriptRoot 'QualificationMetrics.ps1')

$root = Initialize-QualificationCache $CacheRoot -Existing
$entriesDirectory = Join-Path $root 'entries'

$entries = @(foreach ($item in (Get-ChildItem -LiteralPath $entriesDirectory -Force)) {
    $row = [ordered]@{ id = $item.Name; state = 'FOREIGN'; sourceSha = $null; manifestSha256 = $null;
        evictable = $false; logicalBytes = $null; observedLogicalBytes = $null; reason = $null }
    if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $item.Name -cnotmatch '^[0-9a-f]{64}$') {
        $row.reason = 'Expected a regular entry directory named by its exact cache key.'
    } else {
        $lease = $null
        try {
            $lease = Open-QualificationCacheLock $root $item.Name -Exclusive -TimeoutSeconds 0
            $row.state = 'INVALID'
            $storage = Get-QualificationDirectoryStorage 'entry' $item.FullName $false
            $row.logicalBytes = $storage.logicalBytes
            $row.observedLogicalBytes = $storage.observedLogicalBytes
            $null = Assert-QualificationCacheEntry $item.FullName
            $manifestPath = Join-Path $item.FullName 'publish-provenance.json'
            $row.manifestSha256 = (Get-FileHash -LiteralPath $manifestPath).Hash
            $row.sourceSha = (Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json).head
            $row.state = 'READY'
            $row.evictable = $storage.status -ceq 'MEASURED'
        } catch {
            if (!$lease) { $row.state = 'LOCK_UNAVAILABLE' }
            $row.reason = $_.Exception.Message
        } finally { if ($lease) { $lease.Dispose() } }
    }
    $row
})

$staging = @(foreach ($item in (Get-ChildItem -LiteralPath (Join-Path $root 'staging') -Force)) {
    $observation = [ordered]@{ id = $item.Name; state = 'FOREIGN'; storageStatus = 'UNAVAILABLE';
        logicalBytes = $null; observedLogicalBytes = $null }
    if ($item.PSIsContainer -and !($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        $storage = Get-QualificationDirectoryStorage 'stage' $item.FullName $false
        if ($item.Name -cmatch '^[0-9a-f]{64}-[0-9a-f]{32}$') { $observation.state = 'UNPUBLISHED' }
        $observation.storageStatus = $storage.status
        $observation.logicalBytes = $storage.logicalBytes
        $observation.observedLogicalBytes = $storage.observedLogicalBytes
    }
    $observation
})

[ordered]@{
    schemaVersion = 1
    cacheRoot = $root
    entries = $entries
    staging = $staging
    diagnostics = Get-QualificationDirectoryStorage 'diagnostics' (Join-Path $root 'diagnostics') $false
    quarantine = Get-QualificationDirectoryStorage 'quarantine' (Join-Path $root 'quarantine') $false
    storage = Get-QualificationStorage @{ cache = $root }
    limitation = 'Entry locks and byte counts describe observations during this inventory. Cleanup rechecks the exact requested entry.'
}
