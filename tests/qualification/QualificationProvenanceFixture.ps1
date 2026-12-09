function New-TestQualificationContext([string]$Head, [System.Collections.IDictionary]$Pins, [string]$BuildMarker = 'fixture') {
    $inventory = @([ordered]@{ path = 'source.txt'; mode = '100644'; blob = '1' * 40 })
    $overlay = [ordered]@{ schemaVersion = 1; edits = @() }
    $inputs = [ordered]@{
        sourceSha = $Head; sourceTree = '1' * 40; sourceInventorySha256 = Get-QualificationValueHash $inventory
        pins = $Pins; sourceDeclaredPins = $Pins; buildProperties = [ordered]@{ configuration = 'Release' }; buildMarker = $BuildMarker
        overlay = $overlay; overlaySha256 = Get-QualificationValueHash $overlay
        toolVersions = [ordered]@{ node = '24.0.0'; npm = '11.0.0' }
    }
    [ordered]@{ schemaVersion = 1; key = Get-QualificationValueHash $inputs; activeToolchainSourceSha = $Head
        sourceInventory = $inventory; sourceDeclaredPins = $Pins; inputs = $inputs }
}

function Write-TestQualificationRuntimeConfig([string]$Publish, [System.Collections.IDictionary]$Pins) {
    $options = @{ tfm = $Pins.tfm; rollForward = 'Disable'; frameworks = @(
        @{ name = 'Microsoft.NETCore.App'; version = $Pins.runtime }, @{ name = 'Microsoft.AspNetCore.App'; version = $Pins.runtime }) }
    @{ runtimeOptions = $options } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $Publish 'MyWHMS.Web.runtimeconfig.json')
}
