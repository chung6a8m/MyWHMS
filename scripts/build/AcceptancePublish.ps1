. (Join-Path $PSScriptRoot 'QualificationProvenance.ps1')
. (Join-Path $PSScriptRoot 'ToolchainPins.ps1')

function Copy-AcceptancePublish([string]$Repository, [string]$ActiveHead, [string]$Candidate,
    [string]$Destination, [string]$SourceHead, [System.Collections.IDictionary]$ExpectedBuildContext) {
    if (!$ExpectedBuildContext) {
        . (Join-Path $PSScriptRoot 'QualificationCache.ps1')
        $ExpectedBuildContext = Get-QualificationBuildIdentity @{
            Repository = $Repository; SourceRef = $SourceHead; ToolchainSourceRef = $ActiveHead; Configuration = 'Release'
        }
    } else {
        $pins = Get-WhmsToolchainPins $Repository
        if ((Get-QualificationValueHash $ExpectedBuildContext.inputs.pins) -cne (Get-QualificationValueHash $pins) -or
            $ExpectedBuildContext.inputs.buildProperties.configuration -cne 'Release') {
            throw 'Acceptance expected context differs from the active .NET pins or Release configuration.'
        }
    }
    Copy-QualifiedPublish $Candidate $Destination $SourceHead $ExpectedBuildContext
}
