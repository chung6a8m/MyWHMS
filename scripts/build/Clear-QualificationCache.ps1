#Requires -Version 7.0
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$CacheRoot,
    [Parameter(Mandatory)][string]$EntryId
)

$ErrorActionPreference = 'Stop'
if ($EntryId -cnotmatch '^[0-9a-f]{64}$') { throw 'Supply one exact lowercase 64-character qualification cache entry ID.' }
. (Join-Path $PSScriptRoot 'QualificationCache.ps1')
. (Join-Path $PSScriptRoot 'QualificationMetrics.ps1')

$root = Initialize-QualificationCache $CacheRoot -Existing
$entries = Join-Path $root 'entries'
$entry = Join-Path $entries $EntryId
$lease = Open-QualificationCacheLock $root $EntryId -Exclusive -TimeoutSeconds 0
try {
    $null = Assert-QualificationCacheEntry $entry
    $before = Get-QualificationDirectoryStorage 'entry' $entry $false
    if ($before.status -cne 'MEASURED') { throw "Cannot verify all bytes in cache entry '$EntryId'." }
    $cacheBefore = Get-QualificationStorage @{ cache = $root }
    $state = 'PREVIEW'
    if ($PSCmdlet.ShouldProcess($entry, 'Evict verified reproducible qualification publish')) {
        $null = Assert-QualificationCacheEntry $entry
        Remove-QualificationDirectory $entry $entries
        $state = 'REMOVED'
    }
    [ordered]@{
        schemaVersion = 1
        entryId = $EntryId
        status = $state
        entryBefore = $before
        entryAfter = Get-QualificationDirectoryStorage 'entry' $entry $false
        cacheBefore = $cacheBefore
        cacheAfter = Get-QualificationStorage @{ cache = $root }
    }
} finally { $lease.Dispose() }
