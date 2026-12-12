function Get-WhmsBuildProfile([string]$Name = 'Default') {
    if ($Name -cnotin 'Default', 'LaptopWinX64') {
        throw "Unknown build profile '$Name'. Choose Default or LaptopWinX64."
    }
    $laptop = $Name -ceq 'LaptopWinX64'
    [ordered]@{
        name = $Name
        configuration = 'Release'
        targetFramework = 'net10.0'
        targetRuntimeIdentifier = $(if ($laptop) { 'win-x64' } else { '' })
        selfContained = $false
        lockFilePath = $(if ($laptop) { 'src/MyWHMS.Web/packages.laptop-win-x64.lock.json' } else { 'src/MyWHMS.Web/packages.lock.json' })
    }
}

function Get-WhmsProfileLockIdentity([string]$Repository, [string]$SourceSha, [System.Collections.IDictionary]$Profile) {
    if ($SourceSha -cnotmatch '^[0-9a-f]{40}$') { throw 'A full source commit SHA is required for profile lock selection.' }
    $path = $Profile.lockFilePath
    # Hash raw Git blob bytes so the identity agrees with a source archive on either platform.
    $git = (Get-Command git -CommandType Application -TotalCount 1).Source
    $start = [Diagnostics.ProcessStartInfo]::new($git)
    $start.WorkingDirectory = $Repository
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($argument in 'cat-file', 'blob', "${SourceSha}:$path") { $start.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($start)
    try {
        $stderr = $process.StandardError.ReadToEndAsync()
        $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($process.StandardOutput.BaseStream)).ToLowerInvariant()
        $process.WaitForExit()
        $null = $stderr.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) { throw "Source $SourceSha has no committed $($Profile.name) lock at '$path'." }
        [ordered]@{ sourceSha = $SourceSha; path = $path; sha256 = $hash }
    } finally { $process.Dispose() }
}

function Get-WhmsBuildProfileProperties([System.Collections.IDictionary]$Profile, [string]$SourceDirectory) {
    if ($Profile.name -ceq 'Default') { return }
    "-p:Configuration=$($Profile.configuration)"
    "-p:TargetFramework=$($Profile.targetFramework)"
    "-p:RuntimeIdentifier=$($Profile.targetRuntimeIdentifier)"
    '-p:SelfContained=false'
    "-p:NuGetLockFilePath=$(Join-Path $SourceDirectory $Profile.lockFilePath)"
    '-p:BaseIntermediateOutputPath=obj/'
    $state = Join-Path $SourceDirectory 'src/MyWHMS.Web/obj/whms-laptop-win-x64'
    "-p:MSBuildProjectExtensionsPath=$state/"
    "-p:ProjectAssetsFile=$(Join-Path $state 'project.assets.json')"
}

function Resolve-WhmsMSBuildPath([string]$Path, [string]$ProjectDirectory) {
    # MSBuild property values can contain Windows separators even on Unix.
    if (!$IsWindows) { $Path = $Path.Replace('\', '/') }
    [IO.Path]::GetFullPath($Path, $ProjectDirectory)
}

function Read-WhmsProfileAssets([string]$AssetsFile, [string]$LockFile, [string]$Target, [string]$ExpectedProject) {
    if (!(Test-Path -LiteralPath $AssetsFile -PathType Leaf)) {
        throw "Missing assets for $Target. Run the matching locked restore first."
    }
    $assets = Get-Content -LiteralPath $AssetsFile -Raw | ConvertFrom-Json -AsHashtable
    $targets = $assets.targets
    $framework = $Target.Split('/')[0]
    $lock = (Get-Content -LiteralPath $LockFile -Raw | ConvertFrom-Json -AsHashtable).dependencies
    if (!$targets[$Target] -or !$lock[$framework] -or ($Target.Contains('/') -and !$lock[$Target])) {
        throw "The restored target graph and selected lock must contain $Target. Run the matching locked restore first."
    }
    $restore = $assets.project.restore
    $restoreLock = $restore.restoreLockProperties['nuGetLockFilePath']
    if (!$restoreLock) { $restoreLock = Join-Path (Split-Path -Parent $restore.projectPath) 'packages.lock.json' }
    $comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    if (![IO.Path]::GetFullPath($AssetsFile).Equals([IO.Path]::GetFullPath((Join-Path $restore.outputPath 'project.assets.json')), $comparison) -or
        ($ExpectedProject -and ![IO.Path]::GetFullPath($ExpectedProject).Equals([IO.Path]::GetFullPath($restore.projectPath), $comparison))) {
        throw 'The assets file does not match its recorded restore directory or expected project.'
    }
    if (![IO.Path]::GetFullPath($restoreLock).Equals([IO.Path]::GetFullPath($LockFile), $comparison) -or
        ($Target.Contains('/') -and !$restore.restoreLockProperties.restoreLockedMode) -or
        (!$Target.Contains('/') -and @($targets.Keys -like "$framework/*").Count)) {
        throw "Restore state differs from the selected lock or target graph for $Target. Run the matching locked restore first."
    }

    $packages = @{}
    foreach ($layer in @($framework, $Target) | Select-Object -Unique) {
        foreach ($id in $lock[$layer].Keys) { $packages[$id] = $lock[$layer][$id] }
    }
    $resolved = @($targets[$Target].Keys | Where-Object { $assets.libraries[$_].type -ceq 'package' })
    if ($resolved.Count -ne $packages.Count) { throw "Locked package inventory differs for $Target." }
    foreach ($entry in $resolved) {
        $id, $version = $entry.Split('/', 2)
        if (!$packages[$id] -or $packages[$id].resolved -cne $version -or
            $assets.libraries[$entry].sha512 -cne $packages[$id].contentHash) {
            throw "NuGet assets differ from the selected lock for $id in $Target."
        }
    }
    $assets
}

function Read-WhmsPublishedTarget([string]$Directory, [System.Collections.IDictionary]$Profile) {
    $deps = Get-Content -LiteralPath (Join-Path $Directory 'MyWHMS.Web.deps.json') -Raw | ConvertFrom-Json -AsHashtable
    $tfm = $Profile.targetFramework.Substring('net'.Length)
    $expect = ".NETCoreApp,Version=v$tfm"
    if ($Profile.targetRuntimeIdentifier) { $expect += '/' + $Profile.targetRuntimeIdentifier }
    if ($deps.runtimeTarget.name -cne $expect -or !($deps.targets[$expect].Keys -clike 'MyWHMS.Web/*')) {
        throw "Output in '$Directory' lacks the observed $expect application target for $($Profile.name)."
    }
    $nativeAssets = @(foreach ($library in $deps.targets[$expect].Values) {
        if ($library['native']) { $library['native'].Keys }
        if ($library['runtimeTargets']) {
            foreach ($asset in $library['runtimeTargets'].GetEnumerator()) {
                if ($asset.Value.assetType -ceq 'native') { $asset.Key }
            }
        }
    })
    if ($Profile.targetRuntimeIdentifier) {
        foreach ($asset in $nativeAssets) {
            if ($asset -cnotlike "runtimes/$($Profile.targetRuntimeIdentifier)/native/*") {
                throw "The $($Profile.name) publication has a foreign native asset: $asset."
            }
            if ($asset -clike '*.dll' -and !(Test-Path -LiteralPath (Join-Path $Directory ([IO.Path]::GetFileName($asset))) -PathType Leaf)) {
                throw "The $($Profile.name) publication is missing its selected native asset: $asset."
            }
        }
    }
    [ordered]@{ target = $deps.runtimeTarget.name; nativeAssets = @($nativeAssets | Sort-Object -CaseSensitive) }
}
