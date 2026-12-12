#requires -Version 7.4
param(
    [string]$Workspace,
    [string]$Instance = 'MyWHMS_Trial',
    [string]$Database = 'MyWHMS_Trial',
    [ValidateRange(1024,65535)][int]$Port = 5000,
    [string]$NodeDirectory,
    [string]$CacheRoot,
    [string]$ScratchRoot,
    [string]$BuildProfile = 'Default',
    [switch]$Update,
    [switch]$Recover
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command Initialize -Workspace $Workspace -Options @{
    Instance = $Instance; Database = $Database; Port = $Port; NodeDirectory = $NodeDirectory
    CacheRoot = $CacheRoot; ScratchRoot = $ScratchRoot
    BuildProfile = $BuildProfile
    Update = $Update; Recover = $Recover; Specified = $PSBoundParameters
}
