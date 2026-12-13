. (Join-Path $PSScriptRoot 'QualificationProvenance.ps1')
. (Join-Path $PSScriptRoot 'QualificationMetrics.ps1')

function Assert-QualificationDisjointDirectories([string[]]$Directories) {
    $seen = [Collections.Generic.List[string]]::new()
    $comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    $separator = [IO.Path]::DirectorySeparatorChar
    foreach ($directory in $Directories) {
        $full = (Get-QualificationPlainDirectory $directory).TrimEnd($separator) + $separator
        foreach ($other in $seen) {
            if ($full.StartsWith($other, $comparison) -or $other.StartsWith($full, $comparison)) {
                throw "Qualification directories must be disjoint: $full and $other."
            }
        }
        $seen.Add($full)
    }
}

function Assert-QualificationDirectChild([string]$Path, [string]$Parent) {
    $parentFull = Get-QualificationPlainDirectory $Parent -Existing
    $full = Get-QualificationPlainDirectory $Path
    if (![IO.Path]::GetDirectoryName($full).Equals($parentFull, $(if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }))) {
        throw "Qualification path is outside its expected parent: $full."
    }
    $full
}

function Remove-QualificationDirectory([string]$Path, [string]$Parent, [switch]$AllowOwnedJunctions) {
    $full = Assert-QualificationDirectChild $Path $Parent
    if (![IO.Directory]::Exists($full)) { return }
    $directories = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
    $junctions = [Collections.Generic.List[IO.FileSystemInfo]]::new()
    $directories.Push([IO.DirectoryInfo]::new($full))
    while ($directories.Count) {
        foreach ($entry in $directories.Pop().GetFileSystemInfos()) {
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                if (!$AllowOwnedJunctions -or !(Test-QualificationOwnedJunction $entry $full)) {
                    throw "Qualification cleanup refused a linked path: $($entry.FullName)."
                }
                $junctions.Add($entry)
            } elseif ($entry -is [IO.DirectoryInfo]) { $directories.Push($entry) }
        }
    }
    # npm/Serenity creates Windows junctions or POSIX file/directory aliases inside its scratch child.
    # Unlink those entries without traversing the aliases before removing their ordinary owned targets.
    foreach ($junction in $junctions) { $junction.Delete() }
    [IO.Directory]::Delete($full, $true)
}

function New-QualificationScratch([string]$ScratchRoot) {
    $root = Get-QualificationPlainDirectory $ScratchRoot
    $null = [IO.Directory]::CreateDirectory($root)
    $root = Get-QualificationPlainDirectory $root -Existing
    $token = [guid]::NewGuid().ToString('N')
    $path = Assert-QualificationDirectChild (Join-Path $root "q$($token.Substring(0, 12))") $root
    if (Test-Path -LiteralPath $path) { throw 'Qualification scratch identifier collision.' }
    $null = [IO.Directory]::CreateDirectory($path)
    $marker = Join-Path $path '.qualification-scratch'
    $file = [IO.File]::Open($marker, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
    try { $file.Write([Text.Encoding]::UTF8.GetBytes($token)) }
    finally { $file.Dispose() }
    @{ root = $root; path = $path; token = $token }
}

function Remove-QualificationScratch([System.Collections.IDictionary]$Scratch, [switch]$AllowOwnedJunctions) {
    $full = Assert-QualificationDirectChild $Scratch.path $Scratch.root
    $name = [IO.Path]::GetFileName($full)
    if ($Scratch.token -cnotmatch '^[0-9a-f]{32}$' -or $name -cne "q$($Scratch.token.Substring(0, 12))") {
        throw 'Qualification scratch identity mismatch.'
    }
    if (![IO.Directory]::Exists($full)) { return }
    $marker = Get-QualificationPlainFile (Join-Path $full '.qualification-scratch')
    if ([IO.File]::ReadAllText($marker) -cne $Scratch.token) { throw 'Qualification scratch ownership mismatch.' }
    Remove-QualificationDirectory $full $Scratch.root -AllowOwnedJunctions:$AllowOwnedJunctions
}
