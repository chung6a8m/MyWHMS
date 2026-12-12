. (Join-Path $PSScriptRoot 'BuildProfiles.ps1')

function Assert-QualificationHead([string]$Repository, [string]$ExpectedHead) {
    $head = git -C $Repository rev-parse --verify HEAD
    if ($LASTEXITCODE -ne 0 -or !$head) { throw 'Could not resolve qualification HEAD.' }
    if ($ExpectedHead -and $head -cne $ExpectedHead) { throw "Qualification HEAD changed from $ExpectedHead to $head." }

    $dirty = git -C $Repository status --porcelain=v1 --untracked-files=all -- . ':(exclude,top)docs' ':(exclude,top)vendor'
    if ($LASTEXITCODE -ne 0) { throw 'Could not check the qualification inputs.' }
    if ($dirty) { throw "Qualification inputs differ from HEAD $head.`n$($dirty -join "`n")" }
    $head
}

function Export-QualificationSource([string]$Repository, [string]$Head, [string]$Destination) {
    # Only committed inputs enter the build and test snapshot, including root-level build settings.
    $archive = "$Destination.tar"
    $null = New-Item -ItemType Directory -Path $Destination
    git -C $Repository -c core.autocrlf=false -c core.eol=lf archive --format=tar "--output=$archive" $Head -- . ':(exclude,top)docs' ':(exclude,top)vendor'
    if ($LASTEXITCODE -ne 0) { throw 'Could not archive the qualification source.' }
    tar -xf $archive -C $Destination
    if ($LASTEXITCODE -ne 0) { throw 'Could not extract the qualification source.' }
}

function Get-QualificationValueHash($Value) {
    $json = ConvertTo-Json -InputObject $Value -Depth 32 -Compress
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($json))).ToLowerInvariant()
}

function Get-QualificationPlainDirectory([string]$Path, [switch]$Existing) {
    $full = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($Path))
    if ($Existing -and ![IO.Directory]::Exists($full)) { throw "Directory is missing at $full." }
    for ($parent = [IO.DirectoryInfo]::new($full); $parent; $parent = $parent.Parent) {
        try { $attributes = [IO.File]::GetAttributes($parent.FullName) }
        catch [IO.FileNotFoundException], [IO.DirectoryNotFoundException] { continue }
        if (!($attributes -band [IO.FileAttributes]::Directory) -or ($attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Expected a regular directory, without linked path components, at $($parent.FullName)."
        }
    }
    $full
}

function Get-QualificationPlainFile([string]$Path) {
    $null = Get-QualificationPlainDirectory (Split-Path -Parent $Path) -Existing
    $item = Get-Item -LiteralPath $Path -Force -ErrorAction Stop
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $item.LinkType) {
        throw "Expected a regular file, without links, at $Path."
    }
    $item.FullName
}

function Get-PublishInventory([string]$Directory) {
    $plain = Get-QualificationPlainDirectory $Directory -Existing
    $directoryItem = [IO.DirectoryInfo]::new($plain)
    $files = [Collections.Generic.SortedDictionary[string, string]]::new([StringComparer]::Ordinal)
    $remaining = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
    $remaining.Push($directoryItem)
    while ($remaining.Count) {
        foreach ($item in (Get-ChildItem -LiteralPath $remaining.Pop().FullName -Force)) {
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or (!$item.PSIsContainer -and $item.LinkType)) {
                throw "Publish contains a linked file or directory at $($item.FullName)."
            }
            if ($item.PSIsContainer) {
                $remaining.Push($item)
            } else {
                if ($item.Name -like 'appsettings*.machine.json') { throw 'Publish contains machine-local configuration.' }
                $relative = [IO.Path]::GetRelativePath($directoryItem.FullName, $item.FullName).Replace([IO.Path]::DirectorySeparatorChar, '/')
                $files.Add($relative, (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash)
            }
        }
    }
    foreach ($entry in $files.GetEnumerator()) {
        [ordered]@{ path = $entry.Key; sha256 = $entry.Value }
    }
}

function Assert-QualificationBuildContext([System.Collections.IDictionary]$Actual, [System.Collections.IDictionary]$Expected) {
    if (!$Actual -or $Actual.schemaVersion -cnotin 1, 2 -or $Actual.key -cnotmatch '^[0-9a-f]{64}$' -or
        $Actual.activeToolchainSourceSha -cnotmatch '^[0-9a-f]{40}$' -or !$Actual.inputs -or
        $Actual.inputs.sourceSha -cnotmatch '^[0-9a-f]{40}$' -or $Actual.inputs.sourceTree -cnotmatch '^[0-9a-f]{40}$' -or
        !$Actual.sourceInventory.Count -or (Get-QualificationValueHash $Actual.sourceInventory) -cne $Actual.inputs.sourceInventorySha256 -or
        (Get-QualificationValueHash $Actual.sourceDeclaredPins) -cne (Get-QualificationValueHash $Actual.inputs.sourceDeclaredPins) -or
        (Get-QualificationValueHash $Actual.inputs.overlay) -cne $Actual.inputs.overlaySha256 -or
        (Get-QualificationValueHash $Actual.inputs) -cne $Actual.key) {
        throw 'Invalid qualification effective input context.'
    }
    if ($Actual.schemaVersion -eq 2) {
        $profile = Get-WhmsBuildProfile $Actual.inputs.buildProfile.name
        $lock = $Actual.inputs.profileLock
        if ((Get-QualificationValueHash $profile) -cne (Get-QualificationValueHash $Actual.inputs.buildProfile) -or
            $lock.sourceSha -cne $Actual.inputs.sourceSha -or $lock.path -cne $profile.lockFilePath -or
            $lock.sha256 -cnotmatch '^[0-9a-f]{64}$' -or $lock.path -cnotin $Actual.inputs.dependencyInputs.path -or
            $Actual.inputs.buildDrivers['BuildProfiles.ps1'] -cnotmatch '^[0-9a-f]{64}$') {
            throw 'Invalid qualification build profile or source-specific lock identity.'
        }
    } elseif ($Actual.inputs.Contains('buildProfile') -or $Actual.inputs.Contains('profileLock') -or $Actual.Contains('observedProfile')) {
        throw 'Legacy qualification effective inputs cannot declare a build profile.'
    }
    if ($Expected -and ($Expected.key -cne $Actual.key -or (Get-QualificationValueHash $Expected.inputs) -cne $Actual.key)) {
        throw 'Qualification effective inputs differ from the expected artifact.'
    }
}

function Assert-QualificationPublishProfile([System.Collections.IDictionary]$BuildContext, [string]$Directory) {
    if ($BuildContext.schemaVersion -eq 1) { return }
    $profile = $BuildContext.inputs.buildProfile
    $observed = $BuildContext.observedProfile
    if (!$observed -or $observed.configuration -cne $profile.configuration -or
        $observed.targetFramework -cne $profile.targetFramework -or
        $observed.targetRuntimeIdentifier -cne $profile.targetRuntimeIdentifier -or
        $observed.selfContained -isnot [bool] -or $observed.selfContained -or
        $observed.lockFilePath -cne $profile.lockFilePath -or $observed.lockSha256 -cne $BuildContext.inputs.profileLock.sha256 -or
        $observed.restoredAssetsSha256 -cnotmatch '^[0-9A-F]{64}$' -or $observed.finalAssetsSha256 -cnotmatch '^[0-9A-F]{64}$') {
        throw 'Qualification publish lacks the observed effective profile and selected lock.'
    }
    foreach ($path in 'outputPath', 'intermediateOutputPath', 'projectAssetsFile', 'restoreStateDirectory') {
        if ($observed[$path] -isnot [string] -or ![IO.Path]::IsPathFullyQualified($observed[$path])) {
            throw "Qualification publish lacks the observed effective $path."
        }
    }
    if ($profile.targetRuntimeIdentifier -and (
        $observed.restoredAssetsSha256 -cne $observed.finalAssetsSha256 -or
        $observed.projectAssetsFile -ine (Join-Path $observed.restoreStateDirectory 'project.assets.json') -or
        $observed.outputPath -notmatch '[\\/]win-x64[\\/]?$' -or
        $observed.intermediateOutputPath -notmatch '[\\/]win-x64[\\/]?$' -or
        $observed.projectAssetsFile -notmatch '[\\/]whms-laptop-win-x64[\\/]project\.assets\.json$')) {
        throw 'Laptop publication requires matching RID-specific output and isolated locked restore state.'
    }
    $target = '.NETCoreApp,Version=v' + $profile.targetFramework.Substring('net'.Length)
    if ($profile.targetRuntimeIdentifier) { $target += '/' + $profile.targetRuntimeIdentifier }
    if ($Directory) {
        $published = Read-WhmsPublishedTarget $Directory $profile
        if ((Get-QualificationValueHash $published.nativeAssets) -cne (Get-QualificationValueHash $observed.publishNativeAssets)) {
            throw 'Published native assets differ from the observed deps inventory.'
        }
        $target = $published.target
    }
    if ($observed.buildDepsTarget -cne $target -or $observed.publishDepsTarget -cne $target) {
        throw 'The actual publication differs from the observed build and publish deps target.'
    }
}

function Assert-QualificationBuildObservation([System.Collections.IDictionary]$BuildContext) {
    $observed = $BuildContext.observedToolchain
    $pins = $BuildContext.inputs.pins
    if ($BuildContext.sourceArchiveSha256 -notmatch '^[0-9a-f]{64}$' -or
        $observed.dotnetExecutable -isnot [string] -or !$observed.dotnetExecutable -or
        $observed.sdk -cne $pins.sdk -or $observed.node -cne "v$($BuildContext.inputs.toolVersions.node)" -or
        $observed.npm -cne $BuildContext.inputs.toolVersions.npm) {
        throw 'Qualification publish lacks exact observed SDK, Node or npm build provenance.'
    }
    foreach ($framework in 'Microsoft.NETCore.App', 'Microsoft.AspNetCore.App') {
        if (!($observed.installedRuntimes -cmatch "^$([regex]::Escape($framework)) $([regex]::Escape($pins.runtime)) \[")) {
            throw "Qualification publish lacks observed $framework $($pins.runtime)."
        }
    }
    Assert-WhmsRuntimeOptions $observed.buildRuntimeOptions $pins
    Assert-WhmsRuntimeOptions $observed.publishRuntimeOptions $pins
}

function Write-PublishProvenance([string]$Manifest, [string]$Head, [string]$Directory,
    [System.Collections.IDictionary]$BuildContext) {
    $files = @(Get-PublishInventory $Directory)
    if (!$files.Count) { throw 'Cannot qualify an empty publish.' }
    $payload = [ordered]@{ schemaVersion = 1; head = $Head; files = $files }
    if ($BuildContext) {
        Assert-QualificationBuildContext $BuildContext
        Assert-QualificationBuildObservation $BuildContext
        Assert-QualificationPublishProfile $BuildContext $Directory
        if ($BuildContext.inputs.sourceSha -cne $Head) { throw 'Qualification publish source and effective input context differ.' }
        $payload.schemaVersion = 1 + $BuildContext.schemaVersion
        $payload.buildContext = $BuildContext
    }
    $temporary = "$Manifest.$([guid]::NewGuid().ToString('N')).tmp"
    try {
        [IO.File]::WriteAllText($temporary, ($payload | ConvertTo-Json -Depth 32))
        [IO.File]::Move($temporary, $Manifest)
    } finally { [IO.File]::Delete($temporary) }
}

function Assert-PublishInventory([string]$Directory, [object[]]$Expected) {
    $actual = @(Get-PublishInventory $Directory)
    if ($actual.Count -ne $Expected.Count) {
        throw "Publish fingerprint mismatch in $Directory. Expected $($Expected.Count) files and found $($actual.Count)."
    }
    for ($index = 0; $index -lt $actual.Count; $index++) {
        if ($actual[$index].path -cne $Expected[$index].path -or $actual[$index].sha256 -cne $Expected[$index].sha256) {
            throw "Publish fingerprint mismatch in $Directory at $($actual[$index].path)."
        }
    }
}

function Read-QualifiedPublish([string]$Candidate, [string]$Head, [System.Collections.IDictionary]$ExpectedBuildContext) {
    $manifest = Join-Path (Split-Path -Parent $Candidate) 'publish-provenance.json'
    if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { throw "Qualification publish manifest is missing at $manifest." }
    $bytes = [IO.File]::ReadAllBytes((Get-QualificationPlainFile $manifest))
    $provenance = [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json -AsHashtable
    if ($provenance.schemaVersion -cnotin 1, 2, 3 -or !$provenance.files.Count -or
        ($provenance.schemaVersion -eq 1 -and $provenance.Contains('buildContext'))) {
        throw 'Invalid qualification publish manifest.'
    }
    if ($provenance.head -cne $Head) {
        throw "Publish provenance HEAD mismatch. Expected $Head and found $($provenance.head)."
    }
    if ($provenance.schemaVersion -ge 2) {
        if (!$ExpectedBuildContext) { throw 'A context-bearing qualification publish requires expected effective context.' }
        if ($provenance.buildContext.schemaVersion -ne ($provenance.schemaVersion - 1)) { throw 'Publish manifest and context schemas differ.' }
        Assert-QualificationBuildContext $provenance.buildContext $ExpectedBuildContext
        Assert-QualificationBuildObservation $provenance.buildContext
        if ($provenance.buildContext.inputs.sourceSha -cne $Head) { throw 'Publish provenance HEAD and effective-input source differ.' }
    } elseif ($ExpectedBuildContext) {
        throw 'A version-1 historical publish cannot satisfy the expected effective context.'
    }
    Assert-PublishInventory $Candidate $provenance.files
    if ($provenance.schemaVersion -ge 2) {
        Assert-QualificationPublishProfile $provenance.buildContext $Candidate
        $runtimeOptions = Read-WhmsPinnedRuntimeConfig $Candidate $provenance.buildContext.inputs.pins
        if ((Get-QualificationValueHash $runtimeOptions) -cne (Get-QualificationValueHash $provenance.buildContext.observedToolchain.publishRuntimeOptions)) {
            throw 'Published runtime options differ from the observed build receipt.'
        }
    }

    [ordered]@{
        manifestPath = $manifest
        manifestSha256 = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
        fileCount = $provenance.files.Count
        provenance = $provenance
    }
}

function Copy-QualifiedPublish([string]$Candidate, [string]$Destination, [string]$Head,
    [System.Collections.IDictionary]$ExpectedBuildContext) {
    $candidateFull = Get-QualificationPlainDirectory $Candidate -Existing
    $destination = Get-QualificationPlainDirectory $Destination
    $comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    if ($destination.StartsWith($candidateFull + [IO.Path]::DirectorySeparatorChar, $comparison)) {
        throw 'Qualification publish copy destination must be outside the source publish.'
    }
    if (Test-Path -LiteralPath $destination) { throw 'Qualification publish copy needs a fresh destination.' }
    $null = Get-QualificationPlainDirectory (Split-Path -Parent $destination) -Existing
    $receipt = Read-QualifiedPublish $candidateFull $Head $ExpectedBuildContext
    Copy-Item -LiteralPath $candidateFull -Destination $destination -Recurse -Force
    Assert-PublishInventory $destination $receipt.provenance.files
    $receipt.Remove('provenance')
    $receipt
}
