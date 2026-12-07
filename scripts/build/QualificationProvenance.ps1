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
    git -C $Repository archive --format=tar "--output=$archive" $Head -- . ':(exclude,top)docs' ':(exclude,top)vendor'
    if ($LASTEXITCODE -ne 0) { throw 'Could not archive the qualification source.' }
    tar -xf $archive -C $Destination
    if ($LASTEXITCODE -ne 0) { throw 'Could not extract the qualification source.' }
}

function Get-PublishInventory([string]$Directory) {
    $directoryItem = Get-Item -LiteralPath $Directory -Force
    if (!$directoryItem.PSIsContainer -or ($directoryItem.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Expected a regular publish directory at $Directory."
    }
    $files = [Collections.Generic.SortedDictionary[string, string]]::new([StringComparer]::Ordinal)
    $remaining = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
    $remaining.Push($directoryItem)
    while ($remaining.Count) {
        foreach ($item in (Get-ChildItem -LiteralPath $remaining.Pop().FullName -Force)) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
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

function Write-PublishProvenance([string]$Manifest, [string]$Head, [string]$Directory) {
    $files = @(Get-PublishInventory $Directory)
    if (!$files.Count) { throw 'Cannot qualify an empty publish.' }
    $payload = [ordered]@{ schemaVersion = 1; head = $Head; files = $files }
    $temporary = "$Manifest.$([guid]::NewGuid().ToString('N')).tmp"
    try {
        [IO.File]::WriteAllText($temporary, ($payload | ConvertTo-Json -Depth 4))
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

function Copy-QualifiedPublish([string]$Candidate, [string]$Destination, [string]$Head) {
    $manifest = Join-Path (Split-Path -Parent $Candidate) 'publish-provenance.json'
    if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { throw "Qualification publish manifest is missing at $manifest." }
    $bytes = [IO.File]::ReadAllBytes($manifest)
    $provenance = [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
    if ($provenance.schemaVersion -cne 1 -or !$provenance.files.Count) { throw 'Invalid qualification publish manifest.' }
    if ($provenance.head -cne $Head) {
        throw "Publish provenance HEAD mismatch. Expected $Head and found $($provenance.head)."
    }

    Assert-PublishInventory $Candidate $provenance.files
    Copy-Item -LiteralPath $Candidate -Destination $Destination -Recurse -Force
    Assert-PublishInventory $Destination $provenance.files
    $hash = [Security.Cryptography.SHA256]::Create()
    try { $manifestSha256 = [BitConverter]::ToString($hash.ComputeHash($bytes)).Replace('-', '') }
    finally { $hash.Dispose() }
    [ordered]@{ manifestPath = $manifest; manifestSha256 = $manifestSha256; fileCount = $provenance.files.Count }
}
