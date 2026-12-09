#requires -Version 7.0
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $root 'scripts/build/ToolchainPins.ps1')
$pins = Get-WhmsToolchainPins $root

function New-Options {
    [ordered]@{
        tfm = $pins.tfm
        rollForward = 'Disable'
        frameworks = @(
            [ordered]@{ name = 'Microsoft.NETCore.App'; version = $pins.runtime }
            [ordered]@{ name = 'Microsoft.AspNetCore.App'; version = $pins.runtime }
        )
    }
}

function Assert-Rejected([string]$Name, [scriptblock]$Mutate) {
    $options = New-Options
    & $Mutate $options
    try {
        Assert-WhmsRuntimeOptions $options $pins
    } catch {
        Write-Host "PASS: rejected $Name"
        return
    }
    throw "Unexpected acceptance: $Name"
}

Assert-WhmsRuntimeOptions (New-Options) $pins
Write-Host 'PASS: exact shared framework configuration'
Assert-Rejected 'wrong core runtime' { param($o) $o.frameworks[0].version = '10.0.0' }
Assert-Rejected 'wrong ASP.NET Core runtime' { param($o) $o.frameworks[1].version = '10.0.0' }
Assert-Rejected 'roll-forward enabled' { param($o) $o.rollForward = 'LatestPatch' }
Assert-Rejected 'roll-forward missing' { param($o) $o.Remove('rollForward') }
Assert-Rejected 'missing shared framework' { param($o) $o.frameworks = @($o.frameworks[0]) }
Assert-Rejected 'duplicate shared framework' { param($o) $o.frameworks[1].name = 'Microsoft.NETCore.App' }
Assert-Rejected 'unexpected shared framework' { param($o) $o.frameworks += [ordered]@{ name = 'Other'; version = $pins.runtime } }
Assert-Rejected 'self-contained config' { param($o) $o['includedFrameworks'] = @($o.frameworks) }
Assert-Rejected 'wrong target framework' { param($o) $o.tfm = 'net9.0' }
