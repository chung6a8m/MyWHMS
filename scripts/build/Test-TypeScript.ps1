param(
    [Parameter(Mandatory)][string]$ProjectPath,
    [string]$AssetsFile,
    [switch]$ListFiles
)
$ErrorActionPreference = 'Stop'
$app = Split-Path -Parent (Resolve-Path -LiteralPath $ProjectPath).Path
if (!$AssetsFile) { $AssetsFile = Join-Path $app 'obj/project.assets.json' }
$assets = Get-Content -Raw -LiteralPath $AssetsFile | ConvertFrom-Json
$package = $assets.libraries.PSObject.Properties |
    Where-Object Name -like 'Microsoft.TypeScript.MSBuild/*' | Select-Object -First 1
if (-not $package) { throw 'The pinned TypeScript MSBuild package is missing. Restore the project first.' }
$platform = if ($IsWindows) { 'win32' } elseif ($IsMacOS) { 'darwin' } else { 'linux' }
$architecture = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
$executable = if ($IsWindows) { 'tsc.exe' } else { 'tsc' }
$relative = "$($package.Value.path)/tools/runtimes/$platform-$architecture/$executable"
$compiler = $assets.packageFolders.PSObject.Properties.Name |
    ForEach-Object { Join-Path $_ $relative } |
    Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (-not $compiler) { throw "No bundled TypeScript compiler for $platform-$architecture" }
if (-not $IsWindows) {
    $mode = [IO.File]::GetUnixFileMode($compiler)
    if (-not ($mode -band [IO.UnixFileMode]::UserExecute)) {
        [IO.File]::SetUnixFileMode($compiler, ($mode -bor [IO.UnixFileMode]::UserExecute))
    }
}
$arguments = @('--project', (Join-Path $app 'tsconfig.json'), '--noEmit')
if ($ListFiles) { $arguments += '--listFiles' }
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw "TypeScript compiler failed with exit $LASTEXITCODE" }
