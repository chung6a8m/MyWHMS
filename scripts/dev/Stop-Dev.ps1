#requires -Version 7.4
param(
    [string]$Workspace, [switch]$Force
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command Stop -Workspace $Workspace -Options @{ Force = $Force }
