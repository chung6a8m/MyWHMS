[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PublishDirectory,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [Parameter(Mandatory)][string]$ExpectedPublishHead,
    [Parameter(Mandatory)][string]$ExpectedPublishAssemblySha256,
    [switch]$DisposableServer
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$PSNativeCommandUseErrorActionPreference = $false
. (Join-Path $PSScriptRoot 'QualificationBuildIdentity.ps1')
. (Join-Path $PSScriptRoot 'QualificationStorage.ps1')
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$publish = Get-QualificationPlainDirectory $PublishDirectory -Existing
$report = Get-QualificationPlainDirectory $ReportDirectory
Assert-QualificationDisjointDirectories @($repo, $publish, $report)
if (Test-Path -LiteralPath (Join-Path $report 'postgres-smoke.json')) { throw 'Choose a fresh PostgreSQL report directory; prior evidence is retained.' }
$null = [IO.Directory]::CreateDirectory($report)
$receiptPath = Join-Path $report 'postgres-smoke.json'
$receipt = [ordered]@{
    schemaVersion = 'whms-pg01-adapter-v1'; status = 'FAIL'; phase = 'setup'
    artifactSourceSha = $ExpectedPublishHead; expectedAssemblySha256 = $ExpectedPublishAssemblySha256
    fixtureSourceSha = $null; buildProfile = 'Default'; publishProvenance = $null
    fixtureInputs = @(); fixtureAssemblySha256 = $null; fixtureExit = $null; fixture = $null
    toolchain = $null; errors = @(); scratchCleanup = 'NOT_CREATED'; logHashes = @{}; partialLogHashes = @{}
    hosted = @{ 'PG01-10' = 'PENDING'; 'PG01-11' = 'PENDING'; 'PG01-12' = 'PENDING_COMPOSITE' }
    ci = @{ githubSha = $env:GITHUB_SHA; runId = $env:GITHUB_RUN_ID; runAttempt = $env:GITHUB_RUN_ATTEMPT;
        repository = $env:GITHUB_REPOSITORY; workflow = $env:GITHUB_WORKFLOW; job = $env:GITHUB_JOB }
}
function Save-PostgresReceipt {
    $temporary = "$receiptPath.tmp"
    $receipt | ConvertTo-Json -Depth 100 | Set-Content -LiteralPath $temporary -Encoding utf8
    Move-Item -LiteralPath $temporary -Destination $receiptPath -Force
}
$scratch = $null
Save-PostgresReceipt
try {
    if (!$DisposableServer) { throw 'Explicit -DisposableServer is required.' }
    if ([string]::IsNullOrWhiteSpace($env:WHMS_PG_ADMIN_CONNECTION)) { throw 'Set WHMS_PG_ADMIN_CONNECTION in the environment.' }
    if ($ExpectedPublishHead -cnotmatch '^[0-9a-f]{40}$' -or $ExpectedPublishAssemblySha256 -notmatch '^[0-9a-f]{64}$') { throw 'Expected full source SHA and assembly SHA-256 are required.' }
    $head = Assert-QualificationHead $repo
    $receipt.fixtureSourceSha = $head
    Assert-QualificationToolchainEnvironment
    $pins = Get-WhmsToolchainPins $repo
    Assert-QualificationInstalledToolchain $pins
    $dotnet = (Get-Command dotnet -CommandType Application -TotalCount 1).Source
    $sdk = & $dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdk -cne $pins.sdk) { throw 'The executing SDK is not the exact pinned version.' }
    $receipt.toolchain = @{ pins = $pins; sdk = $sdk; dotnet = $dotnet; runtimes = @(& $dotnet --list-runtimes); powerShell = $PSVersionTable.PSVersion.ToString() }
    $context = Get-QualificationBuildIdentity @{ Repository = $repo; SourceRef = $ExpectedPublishHead; ToolchainSourceRef = $ExpectedPublishHead; Configuration = 'Release'; BuildProfile = 'Default' }
    if ((Get-QualificationValueHash $context.inputs.pins) -cne (Get-QualificationValueHash $pins)) { throw 'Publication does not use the active exact toolchain.' }
    $receipt.phase = 'qualified publication'
    $scratchRoot = Join-Path ([IO.Path]::GetTempPath()) 'mywhms-pg'
    Assert-QualificationDisjointDirectories @($repo, $publish, $report, $scratchRoot)
    $scratch = New-QualificationScratch $scratchRoot
    $receipt.scratchCleanup = 'PENDING'
    $app = Join-Path $scratch.path 'app'
    $receipt.publishProvenance = Copy-QualifiedPublish $publish $app $ExpectedPublishHead $context
    $receipt.runtimeOptions = Read-WhmsPinnedRuntimeConfig $app $pins
    $actualAssembly = (Get-FileHash -LiteralPath (Join-Path $app 'MyWHMS.Web.dll') -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualAssembly -cne $ExpectedPublishAssemblySha256.ToLowerInvariant()) { throw 'Qualified application assembly does not match the caller expected SHA-256.' }
    $receipt.publishAssemblySha256 = $actualAssembly
    $fixtureSource = Join-Path $repo 'tests/postgres'
    $compile = Join-Path $scratch.path 'compile'
    $null = [IO.Directory]::CreateDirectory($compile)
    $inputs = @(Get-ChildItem -LiteralPath $fixtureSource -File | Where-Object Extension -In '.cs', '.csproj')
    foreach ($input in $inputs) { Copy-Item -LiteralPath $input.FullName -Destination $compile }
    $receipt.fixtureInputs = @(foreach ($input in $inputs) { @{ path = "tests/postgres/$($input.Name)"; sha256 = (Get-FileHash -LiteralPath $input.FullName -Algorithm SHA256).Hash.ToLowerInvariant() } })
    $receipt.adapterSha256 = (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $receipt.phase = 'fixture compilation'
    Save-PostgresReceipt
    Push-Location $repo
    try {
        & $dotnet build (Join-Path $compile 'PostgresFixture.csproj') -c Release -o (Join-Path $scratch.path 'fixture') "-p:SmokePublishDirectory=$app" --nologo 1> (Join-Path $report 'compile.stdout.log') 2> (Join-Path $report 'compile.stderr.log')
        $compileExit = $LASTEXITCODE
    } finally { Pop-Location }
    $receipt.compileExit = $compileExit
    if ($compileExit -ne 0) { throw "PostgreSQL fixture compilation failed with exit $compileExit." }
    $fixtureAssembly = Join-Path $scratch.path 'fixture/PostgresFixture.dll'
    $receipt.fixtureAssemblySha256 = (Get-FileHash -LiteralPath $fixtureAssembly -Algorithm SHA256).Hash.ToLowerInvariant()
    Copy-Item -LiteralPath $fixtureAssembly -Destination $app
    $receipt.phase = 'fixture execution'
    Save-PostgresReceipt
    Push-Location $app
    try {
        & $dotnet exec --depsfile ./MyWHMS.Web.deps.json --runtimeconfig ./MyWHMS.Web.runtimeconfig.json ./PostgresFixture.dll $report $ExpectedPublishHead $head --disposable 1> (Join-Path $report 'fixture.stdout.log') 2> (Join-Path $report 'fixture.stderr.log')
        $receipt.fixtureExit = $LASTEXITCODE
    } finally { Pop-Location }
    $inner = Join-Path $report 'fixture.json'
    if (!(Test-Path -LiteralPath $inner -PathType Leaf)) { throw 'The PostgreSQL fixture did not retain its required receipt.' }
    $receipt.fixture = Get-Content -LiteralPath $inner -Raw | ConvertFrom-Json -AsHashtable
    $receipt.fixtureReceiptSha256 = (Get-FileHash -LiteralPath $inner -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($receipt.fixtureExit -ne 0 -or $receipt.fixture.status -cne 'PASS' -or $receipt.fixture.artifactSourceSha -cne $ExpectedPublishHead -or
        $receipt.fixture.fixtureSourceSha -cne $head -or $receipt.fixture.facts.artifacts.'MyWHMS.Web.dll' -cne $actualAssembly -or
        $receipt.fixture.facts.artifacts.'PostgresFixture.dll' -cne $receipt.fixtureAssemblySha256 -or $receipt.fixture.completenessErrors.Count -ne 0) {
        throw 'Required PostgreSQL local cases or exact source/artifact reconciliation failed.'
    }
    $receipt.status = 'PASS'
    $receipt.phase = 'complete'
} catch {
    # Configuration never enters diagnostics; exception chains/SQLSTATE are retained by the fixture.
    $receipt.errors += @{ phase = $receipt.phase; type = $_.Exception.GetType().FullName; message = $_.Exception.Message; detail = $_.ScriptStackTrace }
} finally {
    if ($scratch) {
        try { Remove-QualificationScratch $scratch; $receipt.scratchCleanup = 'REMOVED' }
        catch { $receipt.status = 'FAIL'; $receipt.scratchCleanup = 'FAILED'; $receipt.errors += @{ phase = 'scratch cleanup'; type = $_.Exception.GetType().FullName; message = $_.Exception.Message } }
    }
    try {
        foreach ($log in Get-ChildItem -LiteralPath $report -File -Recurse -Filter '*.log') {
            $relative = [IO.Path]::GetRelativePath($report, $log.FullName)
            $hash = (Get-FileHash -LiteralPath $log.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($receipt.fixture -and $receipt.fixture.undrainedLogs -contains $relative) { $receipt.partialLogHashes[$relative] = $hash }
            else { $receipt.logHashes[$relative] = $hash }
        }
    } catch {
        $receipt.status = 'FAIL'
        $receipt.errors += @{ phase = 'completed log hashes'; type = $_.Exception.GetType().FullName; message = $_.Exception.Message }
    }
    Save-PostgresReceipt
}
if ($receipt.status -cne 'PASS') { throw 'PostgreSQL foundation smoke failed; retained receipts and logs identify the original failure.' }
Write-Host 'PostgreSQL foundation local cases passed. Hosted PG01-10..12 remain pending actual CI reconciliation.'
