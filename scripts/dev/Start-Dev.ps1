#requires -Version 7.4
param(
    [string]$Workspace, [switch]$NoBrowser
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command Start -Workspace $Workspace -Options @{ NoBrowser = $NoBrowser }
