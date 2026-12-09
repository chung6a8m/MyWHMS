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
}
