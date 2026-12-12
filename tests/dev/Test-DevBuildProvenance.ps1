#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Workspace,
    [Parameter(Mandatory)][string]$NodeDirectory,
    [Parameter(Mandatory)][string]$EvidenceDirectory,
    [string]$CacheRoot,
    [string]$ScratchRoot,
    [int]$Port = 5067
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$dev = Join-Path $repo 'scripts/dev'
. "$repo/scripts/build/QualificationCache.ps1"
if ((Test-Path -LiteralPath $Workspace) -or (git -C $repo status --porcelain)) { throw 'Use a fresh disposable workspace and clean checkout.' }
$head = git -C $repo rev-parse HEAD
$null = New-Item -ItemType Directory -Path $EvidenceDirectory -Force
$tag = 'TrialReview_' + [guid]::NewGuid().ToString('N')
$app = Join-Path $repo 'src/MyWHMS.Web'
$poisonParent = Join-Path $app 'dynamic-data'
$poison = Join-Path $poisonParent $tag
$ignoredCompile = Join-Path $poison 'TrialMutant.cs'
$ignoredContent = Join-Path $poison 'appsettings.TrialMutant.json'
$esm = Join-Path $app 'wwwroot/esm'
$stale = Join-Path $esm "$tag.js"
$settings = Join-Path $app 'appsettings.Development.json'
$original = [IO.File]::ReadAllBytes($settings)
$modified = $null
$proc = $null
$esmCreated = !(Test-Path -LiteralPath $esm)
$poisonParentCreated = !(Test-Path -LiteralPath $poisonParent)
try {
    [void][IO.Directory]::CreateDirectory($poison)
    [void][IO.Directory]::CreateDirectory($esm)
    [IO.File]::WriteAllText($ignoredCompile, '#error F27 ignored checkout input entered the compiler')
    [IO.File]::WriteAllText($ignoredContent, '{"marker":"ignored checkout content"}')
    [IO.File]::WriteAllText($stale, 'throw new Error("stale checkout output");')
    & git -C $repo check-ignore -q $ignoredCompile
    if ($LASTEXITCODE -ne 0) { throw 'Ignored source fixture was not ignored.' }
    if (!$CacheRoot) { $CacheRoot = "$Workspace-cache" }
    if (!$ScratchRoot) { $ScratchRoot = "$Workspace-scratch" }
    $arguments = @('-NoProfile','-File',"$dev/Initialize-Dev.ps1",'-Workspace',$Workspace,'-NodeDirectory',$NodeDirectory,
        '-Instance',('Trial_' + [guid]::NewGuid().ToString('N')),'-Port',"$Port",'-CacheRoot',$CacheRoot,
        '-ScratchRoot',$ScratchRoot) | ForEach-Object { '"' + $_ + '"' }
    $outLog = Join-Path $EvidenceDirectory 'initialize.log'
    $proc = Start-Process (Get-Command pwsh).Source -ArgumentList $arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput $outLog -RedirectStandardError (Join-Path $EvidenceDirectory 'initialize-error.log')
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $started = Select-String -LiteralPath $outLog -SimpleMatch "Building $head" -ErrorAction SilentlyContinue
        if ($started -or $proc.HasExited) { break }
        Start-Sleep -Milliseconds 25
    } while ($timer.Elapsed.TotalSeconds -lt 45)
    if (!$started -or $proc.HasExited) { throw 'Initialization reached no observable build window.' }
    $modified = [Text.Encoding]::UTF8.GetBytes(([Text.Encoding]::UTF8.GetString($original).TrimEnd() + " // $tag" + [Environment]::NewLine))
    [IO.File]::WriteAllBytes($settings, $modified)
    if (!$proc.WaitForExit(240000) -or $proc.ExitCode -ne 0) { throw 'Build with checkout mutations failed. Inspect the evidence logs.' }

    $registry = Get-Content -LiteralPath (Join-Path $Workspace 'workspace.json') -Raw | ConvertFrom-Json
    $releasePath = Join-Path $Workspace "runtime/$($registry.Release)"
    $release = Get-Content -LiteralPath (Join-Path $releasePath 'release.json') -Raw | ConvertFrom-Json
    $published = Join-Path $releasePath 'published/appsettings.Development.json'
    $originalText = [Text.Encoding]::UTF8.GetString($original).Replace([string][char]13,'')
    if ($release.Commit -cne $head -or (Get-Content -LiteralPath $published -Raw).Replace([string][char]13,'') -cne $originalText) {
        throw 'Publish did not bind to the original committed settings.'
    }
    if ($release.Files.Path -match "TrialMutant|$tag" -or !(Test-Path -LiteralPath $stale)) {
        throw 'Build imported or modified synthetic checkout-only files.'
    }
    $manifestPath = Join-Path $releasePath 'publish-provenance.json'
    if ($release.Source.PublishManifestSha256 -cne (Get-FileHash -LiteralPath $manifestPath).Hash) { throw 'Release provenance hash differs.' }
    $releaseFile = Join-Path $releasePath 'release.json'
    $releaseBytes = [IO.File]::ReadAllBytes($releaseFile)
    $releaseContext = [Text.Encoding]::UTF8.GetString($releaseBytes) | ConvertFrom-Json -AsHashtable
    $verified = Read-QualifiedPublish (Join-Path $releasePath 'published') $head $releaseContext.BuildContext
    if ($verified.provenance.schemaVersion -ne 3 -or $verified.provenance.buildContext.inputs.buildProfile.name -cne 'Default') {
        throw 'A new trial publish requires profile-aware provenance for the selected Default build.'
    }
    try {
        $releaseContext.BuildContext.key = '0' * 64
        $releaseContext | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $releaseFile
        $wrongContext = try { $null = & "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser } catch { $_.Exception.Message }
        if ($wrongContext -notmatch 'effective inputs') { throw "Trial release reader did not reject mismatched effective context: $wrongContext" }
        $releaseContext.Remove('BuildContext')
        $releaseContext | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $releaseFile
        $missingContext = try { $null = & "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser } catch { $_.Exception.Message }
        if ($missingContext -notmatch 'effective toolchain context') { throw "Trial release reader did not reject missing effective context: $missingContext" }
    } finally { [IO.File]::WriteAllBytes($releaseFile, $releaseBytes) }
    [ordered]@{ Head = $head; Status = 'PASS'; IgnoredCompile = 'excluded'; IgnoredContent = 'excluded'
        StaleEsm = 'excluded and untouched'; ConcurrentSettingsEdit = 'excluded'; Source = $release.Source
        WrongEffectiveContext = 'rejected'; MissingEffectiveContext = 'rejected'
        PublishedFiles = $release.Files.Count } | ConvertTo-Json -Depth 6 |
        Set-Content -LiteralPath (Join-Path $EvidenceDirectory 'provenance.json')
    Copy-Item -LiteralPath $manifestPath -Destination $EvidenceDirectory
} finally {
    try {
        if ($proc) {
            if (!$proc.HasExited) { $proc.Kill(); $null = $proc.WaitForExit(10000) }
            $proc.Dispose()
        }
        if ($modified) {
            $fixtureHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($modified))
            if ((Get-FileHash -LiteralPath $settings).Hash -cne $fixtureHash) { throw "Checkout settings changed again during the test: $settings" }
            [IO.File]::WriteAllBytes($settings, $original)
        }
    } finally {
        foreach ($file in $ignoredCompile, $ignoredContent, $stale) { [IO.File]::Delete($file) }
        if (Test-Path -LiteralPath $poison) { [IO.Directory]::Delete($poison) }
        if ($poisonParentCreated) { [IO.Directory]::Delete($poisonParent) }
        if ($esmCreated -and !(Get-ChildItem -LiteralPath $esm -Force)) { [IO.Directory]::Delete($esm) }
        & "$dev/Stop-Dev.ps1" -Workspace $Workspace | Out-Null
    }
}
