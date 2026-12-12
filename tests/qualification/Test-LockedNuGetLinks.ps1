#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$ReportDirectory,
    [Parameter(Mandatory)][string]$ScratchRoot,
    [string]$SourceRef,
    [string]$BuildProfile = 'Default'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/QualificationBuildIdentity.ps1')
. (Join-Path $repository 'scripts/build/QualificationStorage.ps1')
$sha = if ($SourceRef) { Resolve-QualificationCommit $repository $SourceRef } else { Assert-QualificationHead $repository }
$profile = Get-WhmsBuildProfile $BuildProfile
$null = Get-WhmsProfileLockIdentity $repository $sha $profile
$report = Get-QualificationPlainDirectory $ReportDirectory
Assert-QualificationDisjointDirectories @($repository, $report, $ScratchRoot)
if (Test-Path -LiteralPath $report) { throw 'Choose a new report directory.' }
[void][IO.Directory]::CreateDirectory($report)
$scratch = New-QualificationScratch $ScratchRoot
$source = Join-Path $scratch.path 'source'
$isolated = Join-Path $scratch.path 'packages'
$steps = [Collections.Generic.List[object]]::new()
$status = 'FAIL'
$priorPackages = [Environment]::GetEnvironmentVariable('NUGET_PACKAGES')

function Invoke-Case([string]$Name, [string[]]$Arguments, [string]$Pattern, [switch]$Failure, [switch]$MayNeedProjectionRepair) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $log = Join-Path $report "$Name.log"
    & dotnet @Arguments *> $log
    $code = $LASTEXITCODE
    $steps.Add([ordered]@{ name = $Name; arguments = $Arguments; exitCode = $code; seconds = $watch.Elapsed.TotalSeconds; log = "$Name.log" })
    if ($MayNeedProjectionRepair -and $code -ne 0 -and (Get-Content -LiteralPath $log -Raw) -match 'Installed Serenity payload differs') {
        return $false
    }
    if (($code -ne 0) -ne $Failure.IsPresent -or (Get-Content -LiteralPath $log -Raw) -notmatch $Pattern) {
        throw "Unexpected result in ${Name}. See $log."
    }
    if ($MayNeedProjectionRepair) { return $true }
}

function Get-OwnedPayload([string]$Path) {
    $file = Get-Item -LiteralPath $Path
    if ($file -isnot [IO.FileInfo] -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Expected a regular fixture file: $Path"
    }
    $file.FullName
}

