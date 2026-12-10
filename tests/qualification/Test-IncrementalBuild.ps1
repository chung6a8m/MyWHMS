#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$ReportDirectory,
    [Parameter(Mandatory)][string]$ScratchRoot,
    [string]$SourceRef
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/QualificationBuildIdentity.ps1')
. (Join-Path $repository 'scripts/build/QualificationStorage.ps1')
$sha = if ($SourceRef) { Resolve-QualificationCommit $repository $SourceRef } else { Assert-QualificationHead $repository }
$report = Get-QualificationPlainDirectory $ReportDirectory
Assert-QualificationDisjointDirectories @($repository, $report, $ScratchRoot)
if (Test-Path -LiteralPath $report) { throw 'Choose a new report directory.' }
[void][IO.Directory]::CreateDirectory($report)
$scratch = New-QualificationScratch $ScratchRoot
$source = Join-Path $scratch.path 'source'
$steps = [Collections.Generic.List[object]]::new()
$status = 'FAIL'

function Invoke-Case([string]$Name, [string[]]$Arguments, [string[]]$Expected, [switch]$Failure) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $log = Join-Path $report "$Name.log"
    & dotnet @Arguments *> $log
    $exitCode = $LASTEXITCODE
    $observed = Get-Content -LiteralPath $log -Raw
    $steps.Add([ordered]@{ name = $Name; arguments = $Arguments; exitCode = $exitCode; seconds = $watch.Elapsed.TotalSeconds; log = "$Name.log" })
    if (($exitCode -ne 0) -ne $Failure.IsPresent) { throw "Unexpected exit $exitCode in $Name. See $log." }
    foreach ($pattern in $Expected) {
        if ($observed -notmatch $pattern) { throw "$Name did not report '$pattern'. See $log." }
    }
    $phaseDirectory = 'obj/Release/net10.0/whms-build'
    if (Test-Path -LiteralPath $phaseDirectory) {
        $state = New-Item -ItemType Directory -Path (Join-Path $report "$Name-identities")
        Get-ChildItem -LiteralPath $phaseDirectory -Filter '*.json' | Copy-Item -Destination $state.FullName
        if (Test-Path -LiteralPath 'node_modules/.whms-locked-npm.json') {
            Copy-Item -LiteralPath 'node_modules/.whms-locked-npm.json' -Destination $state.FullName
        }
    }
    "$Name passed"
}

function Assert-FileContent([string]$Path, [string]$Pattern) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf) -or (Get-Content -Raw -LiteralPath $Path) -notmatch $Pattern) {
        throw "Expected '$Pattern' in $Path."
    }
}

