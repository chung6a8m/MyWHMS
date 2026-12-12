param(
    [Parameter(Mandatory)][string]$AssetsFile,
    [Parameter(Mandatory)][string]$TargetFramework,
    [Parameter(Mandatory)][string]$SdkDirectory,
    [string]$LockFile = 'packages.lock.json'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'BuildProfiles.ps1')
$assets = Read-WhmsProfileAssets $AssetsFile $LockFile $TargetFramework
$lock = (Get-Content -LiteralPath $LockFile -Raw | ConvertFrom-Json -AsHashtable).dependencies
$locked = $lock[$TargetFramework.Split('/')[0]]
$npm = (Get-Content -LiteralPath 'package-lock.json' -Raw | ConvertFrom-Json -AsHashtable).packages
$links = @($npm.GetEnumerator() | Where-Object { $_.Value.link -and $_.Value.resolved -clike 'node_modules/.dotnet/*' })

# NuGet content hashes for signed packages differ from the hash of the complete ZIP.
# Use the selected MSBuild SDK's implementation, the same one used by locked restore.
foreach ($assembly in 'NuGet.Common', 'NuGet.Frameworks', 'NuGet.Versioning', 'NuGet.Packaging') {
    Add-Type -Path (Join-Path $SdkDirectory "$assembly.dll")
}

function Get-PayloadSha256([string]$Path) {
    $file = Get-Item -LiteralPath $Path -ErrorAction SilentlyContinue
    if (!$file -or $file -isnot [IO.FileInfo] -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) { return }
    (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
}

foreach ($link in $links) {
    if ($link.Value.resolved -cnotmatch '^node_modules/\.dotnet/(serenity\.[a-z0-9.-]+)$') {
        throw "Unsupported locked NuGet link: $($link.Key)."
    }
    $folderName = $Matches[1]
    $target = @($assets.targets[$TargetFramework].Keys | Where-Object { ($_ -split '/')[0] -ieq $folderName })
    if ($target.Count -ne 1) { throw "Expected one resolved NuGet package for $folderName in $TargetFramework. Run locked restore." }
    $id, $version = $target[0] -split '/', 2
    $library = $assets.libraries[$target[0]]
    $expectedHash = $locked[$id].contentHash
    if (!$expectedHash -or $library.type -cne 'package' -or $locked[$id].resolved -cne $version -or $library.sha512 -cne $expectedHash) {
        throw "NuGet assets differ from the locked $id package. Run locked restore."
    }
    $packageDir = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $library.path } |
        Where-Object { Test-Path -LiteralPath (Join-Path $_ '.nupkg.metadata') -PathType Leaf } | Select-Object -First 1
    if (!$packageDir) { throw "Missing resolved NuGet package $id. Run locked restore." }
    $archivePath = Join-Path $packageDir "$folderName.$($version.ToLowerInvariant()).nupkg"
    if (!(Test-Path -LiteralPath $archivePath -PathType Leaf)) {
        throw "Missing locked NuGet archive for $id. Restore into a fresh NuGet package cache."
    }
    $reader = [NuGet.Packaging.PackageArchiveReader]::new($archivePath)
    try {
        if ($reader.GetContentHash([Threading.CancellationToken]::None) -cne $expectedHash) {
            throw "Locked NuGet archive differs from packages.lock.json for $id. Restore into a fresh NuGet package cache."
        }
        $root = Get-Item -LiteralPath $link.Value.resolved
        if ($root -isnot [IO.DirectoryInfo] -or ($root.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            ($root.Parent.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Invalid Serenity projection at $($link.Value.resolved)."
        }
        $inventory = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($file in Get-ChildItem -LiteralPath $root.FullName -Force -Recurse) {
            if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unsupported link under $($root.FullName): $($file.Name)." }
            if ($file -is [IO.FileInfo]) { [void]$inventory.Add([IO.Path]::GetRelativePath($root.FullName, $file.FullName).Replace('\', '/')) }
        }

        $fromArchive = @($reader.GetFiles())
        if ('package.json' -cnotin $fromArchive) { throw "The locked $id archive has no npm package manifest." }
        $stream = [IO.StreamReader]::new($reader.GetStream('package.json'))
        try { $packageText = $stream.ReadToEnd() } finally { $stream.Dispose() }
        $package = $packageText | ConvertFrom-Json -AsHashtable
        $expectedPackage = [ordered]@{ name = $package.name }
        if ($link.Key -cne "node_modules/$($package.name)") { throw "Unexpected npm package identity for $id." }
        # Serenity 10.12.1 filters these fields when generating the local npm manifest.
        $removedKeys = 'bundledDependencies', 'dependencies', 'devDependencies', 'engines', 'files', 'keywords',
            'optionalDependencies', 'overrides', 'peerDependencies', 'peerDependenciesMeta', 'scripts', 'version'
        foreach ($field in $package.Keys) {
            if ($field -cnotin $removedKeys) { $expectedPackage[$field] = $package[$field] }
        }
        $localPackage = Get-Content -LiteralPath (Join-Path $root.FullName 'package.json') -Raw | ConvertFrom-Json -AsHashtable
        if (($localPackage | ConvertTo-Json -Depth 64 -Compress) -cne ($expectedPackage | ConvertTo-Json -Depth 64 -Compress)) {
            throw "Generated npm manifest differs for $id. Remove the project's node_modules and retry."
        }
        [void]$inventory.Remove('package.json')

        foreach ($path in $fromArchive) {
            if ($path.EndsWith('/')) { continue }
            # Map only the package outputs projected by the pinned RestoreNodeTypes target.
            $destination = if ($path -ceq 'package.json') { 'package.dotnet.json' }
                elseif ($path -like 'dist/*') { $path }
                elseif ($packageText.Contains('./wwwroot/') -and $path -like 'staticwebassets/*' -and
                    $path -notlike 'staticwebassets/esm/*' -and $path -notlike '*.d.ts') { 'wwwroot/' + $path.Substring('staticwebassets/'.Length) }
            if (!$destination) { continue }
            $stream = $reader.GetStream($path)
            try { $digest = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
            finally { $stream.Dispose() }
            if ((Get-PayloadSha256 (Join-Path $packageDir $path)) -cne $digest) {
                throw "Locked NuGet cache payload differs for $id at $path. Restore into a fresh NuGet package cache."
            }
            if (!$inventory.Remove($destination) -or (Get-PayloadSha256 (Join-Path $root.FullName $destination)) -cne $digest) {
                throw "Installed Serenity payload differs for $id at $destination. Remove the project's node_modules and retry."
            }
        }
        if ($inventory.Count) { throw "Unexpected Serenity payload files in $($root.FullName). Remove the project's node_modules and retry." }
    } finally { $reader.Dispose() }
}

"Locked NuGet links: verified $($links.Count) package(s)."
