#requires -Version 7.4
param(
    [string]$Workspace, [switch]$WhatIf, [string]$ConfirmDatabase
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command Reset -Workspace $Workspace -Options @{ DryRun = $WhatIf; ConfirmDatabase = $ConfirmDatabase }
