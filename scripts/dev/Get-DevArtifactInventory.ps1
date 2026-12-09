#requires -Version 7.4
[CmdletBinding()]
param([string]$Workspace)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command Inventory -Workspace $Workspace
