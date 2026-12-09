#requires -Version 7.4
param(
    [string]$Workspace,
    [ValidateSet('MasterDataOnly','ReadyToOperate','GoldenScenario')][string]$Profile = 'ReadyToOperate',
    [pscredential]$Credential,
    [switch]$CreateScopedUsers,
    [pscredential[]]$ScopedCredential
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'DevWorkspace.psm1')
Invoke-DevCommand -Command Seed -Workspace $Workspace -Options @{
    Profile = $Profile; Credential = $Credential; CreateScopedUsers = $CreateScopedUsers; ScopedCredential = $ScopedCredential
}
