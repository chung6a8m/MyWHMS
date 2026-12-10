#Requires -Version 7.0
param()

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../scripts/build/QualificationPaths.ps1')
$checks = 0
function Assert-PathCase($Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
    $script:checks++
}

$originalRoot = $env:WHMS_QUALIFICATION_ROOT
$owned = Join-Path ([IO.Path]::GetTempPath()) ('whms-paths-' + [guid]::NewGuid().ToString('N'))
try {
    $env:WHMS_QUALIFICATION_ROOT = $null
    $defaults = Get-QualificationPaths
    $expectedCache = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)) 'MyWHMS/QualificationCache'
    Assert-PathCase ($defaults.cacheRoot -ceq [IO.Path]::GetFullPath($expectedCache)) 'The default cache is not stable per user/project.'
    Assert-PathCase ($defaults.scratchRoot -ceq [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) 'wq'))) 'The short scratch default changed.'

    $env:WHMS_QUALIFICATION_ROOT = $owned
    $overridden = Get-QualificationPaths
    Assert-PathCase ($overridden.cacheRoot -ceq (Join-Path $owned 'cache')) 'Project override did not select cache.'
    Assert-PathCase ($overridden.scratchRoot -ceq (Join-Path $owned 'scratch')) 'Project override did not select scratch.'
    $again = Get-QualificationPaths
    Assert-PathCase ($again.cacheRoot -ceq $overridden.cacheRoot -and $again.scratchRoot -ceq $overridden.scratchRoot) 'Repeated resolution changed paths.'
    Assert-PathCase (!(Test-Path -LiteralPath $owned)) 'Resolving paths created directories.'

    $explicitCache = Join-Path $owned 'explicit-cache'
    $explicitScratch = Join-Path $owned 'explicit-scratch'
    $cacheOnly = Get-QualificationPaths -CacheRoot $explicitCache
    Assert-PathCase ($cacheOnly.cacheRoot -ceq $explicitCache -and $cacheOnly.scratchRoot -ceq $overridden.scratchRoot) 'Explicit cache did not take precedence independently.'
    $scratchOnly = Get-QualificationPaths -ScratchRoot $explicitScratch
    Assert-PathCase ($scratchOnly.scratchRoot -ceq $explicitScratch -and $scratchOnly.cacheRoot -ceq $overridden.cacheRoot) 'Explicit scratch did not take precedence independently.'

    $env:WHMS_QUALIFICATION_ROOT = 'relative-qualification-root'
    $errorSeen = $null
    try { $null = Get-QualificationPaths } catch { $errorSeen = $_.Exception.Message }
    Assert-PathCase ($errorSeen -like '*absolute*') 'A relative project override was accepted.'
    $explicit = Get-QualificationPaths -CacheRoot $explicitCache -ScratchRoot $explicitScratch
    Assert-PathCase ($explicit.cacheRoot -ceq $explicitCache -and $explicit.scratchRoot -ceq $explicitScratch) 'Unused invalid defaults blocked explicit paths.'
    Assert-PathCase (!(Test-Path -LiteralPath $owned)) 'Resolution or rejection wrote to disk.'
    Write-Host "Qualification path regression passed ($checks checks)."
} finally {
    $env:WHMS_QUALIFICATION_ROOT = $originalRoot
}
