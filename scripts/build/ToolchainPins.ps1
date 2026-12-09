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
    if ($Options['tfm'] -isnot [string] -or $Options['tfm'] -cne $Pins['tfm'] -or
        $Options.Contains('includedFrameworks') -or $Options.Contains('framework')) {
        throw 'Runtime configuration must be framework-dependent net10.0 with roll-forward disabled.'
    }
    $frameworks = $Options['frameworks']
    if ($frameworks -isnot [array] -or $frameworks.Count -ne 2) {
        throw 'Expected exactly two shared framework declarations.'
    }
    $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($framework in $frameworks) {
        if ($framework -isnot [System.Collections.IDictionary] -or $framework['name'] -isnot [string] -or
            $framework['version'] -isnot [string] -or $framework['version'] -cne $Pins['runtime'] -or
            !$names.Add($framework['name'])) {
            throw "Expected distinct shared framework declarations pinned to $($Pins['runtime'])."
        }
    }
    foreach ($name in 'Microsoft.NETCore.App', 'Microsoft.AspNetCore.App') {
        if (!$names.Contains($name)) { throw "Runtime configuration is missing $name." }
    }

    # .NET 10 applies framework settings after runtimeOptions and rejects mixing
    # modern rollForward with either legacy setting anywhere in the configuration.
    foreach ($scope in @($Options) + $frameworks) {
        if ($scope.Contains('applyPatches') -or $scope.Contains('rollForwardOnNoCandidateFx')) {
            throw 'Legacy framework resolution properties conflict with the required rollForward setting.'
        }
        if ([object]::ReferenceEquals($scope, $Options) -or $scope.Contains('rollForward')) {
            if ($scope['rollForward'] -isnot [string] -or $scope['rollForward'] -cne 'Disable') {
                throw 'Runtime configuration and any explicit framework roll-forward policies must use Disable.'
            }
        }
    }
}

function Read-WhmsPinnedRuntimeConfig([string]$Directory, [System.Collections.IDictionary]$Pins) {
    $options = (Get-Content -LiteralPath (Join-Path $Directory 'MyWHMS.Web.runtimeconfig.json') -Raw |
        ConvertFrom-Json -AsHashtable)['runtimeOptions']
    Assert-WhmsRuntimeOptions $options $Pins
    $options
}
