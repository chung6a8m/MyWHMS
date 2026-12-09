#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../scripts/dev/DevRuntime.ps1')

$scratch = Join-Path ([IO.Path]::GetTempPath()) ('whms-dotnet-path-' + [guid]::NewGuid().ToString('N'))
$first = Join-Path $scratch 'first'
$second = Join-Path $scratch 'second'
$originalPath = $env:PATH
$version = '10.0.99'

function Invoke-DevNative([string]$Executable, [string[]]$Arguments) {
    if ($Executable -cne (Join-Path $first 'dotnet.exe') -or $Arguments -cne '--list-runtimes') {
        throw "Expected only the first dotnet executable on PATH. Got '$Executable'."
    }
    "Microsoft.NETCore.App $version [$first]"
    "Microsoft.AspNetCore.App $version [$first]"
}

try {
    $null = New-Item -ItemType Directory -Path $first, $second
    foreach ($directory in $first, $second) {
        [IO.File]::WriteAllBytes((Join-Path $directory 'dotnet.exe'), [byte[]]@())
    }
    $env:PATH = "$first;$second;$originalPath"
    $selected = Assert-DotNetRuntime $version
    if ($selected -cne (Join-Path $first 'dotnet.exe')) { throw 'Unexpected dotnet host selected.' }
    'PASS: DEV validates the first dotnet executable on PATH.'
} finally {
    $env:PATH = $originalPath
    foreach ($directory in $first, $second) {
        [IO.File]::Delete((Join-Path $directory 'dotnet.exe'))
        if ([IO.Directory]::Exists($directory)) { [IO.Directory]::Delete($directory) }
    }
    if ([IO.Directory]::Exists($scratch)) { [IO.Directory]::Delete($scratch) }
}
