#requires -Version 7.4
param(
    [string]$Workspace, [Parameter(Mandatory)][string]$BackupId, [switch]$Recover, [switch]$Start,
    [switch]$UseBackupRelease,
    [string]$RebuiltReleaseId,
    [switch]$RetainUnavailableDatabase
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command Restore -Workspace $Workspace -Options @{
    BackupId = $BackupId; Recover = $Recover; Start = $Start; UseBackupRelease = $UseBackupRelease
    RebuiltReleaseId = $RebuiltReleaseId; RetainUnavailableDatabase = $RetainUnavailableDatabase
}
