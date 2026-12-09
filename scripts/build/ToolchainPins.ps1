# Source-relative pin checks: historical qualification builds keep their own exact pins.
function Get-WhmsToolchainPins([string]$Source) {
    $sdk = (Get-Content -LiteralPath (Join-Path $Source 'global.json') -Raw | ConvertFrom-Json -AsHashtable)['sdk']
    $project = [xml](Get-Content -LiteralPath (Join-Path $Source 'src/MyWHMS.Web/MyWHMS.Web.csproj') -Raw)
    $runtime = $project.SelectSingleNode('//RuntimeFrameworkVersion').InnerText
    if ($sdk['version'] -cnotmatch '^10\.0\.\d+$' -or $sdk['rollForward'] -cne 'disable' -or
        $sdk['allowPrerelease'] -ne $false -or $runtime -cnotmatch '^10\.0\.\d+$' -or
        $project.SelectSingleNode('//TargetFramework').InnerText -cne 'net10.0' -or
        $project.SelectSingleNode('//RollForward').InnerText -cne 'Disable') {
        throw 'Expected exact non-preview .NET 10 SDK and runtime pins with roll-forward disabled.'
    }
    [ordered]@{ sdk = [string]$sdk['version']; runtime = [string]$runtime; tfm = 'net10.0' }
}

function Assert-WhmsRuntimeOptions([System.Collections.IDictionary]$Options, [System.Collections.IDictionary]$Pins) {
    if ($Options['tfm'] -cne $Pins['tfm'] -or $Options['rollForward'] -cne 'Disable' -or
        $Options.Contains('includedFrameworks') -or $Options.Contains('framework')) {
        throw 'Runtime configuration must be framework-dependent net10.0 with roll-forward disabled.'
    }
    $frameworks = @($Options['frameworks'])
    if ($frameworks.Count -ne 2) { throw 'Expected exactly two shared framework declarations.' }
    foreach ($name in 'Microsoft.NETCore.App', 'Microsoft.AspNetCore.App') {
        $matches = @($frameworks | Where-Object { $_['name'] -ceq $name -and $_['version'] -ceq $Pins['runtime'] })
        if ($matches.Count -ne 1) { throw "Runtime configuration does not pin $name to $($Pins['runtime'])." }
    }
}

function Read-WhmsPinnedRuntimeConfig([string]$Directory, [System.Collections.IDictionary]$Pins) {
    $options = (Get-Content -LiteralPath (Join-Path $Directory 'MyWHMS.Web.runtimeconfig.json') -Raw |
        ConvertFrom-Json -AsHashtable)['runtimeOptions']
    Assert-WhmsRuntimeOptions $options $Pins
    $options
}
