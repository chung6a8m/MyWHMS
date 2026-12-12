# Synthetic provenance for small guard tests that do not build or execute MyWHMS.
function Add-QualificationFixtureBuildObservation([System.Collections.IDictionary]$Context, [string]$Publish) {
    $pins = $Context.inputs.pins
    $runtime = Read-WhmsPinnedRuntimeConfig $Publish $pins
    $Context.sourceArchiveSha256 = '0' * 64
    $Context.observedToolchain = [ordered]@{
        dotnetExecutable = 'synthetic-fixture'; sdk = $pins.sdk
        installedRuntimes = @("Microsoft.NETCore.App $($pins.runtime) [fixture]", "Microsoft.AspNetCore.App $($pins.runtime) [fixture]")
        node = "v$($Context.inputs.toolVersions.node)"; npm = $Context.inputs.toolVersions.npm
        buildRuntimeOptions = $runtime; publishRuntimeOptions = $runtime
    }
    if ($Context.schemaVersion -eq 2) {
        $profile = $Context.inputs.buildProfile
        $target = '.NETCoreApp,Version=v10.0'
        $output = $intermediate = $state = $Publish
        if ($profile.targetRuntimeIdentifier) {
            $target += '/' + $profile.targetRuntimeIdentifier
            $output = Join-Path $Publish 'bin/win-x64'
            $intermediate = Join-Path $Publish 'obj/win-x64'
            $state = Join-Path $Publish 'obj/whms-laptop-win-x64'
        }
        @{ runtimeTarget = @{ name = $target }; targets = @{ $target = @{ 'MyWHMS.Web/1.0.0' = @{} } } } |
            ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $Publish 'MyWHMS.Web.deps.json')
        $Context.observedProfile = [ordered]@{
            configuration = $profile.configuration; targetFramework = $profile.targetFramework
            targetRuntimeIdentifier = $profile.targetRuntimeIdentifier; selfContained = $profile.selfContained
            lockFilePath = $profile.lockFilePath; lockSha256 = $Context.inputs.profileLock.sha256
            outputPath = $output; intermediateOutputPath = $intermediate; restoreStateDirectory = $state
            projectAssetsFile = Join-Path $state 'project.assets.json'
            restoredAssetsSha256 = 'A' * 64; finalAssetsSha256 = 'A' * 64
            buildDepsTarget = $target; publishDepsTarget = $target; publishNativeAssets = @()
        }
    }
}
