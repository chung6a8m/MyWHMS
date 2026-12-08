#requires -Version 7.4
param(
    [string]$Workspace,
    [Parameter(Mandatory)][ValidateSet('Backup','Release')][string]$Kind,
    [Parameter(Mandatory)][string]$Id,
    [string]$ConfirmId,
    [switch]$WhatIf
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command Cleanup -Workspace $Workspace -Options @{
    Kind = $Kind; Id = $Id; ConfirmId = $ConfirmId; DryRun = $WhatIf
}
