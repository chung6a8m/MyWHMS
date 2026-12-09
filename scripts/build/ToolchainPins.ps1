# Pin parsing is shared by the checked-out build and committed-source overlays.
function Get-WhmsToolchainPins([string]$Source) {
    Read-WhmsToolchainPins ([IO.File]::ReadAllText((Join-Path $Source 'global.json'))) `
        ([IO.File]::ReadAllText((Join-Path $Source 'src/MyWHMS.Web/MyWHMS.Web.csproj')))
}

function Read-WhmsToolchainPins([string]$GlobalJson, [string]$ProjectText) {
    $sdk = ($GlobalJson.TrimStart([char]0xFEFF) | ConvertFrom-Json -AsHashtable)['sdk']
    $project = [xml]$ProjectText.TrimStart([char]0xFEFF)
    $runtime = $project.SelectSingleNode('/Project/PropertyGroup/RuntimeFrameworkVersion')
    $framework = $project.SelectSingleNode('/Project/PropertyGroup/TargetFramework')
    $rollForward = $project.SelectSingleNode('/Project/PropertyGroup/RollForward')
    if ($sdk['version'] -cnotmatch '^10\.0\.\d+$' -or $sdk['rollForward'] -cne 'disable' -or
        $sdk['allowPrerelease'] -isnot [bool] -or $sdk['allowPrerelease'] -or $sdk.Contains('paths') -or
        $runtime.InnerText -cnotmatch '^10\.0\.\d+$' -or $framework.InnerText -cne 'net10.0' -or
        $rollForward.InnerText -cne 'Disable' -or
        $project.SelectNodes('//RuntimeFrameworkVersion|//TargetFramework|//RollForward').Count -ne 3 -or
        $project.SelectSingleNode('//TargetFrameworks|//RuntimeIdentifier|//RuntimeIdentifiers|//SelfContained|//PublishSelfContained')) {
        throw 'Expected exact non-preview .NET 10 SDK and runtime pins with roll-forward disabled.'
    }
    foreach ($node in $runtime, $framework, $rollForward) {
        if ($node.Attributes.Count -or $node.ParentNode.Attributes.Count) { throw 'Conditional .NET pins are unsupported.' }
    }
    [ordered]@{ sdk = [string]$sdk['version']; runtime = [string]$runtime.InnerText; tfm = 'net10.0' }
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

function Assert-QualificationInstalledToolchain([System.Collections.IDictionary]$Pins) {
    $dotnet = (Get-Command dotnet -CommandType Application -TotalCount 1).Source
    $sdks = @(& $dotnet --list-sdks)
    if ($LASTEXITCODE -ne 0 -or !($sdks -cmatch "^$([regex]::Escape($Pins.sdk)) \[")) {
        throw "Install exact .NET SDK $($Pins.sdk) for $dotnet."
    }
    $runtimes = @(& $dotnet --list-runtimes)
    if ($LASTEXITCODE -ne 0) { throw "Could not list installed shared frameworks for $dotnet." }
    foreach ($framework in 'Microsoft.NETCore.App', 'Microsoft.AspNetCore.App') {
        if (!($runtimes -cmatch "^$([regex]::Escape($framework)) $([regex]::Escape($Pins.runtime)) \[")) {
            throw "Install exact $framework runtime $($Pins.runtime) for $dotnet."
        }
    }
}

function Assert-QualificationToolchainEnvironment {
    $overrides = @(Get-ChildItem Env: | Where-Object {
        $_.Value -and $_.Name -match '^(DOTNET_ROLL_FORWARD(?:_.*)?|DOTNET_ADDITIONAL_DEPS|DOTNET_SHARED_STORE|DOTNET_HOST_PATH|MSBUILD_EXE_PATH|MSBuildSDKsPath|DOTNET_MSBUILD_SDK_RESOLVER_.*)$'
    })
    if ($overrides.Count) { throw "Qualification rejects environment overrides for toolchain resolution: $($overrides.Name -join ', ')." }
}
