#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $root 'tests/foundation/Remove-FoundationPractice.ps1')
$temp = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path
$prefix = 'mywhms-provenance-test-' + [guid]::NewGuid().ToString('N')
$scratch = Join-Path $temp $prefix
$repo = Join-Path $scratch 'repo'
$sample = Join-Path $scratch 'sample/published'
$manifest = Join-Path $scratch 'sample/publish-provenance.json'
$buildScript = Join-Path $repo 'scripts/build/Invoke-BuildSmoke.ps1'
$acceptance = Join-Path $repo 'tests/masterdata/Invoke-MasterDataAcceptance.ps1'

function Invoke-TestGit([string[]]$Arguments) {
    git -C $repo @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Fixture git exited $LASTEXITCODE." }
}

function Assert-Rejected([string]$Name, [string]$Expected, [scriptblock]$Action) {
    try { & $Action | Out-Host } catch {
        if ($_.Exception.Message -notlike "*$Expected*") { throw "$Name failed for the wrong reason. $($_.Exception.Message)" }
        Write-Host "$Name rejected."
        return
    }
    throw "$Name unexpectedly succeeded."
}

function Assert-AcceptanceRejected([string]$Name, [string]$Expected) {
    $report = Join-Path $scratch "rejected-$Name"
    Assert-Rejected $Name $Expected {
        & $acceptance -ApplicationDirectory $sample -ReportDirectory $report
    }
    $receipt = Get-Content -LiteralPath (Join-Path $report 'master-data-acceptance.json') -Raw | ConvertFrom-Json
    if ($receipt.status -cne 'failed' -or $receipt.sdk -or $receipt.sqlVersion -or $receipt.checks.PSObject.Properties.Name) {
        throw "$Name did not fail before the build and runtime checks."
    }
}

$null = New-Item -ItemType Directory -Path $scratch
try {
    $inputs = @('scripts/build/Invoke-BuildSmoke.ps1', 'scripts/build/QualificationProvenance.ps1',
        'tests/masterdata/Invoke-MasterDataAcceptance.ps1', 'tests/foundation/Remove-FoundationPractice.ps1')
    foreach ($input in $inputs) {
        $source = Join-Path $root $input
        if (!(Test-Path -LiteralPath $source)) { continue }
        $destination = Join-Path $repo $input
        $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $destination))
        Copy-Item -LiteralPath $source -Destination $destination
    }
    $null = [IO.Directory]::CreateDirectory((Join-Path $repo 'src/MyWHMS.Web'))
    $appInput = Join-Path $repo 'src/MyWHMS.Web/BuildInput.cs'
    $testInput = Join-Path $repo 'tests/masterdata/TestInput.cs'
    Set-Content -LiteralPath $appInput -Value '// app input'
    Set-Content -LiteralPath $testInput -Value '// test input'
    Invoke-TestGit @('init', '--quiet')
    Invoke-TestGit @('config', 'core.autocrlf', 'false')
    Invoke-TestGit @('add', '--all')
    Invoke-TestGit @('-c', 'user.name=Provenance Test', '-c', 'user.email=test@example.invalid', 'commit', '--quiet', '-m', 'Fixture inputs')

    Add-Content -LiteralPath $testInput -Value '// dirty test input'
    Assert-AcceptanceRejected 'dirty-test-input' 'Qualification inputs differ from HEAD'
    Invoke-TestGit @('restore', '--', 'tests/masterdata/TestInput.cs')
    Add-Content -LiteralPath $appInput -Value '// dirty build input'
    Assert-Rejected 'dirty-build-input' 'Qualification inputs differ from HEAD' {
        & $buildScript -Qualification -ReportDirectory (Join-Path $scratch 'dirty-build-report')
    }
    Invoke-TestGit @('restore', '--', 'src/MyWHMS.Web/BuildInput.cs')
    $untrackedInput = Join-Path $repo 'Directory.Build.props'
    Set-Content -LiteralPath $untrackedInput -Value '<Project />'
    Assert-AcceptanceRejected 'untracked-root-build-input' 'Qualification inputs differ from HEAD'
    [IO.File]::Delete($untrackedInput)

    . (Join-Path $repo 'scripts/build/QualificationProvenance.ps1')
    $head = Invoke-TestGit @('rev-parse', 'HEAD')
    $null = [IO.Directory]::CreateDirectory((Join-Path $sample 'wwwroot/esm'))
    $null = [IO.Directory]::CreateDirectory((Join-Path $sample 'wwwroot/Content'))
    $module = Join-Path $sample 'wwwroot/esm/feature.js'
    $resource = Join-Path $sample 'wwwroot/Content/strings.json'
    foreach ($path in 'MyWHMS.Web.dll', 'MyWHMS.Web.deps.json', 'MyWHMS.Web.runtimeconfig.json', 'appsettings.json') {
        Set-Content -LiteralPath (Join-Path $sample $path) -Value $path
    }
    Set-Content -LiteralPath $module -Value 'export const id = "original";'
    Set-Content -LiteralPath $resource -Value '{"test":"localized"}'
    Assert-Rejected 'existing-publish-location' 'Qualification requires a fresh publish location' {
        & $buildScript -Qualification -ReportDirectory (Split-Path -Parent $sample)
    }
    Assert-AcceptanceRejected 'missing-manifest' 'Qualification publish manifest is missing'
    Write-PublishProvenance $manifest $head $sample

    $verifiedCopy = Join-Path $scratch 'verified'
    $result = Copy-QualifiedPublish $sample $verifiedCopy $head
    if ($result.fileCount -ne 6 -or $result.manifestSha256 -cne (Get-FileHash -LiteralPath $manifest).Hash -or
        (Get-Content -LiteralPath (Join-Path $verifiedCopy 'wwwroot/esm/feature.js') -Raw) -notmatch 'original') {
        throw 'The clean publish receipt did not bind the copied files to the manifest.'
    }
    Write-Host 'Clean publish verified and copied.'

    Set-Content -LiteralPath $module -Value 'export const id = "different";'
    Assert-AcceptanceRejected 'mixed-esm' 'Publish fingerprint mismatch'
    Set-Content -LiteralPath $module -Value 'export const id = "original";'
    [IO.File]::Delete($resource)
    Assert-AcceptanceRejected 'missing-resource' 'Publish fingerprint mismatch'
    Set-Content -LiteralPath $resource -Value '{"test":"localized"}'
    $extra = Join-Path $sample 'wwwroot/Content/extra.json'
    Set-Content -LiteralPath $extra -Value '{}'
    Assert-AcceptanceRejected 'extra-resource' 'Publish fingerprint mismatch'
    [IO.File]::Delete($extra)

    Invoke-TestGit @('-c', 'user.name=Provenance Test', '-c', 'user.email=test@example.invalid', 'commit', '--quiet', '--allow-empty', '-m', 'Successor revision')
    Assert-AcceptanceRejected 'stale-head' 'Publish provenance HEAD mismatch'
} finally {
    Remove-PracticeDirectory $temp $prefix
}
