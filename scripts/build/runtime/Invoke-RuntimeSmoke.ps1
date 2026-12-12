[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PublishDirectory,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [string]$SqlServer,
    [string]$ExpectedPublishHead,
    [System.Collections.IDictionary]$ExpectedBuildContext
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$PSNativeCommandUseErrorActionPreference = $false
. (Join-Path $PSScriptRoot '../ToolchainPins.ps1')
if ([bool]$ExpectedPublishHead -ne [bool]$ExpectedBuildContext) { throw 'Supply both expected publish source and build context.' }
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$publish = [IO.Path]::GetFullPath($PublishDirectory)
$report = [IO.Path]::GetFullPath($ReportDirectory)
$pathComparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
if ($report.Equals($publish, $pathComparison) -or
    $report.StartsWith($publish.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar, $pathComparison)) {
    throw 'ReportDirectory must be outside PublishDirectory.'
}

$null = New-Item -ItemType Directory -Path $report -Force
$receiptPath = Join-Path $report 'runtime-smoke.json'
$receipt = [ordered]@{
    status = 'failed'
    head = $null
    artifactSourceSha = $null
    publishAssemblySha256 = $null
    os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
    architecture = [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString()
    powerShellVersion = $PSVersionTable.PSVersion.ToString()
    dotnetSdk = $null
    expectedToolchain = $null
    runtimeOptions = $null
    coreRuntime = $null
    aspNetCoreRuntime = $null
    sqlVersion = $null
    versions = @{}
    sql = $null
    assertions = @()
    errors = @()
}
$temp = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())
$scratch = Join-Path $temp ('wrs-' + [guid]::NewGuid().ToString('N').Substring(0, 12))
$ownedScratch = $null
$scratchCreated = $false
$observed = $null
$receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $receiptPath -Encoding utf8
$phase = 'checkout'
try {
    $head = & git -C $repoRoot rev-parse HEAD 2>$null
    if ($LASTEXITCODE -ne 0 -or $head -cnotmatch '^[0-9a-f]{40}$') { throw 'Git HEAD unavailable.' }
    $receipt.head = $head

    $phase = 'published input'
    $manifest = Join-Path (Split-Path -Parent $publish) 'publish-provenance.json'
    if ($ExpectedBuildContext -or (Get-Item -LiteralPath $manifest -Force -ErrorAction SilentlyContinue)) {
        . (Join-Path $PSScriptRoot '../QualificationCache.ps1')
        if (!$ExpectedBuildContext) {
            $ExpectedPublishHead = Assert-QualificationHead $repoRoot $head
            $ExpectedBuildContext = Get-QualificationBuildIdentity @{
                Repository = $repoRoot; SourceRef = $head; ToolchainSourceRef = $head; Configuration = 'Release'
            }
        }
    }
    $pins = Get-WhmsToolchainPins $repoRoot
    $receipt.expectedToolchain = $pins
    $verifiedInput = $publish
    if ($ExpectedBuildContext) {
        if ((Get-QualificationValueHash $ExpectedBuildContext.inputs.pins) -cne (Get-QualificationValueHash $pins)) {
            throw 'The expected publish context does not use the active exact toolchain.'
        }
        $ownedScratch = New-QualificationScratch $temp
        $scratch = $ownedScratch.path
        $verifiedInput = Join-Path $scratch 'app'
        $receipt.publishProvenance = Copy-QualifiedPublish $publish $verifiedInput $ExpectedPublishHead $ExpectedBuildContext
        $receipt.artifactSourceSha = $ExpectedPublishHead
    }
    $receipt.runtimeOptions = Read-WhmsPinnedRuntimeConfig $verifiedInput $pins
    $assemblyPath = Join-Path $verifiedInput 'MyWHMS.Web.dll'
    $receipt.publishAssemblySha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $assemblyPath).Hash
    if (Get-ChildItem -LiteralPath $verifiedInput -Recurse -File -Filter 'appsettings*.machine.json' -Force) {
        throw 'The publish directory contains machine-local settings.'
    }

    $phase = 'isolated SQL endpoint'
    if ($SqlServer) {
        if ($SqlServer -cnotmatch '^127\.0\.0\.1,([1-9][0-9]{0,4})$' -or [int]$Matches[1] -gt 65535) {
            throw 'Use a disposable SQL container at 127.0.0.1,<port>.'
        }
        if ([string]::IsNullOrEmpty($env:MYWHMS_SMOKE_SQL_PASSWORD)) {
            throw 'Set MYWHMS_SMOKE_SQL_PASSWORD for the disposable SQL container.'
        }
        $sqlTarget = $SqlServer
    } else {
        if (!$IsWindows) { throw 'Specify a disposable loopback SQL container on Linux.' }
        $localDb = Get-Command SqlLocalDB.exe -CommandType Application -ErrorAction SilentlyContinue
        if ($localDb) {
            $sqlTarget = $localDb.Source
        } else {
            $sqlTarget = Get-ChildItem -Path "$env:ProgramFiles/Microsoft SQL Server/*/Tools/Binn/SqlLocalDB.exe" -File |
                Sort-Object { $_.VersionInfo.FileVersionRaw } -Descending |
                Select-Object -First 1 -ExpandProperty FullName
        }
        if (!$sqlTarget) { throw 'SQL Server Express LocalDB is required for a Windows smoke without -SqlServer.' }
    }

    $phase = 'fixture preparation'
    $app = Join-Path $scratch 'app'
    if (!$ownedScratch) {
        $null = New-Item -ItemType Directory -Path $scratch
        $scratchCreated = $true
        Copy-Item -LiteralPath $publish -Destination $app -Recurse
    }
    $project = Join-Path $scratch 'RuntimeFixture.csproj'
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RuntimeFixture.csproj') -Destination $project
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RuntimeFixture.cs') -Destination $scratch

    $phase = 'fixture compilation'
    Push-Location $repoRoot
    try {
        $sdk = & dotnet --version 2>$null
        if ($LASTEXITCODE -ne 0 -or $sdk -cne $pins.sdk) { throw 'Pinned .NET SDK unavailable.' }
        $receipt.dotnetSdk = $sdk
        $buildOutput = & dotnet build $project -c Release -o (Join-Path $scratch 'fixture') "-p:SmokePublishDirectory=$app" --nologo 2>&1
        if ($LASTEXITCODE -ne 0) {
            $codes = [regex]::Matches(($buildOutput -join "`n"), '\berror ([A-Z]{2,}[0-9]{3,})\b') |
                ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique -First 8
            $receipt.errors += 'dotnet build exit ' + $LASTEXITCODE + ' ' + ($codes -join ', ')
            throw 'Runtime fixture compilation failed.'
        }
    } finally {
        Pop-Location
    }

    $phase = 'published runtime'
    $nativeArguments = @()
    if ($ExpectedPublishHead -and $ExpectedPublishHead -cne $head) { $nativeArguments += '--historical' }
    if ($ExpectedBuildContext -and $ExpectedBuildContext.inputs.buildProfile.name -ceq 'LaptopWinX64') {
        $nativeArguments += '--laptop-win-x64'
    }
    $helperReceipt = Join-Path $scratch 'fixture-receipt.json'
    $fixture = Join-Path $app 'RuntimeFixture.dll'
    Copy-Item -LiteralPath (Join-Path $scratch 'fixture/RuntimeFixture.dll') -Destination $fixture
    Push-Location $app
    try {
        & dotnet exec --depsfile ./MyWHMS.Web.deps.json --runtimeconfig ./MyWHMS.Web.runtimeconfig.json $fixture $helperReceipt $sqlTarget @nativeArguments *> $null
        $fixtureExit = $LASTEXITCODE
    } finally {
        Pop-Location
    }

    if ((Test-Path -LiteralPath $helperReceipt -PathType Leaf) -and (Get-Item -LiteralPath $helperReceipt).Length -le 64KB) {
        $observed = Get-Content -LiteralPath $helperReceipt -Raw | ConvertFrom-Json -AsHashtable
        foreach ($field in @('sqlVersion', 'framework', 'coreRuntime', 'aspNetCoreRuntime', 'processArchitecture',
            'applicationExecutable', 'applicationCoreClr', 'versions', 'sql', 'assertions', 'errors')) {
            $receipt[$field] = $observed[$field]
        }
    }
    if ($fixtureExit -ne 0 -or $observed.status -ne 'passed') {
        $receipt.errors += "Runtime fixture exit $fixtureExit."
    } elseif ($receipt.coreRuntime -cne $pins.runtime -or $receipt.aspNetCoreRuntime -cne $pins.runtime) {
        $receipt.errors += 'The executing fixture did not load both exact pinned shared frameworks.'
    } else {
        $receipt.status = 'passed'
    }
} catch {
    $receipt.errors += "$phase failed ($($_.Exception.GetType().Name))."
    # Only explicit harness errors can be forwarded. OS, SDK and app messages may include local data.
    if ($_.Exception -is [System.Management.Automation.RuntimeException] -and
        $_.Exception.Message -in @(
            'Git HEAD unavailable.', 'The publish directory contains machine-local settings.',
            'Use a disposable SQL container at 127.0.0.1,<port>.', 'Set MYWHMS_SMOKE_SQL_PASSWORD for the disposable SQL container.',
            'Specify a disposable loopback SQL container on Linux.',
            'SQL Server Express LocalDB is required for a Windows smoke without -SqlServer.',
            'Pinned .NET SDK unavailable.', 'Runtime fixture compilation failed.'
        )) {
        $receipt.errors += $_.Exception.Message
    }
} finally {
    $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $receiptPath -Encoding utf8
    try {
        if ($ownedScratch) {
            Remove-QualificationScratch $ownedScratch
        } elseif ($scratchCreated) {
            $resolvedScratch = (Resolve-Path -LiteralPath $scratch).Path
            if ($resolvedScratch -ne $scratch) { throw 'Scratch path changed.' }
            Remove-Item -LiteralPath $resolvedScratch -Recurse -Force
        }
    } catch {
        $receipt.status = 'failed'
        $receipt.errors += "Scratch cleanup failed ($($_.Exception.GetType().Name))."
        $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $receiptPath -Encoding utf8
    }
}
if ($receipt.status -ne 'passed') {
    throw 'Published runtime smoke failed. See runtime-smoke.json in the report directory.'
}
Write-Host 'Published runtime smoke passed. See runtime-smoke.json in the report directory.'
