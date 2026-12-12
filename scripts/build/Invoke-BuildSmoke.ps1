param(
    [Parameter(Mandatory)][string]$ReportDirectory,
    [switch]$Qualification,
    [string]$BaselineRef,
    [string]$ToolchainSourceRef,
    [string]$ScratchRoot,
    [switch]$RecordPhaseTimings,
    [string]$BuildProfile = 'Default'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ToolchainPins.ps1')
. (Join-Path $PSScriptRoot 'BuildProfiles.ps1')
$profile = Get-WhmsBuildProfile $BuildProfile
$isLaptop = $profile.name -ceq 'LaptopWinX64'
$checkout = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$root = $checkout
$report = [IO.Path]::GetFullPath($ReportDirectory)
[string]$qualificationHead = ''
$scratch = $null
$scratchScope = $null
$buildContext = $null
$originalEnvironment = [Collections.Generic.Dictionary[string,object]]::new(
    $(if ($IsWindows) { [StringComparer]::OrdinalIgnoreCase } else { [StringComparer]::Ordinal }))
if (($BaselineRef -or $ToolchainSourceRef -or $ScratchRoot) -and !$Qualification) {
    throw 'BaselineRef, ToolchainSourceRef and ScratchRoot require Qualification.'
}
if ($Qualification) {
    . (Join-Path $PSScriptRoot 'QualificationBuildIdentity.ps1')
    . (Join-Path $PSScriptRoot 'QualificationStorage.ps1')
    $report = Get-QualificationPlainDirectory $report
    $qualificationHead = if ($BaselineRef) { Resolve-QualificationCommit $checkout $BaselineRef } else { Assert-QualificationHead $checkout }
    if (!$ToolchainSourceRef) { $ToolchainSourceRef = 'HEAD' }
    $manifest = Join-Path $report 'publish-provenance.json'
    if (!$ScratchRoot) { $ScratchRoot = Join-Path ([IO.Path]::GetTempPath()) 'mywhms-q' }
    Assert-QualificationDisjointDirectories @($checkout, $report, $ScratchRoot)
}
[void][IO.Directory]::CreateDirectory($report)
$publish = Join-Path $report 'published'
$buildLogging = @(if ($RecordPhaseTimings) { '-clp:PerformanceSummary' })
$vendorOutputPattern = '(?i)^vendor(/|$)|(^|/)vendor/serenity(/|$)|indotalent|syncfusion|serenity-docs'
$fixtureId = [guid]::NewGuid().ToString('N')
$fixtureFolder = "machine-settings-smoke-$fixtureId"
$fixturePaths = @(
    "appsettings.WhmsSmokeRoot-$fixtureId.machine.json"
    "$fixtureFolder/appsettings.WhmsSmokeNested-$fixtureId.machine.json"
)
$createdFiles = [Collections.Generic.List[string]]::new()
$createdDirectory = $null
$pinReceipt = [ordered]@{ head = $null; status = 'failed'; expected = $null; executable = $null; sdk = $null; installedRuntimes = @(); buildRuntimeOptions = $null; publishRuntimeOptions = $null }
$machineSettings = [ordered]@{
    head = $null
    status = 'ERROR'
    stage = 'setup'
    expected = @{ copyToOutputDirectory = 'Never'; copyToPublishDirectory = 'Never' }
    fixtures = @(foreach ($path in $fixturePaths) {
        [ordered]@{
            path = $path
            contentItemCount = $null
            copyToOutputDirectory = $null
            copyToPublishDirectory = $null
            buildOutputAbsent = $null
            publishInputAbsent = $null
            publishOutputAbsent = $null
        }
    })
    normalAppsettings = [ordered]@{ buildOutputPresent = $null; publishInputPresent = $null; publishOutputPresent = $null }
}

function Assert-NativeSuccess([int]$Code, [string]$Step) {
    if ($Code -ne 0) { throw "$Step failed with exit $Code" }
}

function Get-ArtifactPaths([string]$Directory) {
    Get-ChildItem -LiteralPath $Directory -File -Recurse -Force |
        ForEach-Object { [IO.Path]::GetRelativePath($Directory, $_.FullName) }
}

$timingPath = Join-Path $report 'build-phases.json'
$timing = @{
    active = $null
    phases = [Collections.Generic.List[object]]::new()
    ready = $false
    scratchBeforeCleanup = $null
    scratchAfterCleanup = $null
}

function Initialize-BuildTiming {
    if (!$RecordPhaseTimings) { return }
    try {
        [IO.File]::Open($timingPath, [IO.FileMode]::CreateNew).Dispose()
    } catch [IO.IOException] {
        if (Test-Path -LiteralPath $timingPath) { throw 'Choose a new report directory for build phase timings.' }
        throw
    }
    $timing.ready = $true
    Write-BuildTiming 'RUNNING'
}

function Complete-BuildPhase([string]$Status) {
    if (!$timing.active) { return }
    $active = $timing.active
    $active.clock.Stop()
    $timing.phases.Add([ordered]@{
        name = $active.name
        startedUtc = $active.startedUtc
        endedUtc = [DateTimeOffset]::UtcNow.ToString('o')
        elapsedMilliseconds = $active.clock.Elapsed.TotalMilliseconds
        status = $Status
    })
    $timing.active = $null
}

function Start-BuildPhase([string]$Name) {
    if (!$timing.ready) { return }
    # Reaching the next phase means the previous one returned successfully.
    Complete-BuildPhase 'PASS'
    $timing.active = @{ name = $Name; startedUtc = [DateTimeOffset]::UtcNow.ToString('o'); clock = [Diagnostics.Stopwatch]::StartNew() }
}

function Write-BuildTiming([string]$Status) {
    if (!$timing.ready) { return }
    try {
        [ordered]@{
            schemaVersion = 1
            head = $machineSettings.head
            status = $Status
            phases = $timing.phases.ToArray()
            scratchBeforeCleanup = $timing.scratchBeforeCleanup
            scratchAfterCleanup = $timing.scratchAfterCleanup
        } | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $timingPath -Encoding utf8
    } catch {
        if ($Status -cne 'FAIL') { throw }
        Write-Warning "Could not retain the failed build phase timing receipt: $($_.Exception.Message)" -WarningAction Continue
    }
}

function Get-BuildScratchStorage {
    try { Get-QualificationStorage -Roots @{ temporarySourceBuild = $scratch } -AllowOwnedJunctions temporarySourceBuild }
    catch { @{ status = 'UNAVAILABLE'; logicalBytes = $null; reason = $_.Exception.Message } }
}

if ($RecordPhaseTimings) { . (Join-Path $PSScriptRoot 'QualificationMetrics.ps1') }

$reservation = $null
$scratchCreated = $false
$buildSucceeded = $false
$checksWritten = $false
$cleanupSucceeded = $false
Push-Location $checkout
try {
    if ($Qualification) {
        $reservation = [IO.FileStream]::new((Join-Path $report 'qualification.lock'),
            [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None, 4096, [IO.FileOptions]::DeleteOnClose)
        if ((Test-Path -LiteralPath $manifest) -or (Test-Path -LiteralPath $publish)) {
            $reservation.Dispose()
            $reservation = $null
            throw 'Qualification requires a fresh publish location. Choose a new report directory.'
        }
        $machineSettings.head = $qualificationHead
        Initialize-BuildTiming
        Start-BuildPhase 'source-export'
        $buildContext = Get-QualificationBuildIdentity @{
            Repository = $checkout; SourceRef = $qualificationHead; ToolchainSourceRef = $ToolchainSourceRef; Configuration = 'Release'
            BuildProfile = $BuildProfile
        }
        $scratchScope = New-QualificationScratch $ScratchRoot
        $scratch = $scratchScope.path
        $scratchCreated = $true
        $root = Join-Path $scratch 'source'
        $tempNames = @('TEMP', 'TMP') + @(if (!$IsWindows) { 'TMPDIR' })
        foreach ($name in $tempNames) {
            $originalEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
            [Environment]::SetEnvironmentVariable($name, $scratch)
        }
        # Ambient preferences are useful for quick builds. Verified publishes
        # use the committed npm configuration and keep only the download cache.
        foreach ($entry in Get-ChildItem Env:) {
            if ($entry.Name -match '^(npm_config_(?!cache$).*|NODE_OPTIONS|NODE_PATH|NODE_ENV|ESBUILD_BINARY_PATH)$') {
                $originalEnvironment[$entry.Name] = $entry.Value
                Remove-Item -LiteralPath "Env:$($entry.Name)"
            }
        }
        foreach ($scope in 'user', 'global') {
            $name = "NPM_CONFIG_${scope}CONFIG".ToUpperInvariant()
            if (!$originalEnvironment.ContainsKey($name)) { $originalEnvironment[$name] = [Environment]::GetEnvironmentVariable($name) }
            $configFile = Join-Path $scratch "$scope.npmrc"
            [IO.File]::WriteAllText($configFile, '')
            [Environment]::SetEnvironmentVariable($name, $configFile)
        }
        Export-QualificationSource $checkout $qualificationHead $root
        $buildContext.sourceArchiveSha256 = (Get-FileHash -LiteralPath "$root.tar").Hash
        Set-QualificationBuildOverlay $checkout $root $buildContext
        foreach ($isolationFile in $buildContext.inputs.buildProperties.isolationFiles) {
            $boundary = Join-Path $root $isolationFile.path
            $stream = [IO.File]::Open($boundary, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
            try { $stream.Write([Text.Encoding]::UTF8.GetBytes($isolationFile.content)) }
            finally { $stream.Dispose() }
        }
        Set-Location -LiteralPath $root
    } else {
        $machineSettings.head = git rev-parse --verify HEAD
        Assert-NativeSuccess $LASTEXITCODE 'Resolve source revision'
        Initialize-BuildTiming
    }
    $app = Join-Path $root 'src/MyWHMS.Web'
    $project = Join-Path $app 'MyWHMS.Web.csproj'
    $solution = Join-Path $root 'MyWHMS.slnx'
    $phaseProperties = @(Get-WhmsBuildProfileProperties $profile $root)
    $buildEntry = if ($isLaptop) { $project } else { $solution }
    $selectedLock = Join-Path $root $profile.lockFilePath
    $selectedLockHash = (Get-FileHash -LiteralPath $selectedLock).Hash.ToLowerInvariant()
    if ($buildContext -and $selectedLockHash -cne $buildContext.inputs.profileLock.sha256) {
        throw 'Exported lock differs from the selected committed source lock.'
    }
    $target = $profile.targetFramework
    if ($isLaptop) { $target += '/' + $profile.targetRuntimeIdentifier }
    $buildScripts = Join-Path $root 'scripts/build'
    $targets = Join-Path $buildScripts 'VendorIsolation.targets'
    $properties = @("-p:CustomAfterMicrosoftCommonTargets=$targets", "-p:MyWhmsVendorAuditPath=$report", '-p:SkipTSBuild=false')
    $vendorDirectory = (Join-Path $root 'vendor').Replace('\', '/')
    $vendorRootPattern = '(?i)^' + [regex]::Escape($vendorDirectory) + '(/|$)'

    Start-BuildPhase 'toolchain-check'
    $pinReceipt.head = $machineSettings.head
    $pins = Get-WhmsToolchainPins $root
    $pinReceipt.expected = $pins
    if ($Qualification -or $isLaptop) { Assert-QualificationToolchainEnvironment }
    $dotnet = (Get-Command dotnet -CommandType Application -TotalCount 1).Source
    $pinReceipt.executable = $dotnet
    $pinReceipt.sdk = & $dotnet --version
    Assert-NativeSuccess $LASTEXITCODE 'Resolve pinned .NET SDK'
    if ($pinReceipt.sdk -cne $pins.sdk) { throw "Use exact SDK $($pins.sdk)." }
    $pinReceipt.installedRuntimes = @(& $dotnet --list-runtimes)
    Assert-NativeSuccess $LASTEXITCODE 'List installed .NET runtimes'
    foreach ($framework in 'Microsoft.NETCore.App', 'Microsoft.AspNetCore.App') {
        if (!($pinReceipt.installedRuntimes -cmatch "^$([regex]::Escape($framework)) $([regex]::Escape($pins.runtime)) \[")) {
            throw "Install exact $framework runtime $($pins.runtime)."
        }
    }
    if ($isLaptop) {
        foreach ($name in 'ProjectAssetsFile', 'MSBuildProjectExtensionsPath', 'NuGetLockFilePath') {
            if ([Environment]::GetEnvironmentVariable($name)) {
                throw "LaptopWinX64 rejects ambient $name. Remove it from this process before running the profile."
            }
        }
        $dotnetInfo = & $dotnet --info
        Assert-NativeSuccess $LASTEXITCODE 'Observe .NET host architecture'
        if (!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64' -or
            [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'X64' -or
            !($dotnetInfo -match '^\s*Architecture:\s*x64\s*$')) {
            throw 'LaptopWinX64 qualification requires Windows x64, x64 PowerShell and an x64 dotnet host.'
        }
        $dotnetInfo | Set-Content -LiteralPath (Join-Path $report 'dotnet-info.txt')
    }

    Start-BuildPhase 'machine-settings-fixtures'
    $directory = New-Item -ItemType Directory -Path (Join-Path $app $fixtureFolder)
    $createdDirectory = $directory.FullName
    $fixtureBytes = [Text.Encoding]::UTF8.GetBytes('{}')
    foreach ($fixture in $machineSettings.fixtures) {
        $path = Join-Path $app $fixture.path
        $file = [IO.File]::Open($path, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
        $createdFiles.Add($path)
        try { $file.Write($fixtureBytes, 0, $fixtureBytes.Length) } finally { $file.Dispose() }
    }

    $machineSettings.stage = 'restore'
    Start-BuildPhase 'node-toolchain-check'
    $package = Get-Content -Raw -LiteralPath (Join-Path $app 'package.json') | ConvertFrom-Json
    $expectedNode = (Get-Content -Raw -LiteralPath '.node-version').Trim()
    $actualNode = node --version
    Assert-NativeSuccess $LASTEXITCODE 'Resolve pinned Node'
    $actualNpm = npm --version
    Assert-NativeSuccess $LASTEXITCODE 'Resolve pinned npm'
    if ($actualNode -cne "v$expectedNode" -or $actualNpm -cne $package.engines.npm) {
        throw "Use Node $expectedNode and npm $($package.engines.npm)"
    }
    if ($buildContext) {
        $buildContext.observedToolchain = [ordered]@{
            dotnetExecutable = $dotnet; sdk = $pinReceipt.sdk; installedRuntimes = $pinReceipt.installedRuntimes
            node = $actualNode; npm = $actualNpm
        }
    }

    Start-BuildPhase 'locked-restore'
    $nugetArguments = @(if ($Qualification) { '--configfile'; Join-Path $root 'NuGet.Config' })
    & $dotnet restore $buildEntry --locked-mode @nugetArguments @phaseProperties
    Assert-NativeSuccess $LASTEXITCODE 'NuGet restore'
    $machineSettings.stage = 'evaluate-content'
    Start-BuildPhase 'msbuild-evaluation'
    $items = & $dotnet msbuild $project -nologo -p:Configuration=Release @phaseProperties `
        '-getProperty:Configuration,TargetFramework,RuntimeIdentifier,SelfContained,NuGetLockFilePath,OutputPath,IntermediateOutputPath,ProjectAssetsFile,MSBuildProjectExtensionsPath' `
        '-getItem:Compile,Content,None,EmbeddedResource,AdditionalFiles,ProjectReference'
    Assert-NativeSuccess $LASTEXITCODE 'MSBuild evaluation'
    $items | Set-Content -Encoding utf8 (Join-Path $report 'evaluated-inputs.json')
    $evaluated = $items | Out-String | ConvertFrom-Json
    $effective = $evaluated.Properties
    if ($effective.Configuration -cne $profile.configuration -or $effective.TargetFramework -cne $profile.targetFramework -or
        $effective.RuntimeIdentifier -cne $profile.targetRuntimeIdentifier -or $effective.SelfContained -ne 'false' -or
        ($isLaptop -and $effective.NuGetLockFilePath -cne $selectedLock)) {
        throw "Effective MSBuild properties differ from $BuildProfile."
    }
    $build = [IO.Path]::GetFullPath($effective.OutputPath, $app)
    $intermediate = [IO.Path]::GetFullPath($effective.IntermediateOutputPath, $app)
    $assetsPath = [IO.Path]::GetFullPath($effective.ProjectAssetsFile, $app)
    $restoreState = [IO.Path]::GetFullPath($effective.MSBuildProjectExtensionsPath, $app)
    if ($isLaptop -and (![IO.Path]::GetFullPath((Join-Path $app 'obj/whms-laptop-win-x64')).Equals(
        [IO.Path]::TrimEndingDirectorySeparator($restoreState), [StringComparison]::OrdinalIgnoreCase) -or
        $assetsPath -ine (Join-Path $restoreState 'project.assets.json'))) {
        throw 'LaptopWinX64 did not evaluate the requested isolated restore directory and assets file.'
    }
    $assets = Read-WhmsProfileAssets $assetsPath $selectedLock $target $project
    $restoreHash = (Get-FileHash -LiteralPath $assetsPath).Hash
    foreach ($fixture in $machineSettings.fixtures) {
        $path = [IO.Path]::GetFullPath((Join-Path $app $fixture.path))
        $content = @($evaluated.Items.Content | Where-Object FullPath -eq $path)
        $fixture.contentItemCount = $content.Count
        if ($content.Count -eq 1) {
            $fixture.copyToOutputDirectory = $content[0].CopyToOutputDirectory
            $fixture.copyToPublishDirectory = $content[0].CopyToPublishDirectory
        }
    }
    foreach ($group in $evaluated.Items.PSObject.Properties) {
        $vendorItems = $group.Value | Where-Object {
            ([string]$_.FullPath).Replace('\', '/') -match $vendorRootPattern -or
            ([string]$_.DefiningProjectFullPath).Replace('\', '/') -match $vendorRootPattern
        }
        if ($vendorItems) { throw "Vendor path in evaluated $($group.Name) items" }
    }

    Start-BuildPhase 'generator-failure-probe'
    $generatorArguments = @{ ProjectPath = $project }
    if ($isLaptop) { $generatorArguments.ProfileProperties = $phaseProperties }
    & (Join-Path $buildScripts 'Test-ReleaseGeneratorFailure.ps1') @generatorArguments
    $machineSettings.stage = 'build'
    Start-BuildPhase 'release-build'
    & $dotnet build $buildEntry -c Release --no-restore --tl:off @phaseProperties @properties @buildLogging
    Assert-NativeSuccess $LASTEXITCODE 'Release build'
    $incrementalState = Join-Path $intermediate 'whms-build'
    if (Test-Path -LiteralPath (Join-Path $buildScripts 'IncrementalBuild.targets')) {
        $incrementalReport = New-Item -ItemType Directory -Path (Join-Path $report 'incremental-build') -Force
        foreach ($phase in 'mvct', 'servertypings', 'bundle', 'complete') {
            Copy-Item -LiteralPath (Join-Path $incrementalState "$phase.json") -Destination $incrementalReport.FullName
        }
        Copy-Item -LiteralPath (Join-Path $app 'node_modules/.whms-locked-npm.json') -Destination $incrementalReport.FullName
    }
    $pinReceipt.buildRuntimeOptions = Read-WhmsPinnedRuntimeConfig $build $pins
    $buildTarget = Read-WhmsPublishedTarget $build $profile
    $buildOutput = @(Get-ArtifactPaths $build)
    $buildOutput | Set-Content -Encoding utf8 (Join-Path $report 'build-outputs.txt')
    foreach ($fixture in $machineSettings.fixtures) {
        $fixture.buildOutputAbsent = -not ($buildOutput -match [regex]::Escape([IO.Path]::GetFileName($fixture.path)))
    }
    $machineSettings.normalAppsettings.buildOutputPresent = $buildOutput -contains 'appsettings.json'

    $machineSettings.stage = 'typecheck'
    Start-BuildPhase 'typescript-validation'
    $typeScriptArguments = @{ ProjectPath = $project; ListFiles = $true }
    if ($isLaptop) { $typeScriptArguments.AssetsFile = $assetsPath }
    & (Join-Path $buildScripts 'Test-TypeScript.ps1') @typeScriptArguments |
        Set-Content -Encoding utf8 (Join-Path $report 'typescript-compiler.txt')

    $machineSettings.stage = 'publish'
    Start-BuildPhase 'publish'
    $assets = Read-WhmsProfileAssets $assetsPath $selectedLock $target $project
    if (($isLaptop -and (Get-FileHash -LiteralPath $assetsPath).Hash -cne $restoreHash) -or
        (Get-FileHash -LiteralPath $selectedLock).Hash.ToLowerInvariant() -cne $selectedLockHash) {
        throw 'The selected locked restore changed during build or nested frontend activity.'
    }
    & $dotnet publish $project -c Release --no-build --no-restore --tl:off -o $publish @phaseProperties @properties
    Assert-NativeSuccess $LASTEXITCODE 'Release publish'
    $pinReceipt.publishRuntimeOptions = Read-WhmsPinnedRuntimeConfig $publish $pins
    $publishTarget = Read-WhmsPublishedTarget $publish $profile
    $profileObservation = [ordered]@{
        configuration = $effective.Configuration; targetFramework = $effective.TargetFramework
        targetRuntimeIdentifier = $effective.RuntimeIdentifier; selfContained = $false
        lockFilePath = $profile.lockFilePath; lockSha256 = $selectedLockHash
        outputPath = $build; intermediateOutputPath = $intermediate; projectAssetsFile = $assetsPath
        restoreStateDirectory = $restoreState
        restoredAssetsSha256 = $restoreHash; finalAssetsSha256 = (Get-FileHash -LiteralPath $assetsPath).Hash
        buildDepsTarget = $buildTarget.target; publishDepsTarget = $publishTarget.target
        publishNativeAssets = $publishTarget.nativeAssets
    }
    $profileObservation | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $report 'build-profile.json')
    $resolvedPackages = @(foreach ($key in ($assets.targets[$target].Keys | Sort-Object -CaseSensitive)) {
        if ($assets.libraries[$key].type -ceq 'package') {
            [ordered]@{ package = $key; contentHash = $assets.libraries[$key].sha512 }
        }
    })
    [ordered]@{ target = $target; assetsSha256 = $profileObservation.finalAssetsSha256; packages = $resolvedPackages } |
        ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $report 'restored-packages.json')
    if ($buildContext) { $buildContext.observedProfile = $profileObservation }
    $publishInputs = Get-Content -LiteralPath (Join-Path $report 'publish.txt')
    $publishOutput = @(Get-ArtifactPaths $publish)
    $publishOutput | Set-Content -Encoding utf8 (Join-Path $report 'publish-outputs.txt')
    foreach ($fixture in $machineSettings.fixtures) {
        $pattern = [regex]::Escape([IO.Path]::GetFileName($fixture.path))
        $fixture.publishInputAbsent = -not ($publishInputs -match $pattern)
        $fixture.publishOutputAbsent = -not ($publishOutput -match $pattern)
    }
    $machineSettings.normalAppsettings.publishInputPresent = [bool]($publishInputs -match '\|appsettings\.json$')
    $machineSettings.normalAppsettings.publishOutputPresent = $publishOutput -contains 'appsettings.json'

    $machineSettings.stage = 'assert'
    Start-BuildPhase 'input-audit'
    $failedFixtures = $machineSettings.fixtures | Where-Object {
        $_.contentItemCount -ne 1 -or
        $_.copyToOutputDirectory -ne $machineSettings.expected.copyToOutputDirectory -or
        $_.copyToPublishDirectory -ne $machineSettings.expected.copyToPublishDirectory -or
        -not ($_.buildOutputAbsent -and $_.publishInputAbsent -and $_.publishOutputAbsent)
    }
    if ($failedFixtures -or $machineSettings.normalAppsettings.Values -contains $false) {
        $machineSettings.status = 'FAIL'
        throw 'Machine-local configuration exclusion failed. See machine-settings.json.'
    }
    $machineSettings.status = 'PASS'
    $machineSettings.stage = 'complete'
    'Build and publish excluded both synthetic machine-local settings files and retained appsettings.json.'

    $allowedInputs = if ($Qualification) {
        $dotnetRoot = Split-Path -Parent $dotnet
        $roots = @($root, (Join-Path $dotnetRoot 'sdk'), (Join-Path $dotnetRoot 'packs')) + @($assets.packageFolders.Keys)
        '^(?:' + (($roots | ForEach-Object { [regex]::Escape([IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($_)).Replace('\', '/') + '/') }) -join '|') + ')'
    }
    foreach ($name in 'compiler.txt','typescript.txt','typescript-compiler.txt','publish.txt') {
        $paths = @(Get-Content -LiteralPath (Join-Path $report $name))
        if ($paths.Count -eq 0 -or ($paths.Replace('\', '/') -match $vendorRootPattern)) {
            throw "Empty or vendor-containing audit report: $name"
        }
        if ($allowedInputs) {
            foreach ($line in $paths) {
                $inputPath = $line.Split('|', 2)[0]
                if (![IO.Path]::IsPathFullyQualified($inputPath) -or [IO.Path]::GetFullPath($inputPath).Replace('\', '/') -notmatch $allowedInputs) {
                    throw "Build input is outside the export, selected SDK, packs and locked NuGet caches: $inputPath."
                }
            }
        }
        "$name - $($paths.Count) records, 0 vendor paths"
    }

    $artifactPaths = [ordered]@{
        $build = $buildOutput
        $publish = $publishOutput
    }
    foreach ($directory in $artifactPaths.Keys) {
        $output = $artifactPaths[$directory]
        if ($output.Count -eq 0 -or ($output.Replace('\', '/') -match $vendorOutputPattern)) {
            throw "Empty or vendor-containing output: $directory"
        }
        if ($output -match '(?i)(^|[\\/])appsettings[^\\/]*\.machine\.json$') {
            throw "Machine-local configuration found in output: $directory"
        }
        $deps = Get-Content -Raw -LiteralPath (Join-Path $directory 'MyWHMS.Web.deps.json') | ConvertFrom-Json
        $projects = @($deps.libraries.PSObject.Properties | Where-Object { $_.Value.type -eq 'project' } |
            ForEach-Object Name)
        if ($projects.Count -ne 1 -or $projects[0] -notlike 'MyWHMS.Web/*') {
            throw "Unexpected project dependencies in $directory"
        }
        "$directory - $($output.Count) files, runtime project $($projects[0])"
    }

    $modules = @(Get-ChildItem -LiteralPath (Join-Path $publish 'wwwroot/esm') -File -Recurse -Filter '*.js')
    if ($modules.Count -eq 0) { throw 'Publish is missing application ES modules' }
    "Published ES modules: $($modules.Count)"

    $trackedOutputs = @('src/MyWHMS.Web/Imports', 'src/MyWHMS.Web/Modules/ServerTypes', 'src/MyWHMS.Web/package-lock.json', 'src/MyWHMS.Web/packages.lock.json',
        'src/MyWHMS.Web/packages.laptop-win-x64.lock.json')
    if ($Qualification) {
        # A temporary index compares the archived build tree against its exact commit.
        $previousIndex = $env:GIT_INDEX_FILE
        $env:GIT_INDEX_FILE = Join-Path $scratch 'source.index'
        try {
            $archiveGit = @('-C', $checkout, '-c', 'core.autocrlf=false', "--work-tree=$root")
            git @archiveGit read-tree $qualificationHead
            Assert-NativeSuccess $LASTEXITCODE 'Load qualification revision index'
            # The temporary index already represents the archived SHA. Compare the
            # build tree to that index without comparing the index to the live HEAD.
            $allowedEdits = @($buildContext.inputs.overlay.edits | ForEach-Object { ":(exclude,top)$($_.path)" })
            $drift = @(git @archiveGit diff --name-status -- . ':(exclude,top)docs' ':(exclude,top)vendor' @allowedEdits)
            Assert-NativeSuccess $LASTEXITCODE 'Tracked qualified source and dependency lock audit'
            $drift += @(git @archiveGit ls-files --others --exclude-standard -- @trackedOutputs)
            Assert-NativeSuccess $LASTEXITCODE 'Untracked generated source audit'
            Assert-QualificationOverlay $root $buildContext
        } finally { $env:GIT_INDEX_FILE = $previousIndex }
    } else {
        $drift = git status --porcelain=v1 --untracked-files=all -- @trackedOutputs
        Assert-NativeSuccess $LASTEXITCODE 'Generated source and dependency lock audit'
    }
    if ($drift) { throw "Tracked source, generated source or dependency lock drift:`n$($drift -join "`n")" }
    'Generated sources and dependency locks match the checkout.'
    if ($buildContext) {
        $buildContext.observedToolchain.buildRuntimeOptions = $pinReceipt.buildRuntimeOptions
        $buildContext.observedToolchain.publishRuntimeOptions = $pinReceipt.publishRuntimeOptions
    }
    $pinReceipt.status = 'passed'
    Complete-BuildPhase 'PASS'
    $buildSucceeded = $true
} catch {
    if ($Qualification -and $reservation -and (!$RecordPhaseTimings -or $timing.ready)) {
        [ordered]@{ head = $qualificationHead; message = $_.Exception.Message; phase = $timing.active.name } |
            ConvertTo-Json | Set-Content -LiteralPath (Join-Path $report 'build-failure.json')
    }
    throw
} finally {
    Complete-BuildPhase 'FAIL'
    try {
        if ((!$Qualification -or $reservation) -and (!$RecordPhaseTimings -or $timing.ready)) {
            $machineSettings | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 (Join-Path $report 'machine-settings.json')
            $pinReceipt | ConvertTo-Json -Depth 10 | Set-Content -Encoding utf8 (Join-Path $report 'toolchain-pins.json')
        }
        $checksWritten = $true
    } finally {
        if ($RecordPhaseTimings -and $timing.ready -and $scratchCreated) { $timing.scratchBeforeCleanup = Get-BuildScratchStorage }
        Start-BuildPhase $(if ($scratchCreated) { 'scratch-cleanup' } else { 'fixture-cleanup' })
        $cleanupError = $null
        try {
            try {
                foreach ($path in $createdFiles) { [IO.File]::Delete($path) }
                if ($createdDirectory) { [IO.Directory]::Delete($createdDirectory) }
            } finally {
                try {
                    Pop-Location
                    if ($scratchCreated) { Remove-QualificationScratch $scratchScope -AllowOwnedJunctions }
                } finally {
                    foreach ($name in $originalEnvironment.Keys) {
                        if ($null -eq $originalEnvironment[$name]) {
                            Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue
                        } else {
                            [Environment]::SetEnvironmentVariable($name, $originalEnvironment[$name])
                        }
                    }
                    if ($reservation) { $reservation.Dispose() }
                }
            }
            $cleanupSucceeded = $true
        } catch {
            $cleanupError = $_.Exception.Message
            throw
        } finally {
            Complete-BuildPhase $(if ($cleanupSucceeded) { 'PASS' } else { 'FAIL' })
            if ($scratchCreated) {
                $timing.scratchAfterCleanup = Get-BuildScratchStorage
                [ordered]@{
                    head = $qualificationHead; path = $scratch; cleaned = $cleanupSucceeded
                    error = $cleanupError; retained = $timing.scratchAfterCleanup
                } | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $report 'scratch-cleanup.json')
            }
            if (!$buildSucceeded -or !$checksWritten -or !$cleanupSucceeded) { Write-BuildTiming 'FAIL' }
        }
    }
}
if ($Qualification) {
    $provenanceSucceeded = $false
    Start-BuildPhase 'publish-provenance'
    try {
        if (!$BaselineRef) { $null = Assert-QualificationHead $checkout $qualificationHead }
        Write-PublishProvenance $manifest $qualificationHead $publish $buildContext
        "Qualification publish manifest: $manifest"
        $provenanceSucceeded = $true
    } finally {
        $status = if ($provenanceSucceeded) { 'PASS' } else { 'FAIL' }
        Complete-BuildPhase $status
        Write-BuildTiming $status
    }
} else {
    Write-BuildTiming 'PASS'
}
