#Requires -Version 7.0
[CmdletBinding()]
param([string]$ReportDirectory)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$build = Join-Path $repository 'scripts/build'
$fixture = [IO.Directory]::CreateTempSubdirectory('wqc-').FullName
$root = Join-Path $fixture 'cache'
$checks = [Collections.Generic.List[string]]::new()

function Assert-CleanupCheck([string]$Name, [bool]$Condition) {
    if (!$Condition) { throw "Cache cleanup assertion failed: $Name" }
    $checks.Add($Name)
}

function Assert-CleanupRejected([string]$Name, [scriptblock]$Action, [string]$Reason) {
    $failure = try { $null = & $Action } catch { $_.Exception.Message }
    Assert-CleanupCheck $Name ($failure -match $Reason)
}

try {
    . (Join-Path $build 'QualificationCache.ps1')
    . (Join-Path $PSScriptRoot 'QualificationPublishFixture.ps1')
    $statusCommand = Join-Path $build 'Get-QualificationCacheStatus.ps1'
    $cleanupCommand = Join-Path $build 'Clear-QualificationCache.ps1'
    $null = Initialize-QualificationCache $root
    $context = Get-QualificationBuildIdentity @{ Repository = $repository; SourceRef = 'HEAD'; ToolchainSourceRef = 'HEAD'; Configuration = 'Release' }
    $id = $context.key
    $entry = Join-Path $root "entries/$id"
    $publish = Join-Path $entry 'published'
    $null = New-Item -ItemType Directory -Path $publish
    [IO.File]::WriteAllText((Join-Path $publish 'payload.txt'), 'immutable build fixture')
    $pins = Get-WhmsToolchainPins $repository
    @{ runtimeOptions = @{ tfm = $pins.tfm; rollForward = 'Disable'; frameworks = @(
        @{ name = 'Microsoft.NETCore.App'; version = $pins.runtime },
        @{ name = 'Microsoft.AspNetCore.App'; version = $pins.runtime }
    ) } } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $publish 'MyWHMS.Web.runtimeconfig.json')
    Add-QualificationFixtureBuildObservation $context $publish
    $manifest = Join-Path $entry 'publish-provenance.json'
    Write-PublishProvenance $manifest (git -C $repository rev-parse HEAD) $publish $context
    @{ schemaVersion = 1; entryId = $id; manifestSha256 = (Get-FileHash -LiteralPath $manifest).Hash } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $entry 'entry.json')

    $foreignId = 'f' * 64
    $foreign = Join-Path $root "entries/$foreignId"
    $interrupted = Join-Path $root "staging/$id-$([guid]::NewGuid().ToString('N'))"
    $protected = Join-Path $fixture 'protected'
    foreach ($directory in $foreign, $interrupted, $protected) {
        $null = New-Item -ItemType Directory -Path $directory
        [IO.File]::WriteAllText((Join-Path $directory 'sentinel'), 'keep')
    }
    $externalEvidence = Join-Path $protected 'sentinel'
    $evidenceHash = (Get-FileHash -LiteralPath $externalEvidence).Hash
    $status = & $statusCommand -CacheRoot $root
    Assert-CleanupCheck 'valid entry identified with positive bytes' (@($status.entries | Where-Object { $_.id -ceq $id -and $_.state -ceq 'READY' -and $_.logicalBytes -gt 0 }).Count -eq 1)
    Assert-CleanupCheck 'interrupted stage inventoried with bytes' (@($status.staging | Where-Object { $_.id -ceq (Split-Path -Leaf $interrupted) -and $_.logicalBytes -eq 4 }).Count -eq 1)
    Assert-CleanupRejected 'unknown root rejected' { & $cleanupCommand -CacheRoot $protected -EntryId $id } 'cache|own'
    Assert-CleanupRejected 'path rejected before cleanup' { & $cleanupCommand -CacheRoot $root -EntryId '../protected' } 'entry ID'
    Assert-CleanupRejected 'foreign entry rejected' { & $cleanupCommand -CacheRoot $root -EntryId $foreignId } 'marker|manifest|entry'

    $lease = Open-QualificationCacheLock $root $id
    try {
        Assert-CleanupRejected 'leased entry rejected' { & $cleanupCommand -CacheRoot $root -EntryId $id } 'busy|lease|lock'
    } finally { $lease.Dispose() }

    $link = Join-Path $publish 'external'
    $linkType = if ($IsWindows) { 'Junction' } else { 'SymbolicLink' }
    $null = New-Item -ItemType $linkType -Path $link -Target $protected
    try {
        Assert-CleanupRejected 'linked payload rejected' { & $cleanupCommand -CacheRoot $root -EntryId $id } 'link|reparse|inventory'
        Assert-CleanupCheck 'linked payload target preserved' ((Get-FileHash -LiteralPath $externalEvidence).Hash -ceq $evidenceHash)
    } finally { [IO.Directory]::Delete($link) }

    $ownedScratch = New-QualificationScratch (Join-Path $fixture 'owned-scratch')
    $ownedTarget = Join-Path $ownedScratch.path 'packages'
    $null = New-Item -ItemType Directory -Path (Join-Path $ownedTarget 'nested')
    $ownedPayload = Join-Path $ownedTarget 'payload'
    [IO.File]::WriteAllBytes($ownedPayload, [byte[]]::new(7))
    $ownedHash = (Get-FileHash -LiteralPath $ownedPayload).Hash
    $ownedAlias = Join-Path $ownedScratch.path 'package-alias'
    $aliasTarget = if ($IsWindows) { $ownedTarget } else { 'packages' }
    $null = New-Item -ItemType $linkType -Path $ownedAlias -Target $aliasTarget
    $ownedAliasCount = 1
    $ownedFileAlias = Join-Path $ownedScratch.path 'file-alias'
    if (!$IsWindows) {
        $null = New-Item -ItemType SymbolicLink -Path $ownedFileAlias -Target 'packages/payload'
        $ownedAliasCount++
    }
    Assert-CleanupRejected 'owned aliases require explicit cleanup opt-in' {
        Remove-QualificationScratch $ownedScratch
    } 'linked path'
    Assert-CleanupCheck 'default rejection preserves owned files, alias and external sentinel' (
        [IO.Directory]::Exists($ownedAlias) -and (Get-FileHash -LiteralPath $ownedPayload).Hash -ceq $ownedHash -and
        ($IsWindows -or [IO.File]::Exists($ownedFileAlias)) -and
        [IO.File]::ReadAllText((Join-Path $ownedScratch.path '.qualification-scratch')) -ceq $ownedScratch.token -and
        (Get-FileHash -LiteralPath $externalEvidence).Hash -ceq $evidenceHash)
    $missingTarget = Join-Path $ownedScratch.path 'removed-target'
    $null = New-Item -ItemType Directory -Path $missingTarget
    $shapes = @(
        @{ name = 'external'; target = $protected },
        @{ name = 'dangling'; target = $missingTarget },
        @{ name = 'link-chain'; target = $ownedAlias },
        @{ name = 'linked-ancestor'; target = (Join-Path $ownedAlias 'nested') },
        @{ name = 'root-target'; target = $ownedScratch.path }
    )
    if (!$IsWindows) {
        $missingFile = Join-Path $ownedScratch.path 'removed-file'
        [IO.File]::WriteAllText($missingFile, '')
        $shapes += @(
            @{ name = 'file-external'; target = $externalEvidence },
            @{ name = 'file-chain'; target = $ownedFileAlias },
            @{ name = 'file-linked-ancestor'; target = (Join-Path $ownedAlias 'payload') },
            @{ name = 'file-dangling'; target = $missingFile }
        )
    }
    foreach ($shape in $shapes) {
        $badAlias = Join-Path $ownedScratch.path $shape.name
        $null = New-Item -ItemType $linkType -Path $badAlias -Target $shape.target
        if ($shape.name -eq 'dangling') { [IO.Directory]::Delete($missingTarget) }
        if ($shape.name -eq 'file-dangling') { [IO.File]::Delete($missingFile) }
        try {
            Assert-CleanupRejected "$($shape.name) rejected despite owned-link cleanup opt-in" {
                Remove-QualificationScratch $ownedScratch -AllowOwnedJunctions
            } 'linked path'
            Assert-CleanupCheck "$($shape.name) rejection is nonmutating and preserves external sentinel" (
                @([IO.DirectoryInfo]::new($ownedScratch.path).GetFileSystemInfos().Name) -contains $shape.name -and
                [IO.Directory]::Exists($ownedAlias) -and (Get-FileHash -LiteralPath $ownedPayload).Hash -ceq $ownedHash -and
                ($IsWindows -or [IO.File]::Exists($ownedFileAlias)) -and
                [IO.File]::ReadAllText((Join-Path $ownedScratch.path '.qualification-scratch')) -ceq $ownedScratch.token -and
                (Get-FileHash -LiteralPath $externalEvidence).Hash -ceq $evidenceHash)
        } finally {
            if ($IsWindows) { [IO.Directory]::Delete($badAlias) }
            else { [IO.File]::Delete($badAlias) }
        }
    }
    $ownedStorage = Get-QualificationStorage @{ scratch = $ownedScratch.path } -AllowOwnedJunctions scratch
    Assert-CleanupCheck 'owned alias measures each physical file once before cleanup' (
        $ownedStorage.status -ceq 'MEASURED' -and $ownedStorage.logicalBytes -eq 39 -and
        $ownedStorage.categories[0].observedFileCount -eq 2 -and $ownedStorage.categories[0].ownedJunctionCount -eq $ownedAliasCount)
    Remove-QualificationScratch $ownedScratch -AllowOwnedJunctions
    Assert-CleanupCheck 'opt-in cleanup unlinks alias and removes only owned scratch' (
        ![IO.Directory]::Exists($ownedScratch.path) -and (Get-FileHash -LiteralPath $externalEvidence).Hash -ceq $evidenceHash)

    $unexpectedEvidence = Join-Path $entry 'accepted-evidence.zip'
    [IO.File]::WriteAllText($unexpectedEvidence, 'foreign archive fixture')
    Assert-CleanupRejected 'unexpected entry sibling rejected' { & $cleanupCommand -CacheRoot $root -EntryId $id } 'unexpected|inventory|entry'
    Assert-CleanupCheck 'unexpected archive preserved' (Test-Path -LiteralPath $unexpectedEvidence)
    [IO.File]::Delete($unexpectedEvidence)

    $preview = & $cleanupCommand -CacheRoot $root -EntryId $id -WhatIf
    Assert-CleanupCheck 'preview retains verified entry' ($preview.status -ceq 'PREVIEW' -and (Test-Path -LiteralPath $manifest))
    $cleanup = & $cleanupCommand -CacheRoot $root -EntryId $id -Confirm:$false
    Assert-CleanupCheck 'exact entry removed with retained-byte observations' ($cleanup.status -ceq 'REMOVED' -and
        $cleanup.entryBefore.logicalBytes -gt 0 -and $cleanup.entryAfter.logicalBytes -eq 0 -and
        $cleanup.cacheAfter.logicalBytes -lt $cleanup.cacheBefore.logicalBytes -and !(Test-Path -LiteralPath $entry))
    Assert-CleanupCheck 'foreign, interrupted and protected paths preserved' ((Test-Path -LiteralPath (Join-Path $foreign 'sentinel')) -and
        (Test-Path -LiteralPath (Join-Path $interrupted 'sentinel')) -and (Get-FileHash -LiteralPath $externalEvidence).Hash -ceq $evidenceHash)

    if ($ReportDirectory) {
        $null = New-Item -ItemType Directory -Path $ReportDirectory
        [ordered]@{ status = 'PASS'; testedSha = git -C $repository rev-parse HEAD; checks = $checks.ToArray();
            inventory = $status; preview = $preview; eviction = $cleanup } |
            ConvertTo-Json -Depth 24 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'cache-cleanup.json')
    }
    "Qualification cache cleanup passed $($checks.Count) checks."
} finally {
    if (Test-Path -LiteralPath $fixture) { [IO.Directory]::Delete($fixture, $true) }
}