try {
    $feedRow = & dotnet nuget locals global-packages --list
    if ($LASTEXITCODE -ne 0 -or $feedRow -notmatch '^global-packages: (.+)$') { throw 'Cannot locate the existing read-only NuGet source.' }
    $readOnlyFeed = $Matches[1]
    Assert-QualificationDisjointDirectories @($scratch.path, $readOnlyFeed)
    $env:NUGET_PACKAGES = $isolated
    Export-QualificationSource $repository $sha $source
    $profileProperties = @(Get-WhmsBuildProfileProperties $profile $source)
    Push-Location (Join-Path $source 'src/MyWHMS.Web')
    try {
        $restore = @('restore', '--locked-mode', '--configfile', '../../NuGet.Config',
            '--source', $readOnlyFeed, '--packages', $isolated) + $profileProperties
        Invoke-Case 'isolated-restore' $restore 'Restored|up-to-date'
        $build = @('msbuild', '-nologo', '-t:NpmInstall', '-p:Configuration=Release') + $profileProperties
        Invoke-Case 'cold-install' $build 'Locked npm: installed'
        Invoke-Case 'warm-install' $build 'Locked npm: reused'

        $assetsPath = & dotnet msbuild -nologo '-getProperty:ProjectAssetsFile' @profileProperties
        if ($LASTEXITCODE) { throw 'Could not evaluate the locked assets path.' }
        $assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json -AsHashtable
        $library = $assets.libraries.GetEnumerator() | Where-Object Key -Like 'Serenity.Corelib/*' | Select-Object -First 1
        if (!$library -or [IO.Path]::GetFullPath(@($assets.packageFolders.Keys)[0]).TrimEnd('\', '/') -ne $isolated) {
            throw 'The locked Serenity package must come from the owned package root.'
        }
        $relative = "$($library.Value.path)/dist/index.js"
        $sourceFile = Get-OwnedPayload (Join-Path $isolated $relative)
        $ownerFile = Join-Path $readOnlyFeed $relative
        $ownerHash = (Get-FileHash -LiteralPath $ownerFile).Hash
        $local = Get-OwnedPayload 'node_modules/.dotnet/serenity.corelib/dist/index.js'
        $stamp = 'node_modules/.whms-locked-npm.json'
        $original = [IO.File]::ReadAllBytes($sourceFile)
        $localTimestamp = [IO.File]::GetLastWriteTimeUtc($local)
        $sourceTimestamp = [IO.File]::GetLastWriteTimeUtc($sourceFile)
        $expectedHash = (Get-FileHash -LiteralPath $sourceFile).Hash
        $changed = [byte[]]$original.Clone()
        $changed[0] = $changed[0] -bxor 1
        if ((Get-FileHash -LiteralPath $local).Hash -cne $expectedHash) { throw 'Unexpected initial linked package payload.' }

        # Unlink the checkout projection before writing so the first mutation is copy-only.
        [IO.File]::Delete($local)
        [IO.File]::WriteAllBytes($local, $changed)
        [IO.File]::SetLastWriteTimeUtc($local, $localTimestamp)
        if (!(Invoke-Case 'copied-payload-repair' $build 'Locked npm: (installed|reused)' -MayNeedProjectionRepair)) {
            if (Test-Path -LiteralPath $stamp) { throw 'Unrepaired projection left a success stamp.' }
            [IO.File]::Delete($local)
            Invoke-Case 'copied-payload-retry' $build 'Locked npm: installed'
        }
        if ((Get-FileHash -LiteralPath $local).Hash -cne $expectedHash -or !(Test-Path -LiteralPath $stamp)) {
            throw 'The reinstall did not restore the original linked payload and publish a valid stamp.'
        }

        # Both names are inside the owned scratch scope and may share one physical file.
        [IO.File]::WriteAllBytes($sourceFile, $changed)
        [IO.File]::SetLastWriteTimeUtc($sourceFile, $sourceTimestamp)
        [IO.File]::WriteAllBytes($local, $changed)
        [IO.File]::SetLastWriteTimeUtc($local, $localTimestamp)
        Invoke-Case 'corrupt-nuget-payload' $build 'Locked NuGet cache payload differs' -Failure
        if (Test-Path -LiteralPath $stamp) { throw 'Corrupt NuGet payload left a success stamp.' }

        [IO.File]::WriteAllBytes($sourceFile, $original)
        [IO.File]::SetLastWriteTimeUtc($sourceFile, $sourceTimestamp)
        [IO.File]::Delete($local)
        Invoke-Case 'repaired-nuget-retry' $build 'Locked npm: installed'
        Invoke-Case 'repaired-nuget-reuse' $build 'Locked npm: reused'
        if ((Get-FileHash -LiteralPath $local).Hash -cne $expectedHash -or
            (Get-FileHash -LiteralPath $ownerFile).Hash -cne $ownerHash -or !(Test-Path -LiteralPath $stamp)) {
            throw 'Retry did not validate the original bytes or changed the shared source.'
        }
        $status = 'PASS'
        [ordered]@{ expectedSha256 = $expectedHash; restoredSha256 = (Get-FileHash -LiteralPath $local).Hash;
            sharedBeforeSha256 = $ownerHash; sharedAfterSha256 = (Get-FileHash -LiteralPath $ownerFile).Hash } |
            ConvertTo-Json | Set-Content -LiteralPath (Join-Path $report 'payload.json')
    } finally { Pop-Location }
} finally {
    if ($null -eq $priorPackages) { Remove-Item -LiteralPath Env:NUGET_PACKAGES -ErrorAction SilentlyContinue }
    else { $env:NUGET_PACKAGES = $priorPackages }
    [ordered]@{ sha = $sha; buildProfile = $profile.name; status = $status; steps = $steps.ToArray() } | ConvertTo-Json -Depth 8 |
        Set-Content -LiteralPath (Join-Path $report 'locked-nuget-links.json')
    Remove-QualificationScratch $scratch -AllowOwnedJunctions
}
