#requires -Version 7.4
[CmdletBinding()]
param(
    [string]$Workspace,
    [Parameter(Mandatory)][string]$BackupId,
    [string]$NodeDirectory,
    [string]$CacheRoot,
    [string]$ScratchRoot,
    [string]$BuildProfile = 'Default'
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command PrepareRecovery -Workspace $Workspace -Options @{
    BackupId = $BackupId; NodeDirectory = $NodeDirectory; CacheRoot = $CacheRoot; ScratchRoot = $ScratchRoot
    BuildProfile = $BuildProfile
}