try {
    Export-QualificationSource $repository $sha $source
    Push-Location (Join-Path $source 'src/MyWHMS.Web')
    try {
        $build = @('build', '-c', 'Release', '--no-restore', '--tl:off', '-clp:PerformanceSummary')
        Invoke-Case 'restore' @('restore', '--locked-mode', '--configfile', '../../NuGet.Config') @()
        Invoke-Case 'clean' $build @('Build succeeded')
        Invoke-Case 'no-op' $build @('Locked npm: reused', 'mvct: reused', 'servertypings: reused', 'bundle: reused')

        $targetFile = Join-Path $source 'Directory.Build.targets'
        $nestedTarget = Join-Path $source 'Regression.targets'
        Set-Content -LiteralPath $targetFile '<Project><Import Project="Regression.targets" /></Project>'
        Set-Content -LiteralPath $nestedTarget '<Project><PropertyGroup><WhmsBuildRegression>added</WhmsBuildRegression></PropertyGroup></Project>'
        Invoke-Case 'added-import' $build @('mvct: executed', 'servertypings: executed', 'bundle: executed')
        Set-Content -LiteralPath $nestedTarget '<Project><PropertyGroup><WhmsBuildRegression>edited</WhmsBuildRegression></PropertyGroup></Project>'
        Invoke-Case 'edited-nested-import' $build @('mvct: executed', 'servertypings: executed', 'bundle: executed')
        Remove-Item -LiteralPath $targetFile, $nestedTarget
        Invoke-Case 'removed-import' $build @('mvct: executed', 'servertypings: executed', 'bundle: executed')

        $manifest = 'wwwroot/esm/build.esm-manifest'
        Remove-Item -LiteralPath $manifest
        Invoke-Case 'missing-bundle-output' $build @('bundle: executed')
        Assert-FileContent $manifest '\.js'
        Add-Content -LiteralPath 'Imports/MVC/MVC.cs' '// tampered generated output'
        Invoke-Case 'stale-mvc-output' $build @('mvct: executed')
        if (Select-String -LiteralPath 'Imports/MVC/MVC.cs' -SimpleMatch '// tampered generated output' -Quiet) { throw 'MVC did not repair the output.' }

        $type = 'Modules/WhmsBuildProbe.cs'
        $page = 'Modules/WhmsBuildProbePage.ts'
        $bundle = 'wwwroot/esm/Modules/WhmsBuildProbePage.js'
        foreach ($typeName in 'WhmsBuildProbe', 'WhmsBuildProbeRenamed') {
            Set-Content -LiteralPath $type "namespace MyWHMS; [ScriptInclude] public enum ${typeName} { FixtureValue = 735 }"
            Set-Content -LiteralPath $page "import { $typeName } from './ServerTypes/$typeName'; document.body.dataset.dev02Probe = String($typeName.FixtureValue);"
            Invoke-Case "generate-$typeName" $build @('servertypings: executed', 'bundle: executed')
            Assert-FileContent "Modules/ServerTypes/$typeName.ts" 'FixtureValue'
            Assert-FileContent $bundle '735'
            if ($typeName.EndsWith('Renamed') -and (Test-Path -LiteralPath 'Modules/ServerTypes/WhmsBuildProbe.ts')) { throw 'Renamed server type was retained.' }
        }
        Remove-Item -LiteralPath $type, $page
        Invoke-Case 'deleted-type-and-page' $build @('servertypings: executed', 'bundle: executed')
        if ((Test-Path -LiteralPath 'Modules/ServerTypes/WhmsBuildProbeRenamed.ts') -or (Test-Path -LiteralPath $bundle) -or
            (Select-String -LiteralPath $manifest -SimpleMatch 'WhmsBuildProbePage' -Quiet)) { throw 'Deleted generated type or page survived the build.' }

        Invoke-Case 'generator-failure' ($build + '-p:DotNetSergen=dotnet whms-dev02c-missing-generator') @('MSB3073.*whms-dev02c-missing-generator') -Failure
        if (Test-Path -LiteralPath 'obj/Release/net10.0/whms-build/complete.json') { throw 'A failed generator left a completed build receipt.' }
        Set-Content -LiteralPath $type 'namespace MyWHMS; public class WhmsBuildProbe { invalid C# }'
        Invoke-Case 'compiler-failure' $build @('error CS\d+') -Failure
        if (Test-Path -LiteralPath 'obj/Release/net10.0/whms-build/complete.json') { throw 'A failed compilation left a completed build receipt.' }
        Remove-Item -LiteralPath $type
        Set-Content -LiteralPath $page 'export const whmsBuildProbe: number = "wrong type";'
        Invoke-Case 'typescript-failure' $build @('TS2322') -Failure
        if (Test-Path -LiteralPath 'obj/Release/net10.0/whms-build/complete.json') { throw 'A failed TypeScript check left a completed build receipt.' }
        Remove-Item -LiteralPath $page
        Invoke-Case 'recovered-build' $build @('Build succeeded')
        Invoke-Case 'recovered-no-op' $build @('mvct: reused', 'servertypings: reused', 'bundle: reused')

        $complete = 'obj/Release/net10.0/whms-build/complete.json'
        $completedHash = (Get-FileHash -LiteralPath $complete).Hash
        Invoke-Case 'publish-no-build' @('publish', '-c', 'Release', '--no-build', '--no-restore', '-o', (Join-Path $scratch.path 'published')) @('published')
        if ((Get-FileHash -LiteralPath $complete).Hash -ne $completedHash -or
            (Select-String -LiteralPath (Join-Path $report 'publish-no-build.log') -Pattern 'Locked npm:|mvct:|servertypings:|bundle:' -Quiet)) {
            throw 'Publish --no-build executed generation or modified the completed build receipt.'
        }

        $appConfig = Get-Content -LiteralPath 'tsconfig.json' -Raw
        $sharedConfig = Join-Path $source 'tsconfig.base.json'
        $sharedOptions = Join-Path $source 'tsconfig.options.json'
        $projectConfig = $appConfig | ConvertFrom-Json -AsHashtable
        $projectConfig['extends'] = '../../tsconfig.base.json'
        $projectConfig | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath 'tsconfig.json'
        Set-Content -LiteralPath $sharedConfig '{"extends":"./tsconfig.options.json"}'
        Set-Content -LiteralPath $sharedOptions '{"compilerOptions":{"noImplicitAny":false}}'
        Set-Content -LiteralPath $page 'export function whmsExternalConfigProbe(value) { return value; }'
        Invoke-Case 'shared-tsconfig-build' $build @('bundle: executed')
        Invoke-Case 'shared-tsconfig-no-op' $build @('bundle: reused')
        Set-Content -LiteralPath $sharedOptions '{"compilerOptions":{"noImplicitAny":true}}'
        Invoke-Case 'shared-tsconfig-type-error' $build @('WhmsBuildProbePage\.ts.*TS7006') -Failure
        if (Test-Path -LiteralPath $complete) { throw 'An inherited TypeScript compiler error left a completed build receipt.' }
        Set-Content -LiteralPath $sharedOptions '{"compilerOptions":{"noImplicitAny":false}}'
        Invoke-Case 'shared-tsconfig-recovered' $build @('bundle: executed')
        Invoke-Case 'shared-tsconfig-recovered-no-op' $build @('bundle: reused')
        [IO.File]::WriteAllText((Join-Path (Get-Location) 'tsconfig.json'), $appConfig)
        Remove-Item -LiteralPath $page, $sharedConfig, $sharedOptions
        Set-Content -LiteralPath 'tsconfig.json' ("// TypeScript permits JSONC configuration.`n" + $appConfig)
        Invoke-Case 'jsonc-tsconfig-build' $build @('bundle: executed')
        Invoke-Case 'jsonc-tsconfig-repeat' $build @('bundle: executed')
        [IO.File]::WriteAllText((Join-Path (Get-Location) 'tsconfig.json'), $appConfig)

        $externalSources = New-Item -ItemType Directory -Path (Join-Path $source 'ExternalTypeScript')
        $externalType = Join-Path $externalSources 'probe.ts'
        $externalPackage = Join-Path $externalSources 'package.json'
        Set-Content -LiteralPath $externalType 'export {}; await Promise.resolve();'
        Set-Content -LiteralPath $externalPackage '{"type":"module"}'
        $externalConfig = $appConfig | ConvertFrom-Json -AsHashtable
        [void]$externalConfig.Remove('include')
        [void]$externalConfig.compilerOptions.Remove('rootDir')
        $externalConfig.compilerOptions.module = 'Node16'
        $externalConfig.compilerOptions.moduleResolution = 'Node16'
        $externalConfig['files'] = @('../../ExternalTypeScript/probe.ts')
        $externalConfig | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath 'tsconfig.json'
        Invoke-Case 'external-module-config-build' $build @('bundle: executed')
        Invoke-Case 'external-module-config-no-op' $build @('bundle: reused')
        Set-Content -LiteralPath $externalPackage '{"type":"commonjs"}'
        Invoke-Case 'external-package-type-error' $build @('ExternalTypeScript[/\\]probe\.ts.*TS1309') -Failure
        if (Test-Path -LiteralPath $complete) { throw 'An external package compiler error left a completed build receipt.' }
        Set-Content -LiteralPath $externalPackage '{"type":"module"}'
        Invoke-Case 'external-module-config-recovered' $build @('bundle: executed')
        Invoke-Case 'external-module-config-recovered-no-op' $build @('bundle: reused')
        [IO.File]::WriteAllText((Join-Path (Get-Location) 'tsconfig.json'), $appConfig)
        Remove-Item -LiteralPath $externalType, $externalPackage
        [IO.Directory]::Delete($externalSources.FullName)

        $config = Get-Content -LiteralPath 'sergen.json' -Raw
        $customConfig = $config | ConvertFrom-Json -AsHashtable
        $customConfig['mvc'] = @{}
        $customConfig | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath 'sergen.json'
        Invoke-Case 'custom-generator-config' $build @('mvct: executed', 'servertypings: executed', 'bundle: executed')
        Invoke-Case 'conservative-generator-repeat' $build @('mvct: executed', 'servertypings: executed')

        Set-Content -LiteralPath 'sergen.json' ("// Generator configuration comment`n" + $config)
        Invoke-Case 'invalid-generator-config' $build @('invalid start of a value', 'MSB3073.*sergen mvct') -Failure
        if (Test-Path -LiteralPath $complete) { throw 'An invalid generator configuration left a completed build receipt.' }
        $status = 'PASS'
    } finally { Pop-Location }
} finally {
    [ordered]@{ sha = $sha; status = $status; steps = $steps.ToArray() } | ConvertTo-Json -Depth 8 |
        Set-Content -LiteralPath (Join-Path $report 'incremental-build.json')
    Remove-QualificationScratch $scratch -AllowOwnedJunctions
}
