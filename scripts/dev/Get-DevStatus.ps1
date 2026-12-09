#requires -Version 7.4
param(
    [string]$Workspace
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command Status -Workspace $Workspace -Options @{}
