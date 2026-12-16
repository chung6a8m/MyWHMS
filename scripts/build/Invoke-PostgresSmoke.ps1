[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PublishDirectory,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [Parameter(Mandatory)][string]$ExpectedPublishHead,
    [Parameter(Mandatory)][string]$ExpectedPublishAssemblySha256,
    [switch]$DisposableServer,
    # Temporary Task 1 baseline diagnostic; not a PG02 or PG03A runtime selector.
    [switch]$PG03AInitialRed,
    [ValidateSet('PG01', 'PG02', 'PG03A')][string]$Stage = 'PG01',
    [ValidateSet('Full', 'Schema', 'Names', 'Catalog', 'Uom', 'Scope', 'Http', 'Browser', 'Locks')][string]$CheckSet = 'Full',
    [string]$BaselinePublishDirectory,
    [string]$BaselineSourceRepository,
    [string]$ExpectedBaselineHead,
    [string]$ExpectedBaselineAssemblySha256,
    [string]$BaselineToolchainSourceRef
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$PSNativeCommandUseErrorActionPreference = $false
. (Join-Path $PSScriptRoot 'QualificationBuildIdentity.ps1')
. (Join-Path $PSScriptRoot 'QualificationStorage.ps1')
# All path/source/artifact admission is read-only and precedes report/scratch creation.
$repo = Get-QualificationPlainDirectory (Join-Path $PSScriptRoot '../..') -Existing
$publish = Get-QualificationPlainDirectory $PublishDirectory -Existing
$report = Get-QualificationPlainDirectory $ReportDirectory
$scratchRoot = Join-Path ([IO.Path]::GetTempPath()) 'mywhms-pg'
$needsBaseline = $Stage -ceq 'PG02' -and $CheckSet -cin 'Full', 'Schema'
$baselineArguments = @($BaselinePublishDirectory, $BaselineSourceRepository, $ExpectedBaselineHead, $ExpectedBaselineAssemblySha256, $BaselineToolchainSourceRef)
$baselineArgumentCount = @($baselineArguments | Where-Object { ![string]::IsNullOrWhiteSpace($_) }).Count
if ($Stage -cnotin 'PG01', 'PG02', 'PG03A' -or $CheckSet -cnotin 'Full', 'Schema', 'Names', 'Catalog', 'Uom', 'Scope', 'Http', 'Browser', 'Locks' -or
    ($Stage -ceq 'PG01' -and $CheckSet -cne 'Full') -or ($Stage -ceq 'PG02' -and $CheckSet -ceq 'Locks') -or
    ($Stage -ceq 'PG03A' -and ($CheckSet -cne 'Locks' -or !$PSBoundParameters.ContainsKey('Stage') -or !$PSBoundParameters.ContainsKey('CheckSet'))) -or
    ($needsBaseline -and $baselineArgumentCount -ne 5) -or (!$needsBaseline -and $baselineArgumentCount -ne 0)) {
    throw 'PG01 Full; PG02 closed catalog sets; PG03A Locks only. Baseline arguments are required exactly for PG02 Schema/Full.'
}
if (!$DisposableServer) { throw 'Explicit -DisposableServer is required.' }
if ($PG03AInitialRed -and ($Stage -cne 'PG02' -or $CheckSet -cne 'Full')) { throw 'Historical initial RED requires the original PG02 Full publication route.' }
if ([string]::IsNullOrWhiteSpace($env:WHMS_PG_ADMIN_CONNECTION)) { throw 'Set WHMS_PG_ADMIN_CONNECTION in the environment.' }
if ($ExpectedPublishHead -cnotmatch '^[0-9a-f]{40}$' -or $ExpectedPublishAssemblySha256 -cnotmatch '^[0-9a-fA-F]{64}$') { throw 'Expected full source SHA and assembly SHA-256 are required.' }
$paths = @($repo, $publish, $report, $scratchRoot)
$baselinePublish = $null
$baselineRepository = $null
if ($needsBaseline) {
    if ($ExpectedBaselineHead -cnotmatch '^[0-9a-f]{40}$' -or $ExpectedBaselineAssemblySha256 -cnotmatch '^[0-9a-fA-F]{64}$') { throw 'Expected full baseline source SHA and assembly SHA-256 are required.' }
    $baselinePublish = Get-QualificationPlainDirectory $BaselinePublishDirectory -Existing
    $baselineRepository = Get-QualificationPlainDirectory $BaselineSourceRepository -Existing
    $paths += $baselinePublish
    $comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    # A retained local baseline resolves from this repository. A hosted sibling must be wholly disjoint.
    if (!$baselineRepository.Equals($repo, $comparison)) { $paths += $baselineRepository }
}
Assert-QualificationDisjointDirectories $paths
if ((Test-Path -LiteralPath $report) -and @(Get-ChildItem -LiteralPath $report -Force).Count) { throw 'Choose a fresh empty PostgreSQL report directory; prior evidence is retained.' }
$head = Assert-QualificationHead $repo
if ($Stage -ceq 'PG03A' -and $head -cne $ExpectedPublishHead) { throw 'PG03A Locks requires exact current publication.' }
if ($PG03AInitialRed) {
    $legacyLockBlob = & git -C $repo rev-parse "${head}:src/MyWHMS.Web/Modules/Inventory/Services/InventoryLocks.cs"
    if ($LASTEXITCODE -ne 0 -or $legacyLockBlob -cne '8bb5db5479c93234c8f98e1dac0c3cf0a36957f7' -or $head -cne $ExpectedPublishHead) {
        throw 'Initial RED is admitted only against the unchanged legacy InventoryLocks source and exact current publication.'
    }
}
Assert-QualificationToolchainEnvironment
$pins = Get-WhmsToolchainPins $repo
Assert-QualificationInstalledToolchain $pins
$dotnet = (Get-Command dotnet -CommandType Application -TotalCount 1).Source
$sdk = & $dotnet --version
if ($LASTEXITCODE -ne 0 -or $sdk -cne $pins.sdk) { throw 'The executing SDK is not the exact pinned version.' }
$context = Get-QualificationBuildIdentity @{ Repository = $repo; SourceRef = $ExpectedPublishHead; ToolchainSourceRef = $ExpectedPublishHead; Configuration = 'Release'; BuildProfile = 'Default' }
if ((Get-QualificationValueHash $context.inputs.pins) -cne (Get-QualificationValueHash $pins)) { throw 'Publication does not use the active exact toolchain.' }
$currentQualified = Read-QualifiedPublish $publish $ExpectedPublishHead $context
if ($currentQualified.provenance.buildContext.activeToolchainSourceSha -cne $context.activeToolchainSourceSha) { throw 'Current publication active toolchain source differs from the requested ref.' }
$actualAssembly = (Get-FileHash -LiteralPath (Join-Path $publish 'MyWHMS.Web.dll') -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actualAssembly -cne $ExpectedPublishAssemblySha256.ToLowerInvariant()) { throw 'Qualified current assembly does not match the expected SHA-256.' }
$baselineContext = $null
$baselineQualified = $null
$baselineAssembly = $null
if ($needsBaseline) {
    $baselineContext = Get-QualificationBuildIdentity @{ Repository = $baselineRepository; SourceRef = $ExpectedBaselineHead; ToolchainSourceRef = $BaselineToolchainSourceRef; Configuration = 'Release'; BuildProfile = 'Default' }
    if ((Get-QualificationValueHash $baselineContext.inputs.pins) -cne (Get-QualificationValueHash $pins)) { throw 'Baseline does not use the active exact toolchain.' }
    $baselineQualified = Read-QualifiedPublish $baselinePublish $ExpectedBaselineHead $baselineContext
    if ($baselineQualified.provenance.buildContext.activeToolchainSourceSha -cne $baselineContext.activeToolchainSourceSha) { throw 'Baseline active toolchain source differs from the separately resolved requested ref.' }
    $baselineAssembly = (Get-FileHash -LiteralPath (Join-Path $baselinePublish 'MyWHMS.Web.dll') -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($baselineAssembly -cne $ExpectedBaselineAssemblySha256.ToLowerInvariant()) { throw 'Qualified baseline assembly does not match the expected SHA-256.' }
}
$null = [IO.Directory]::CreateDirectory($report)
$receiptPath = Join-Path $report 'postgres-smoke.json'
$receipt = [ordered]@{
    schemaVersion = $(if ($Stage -ceq 'PG03A') { 'whms-pg03a-adapter-v1' } elseif ($Stage -ceq 'PG02') { 'whms-pg02-adapter-v1' } else { 'whms-pg01-adapter-v1' }); status = 'FAIL'; phase = 'setup'
    stage = $Stage; checkSet = $CheckSet; qualificationEligible = $false; compositeQualificationEligible = $false
    checkedVector = @(); outstandingFull = @(); createdDatabaseVector = @(); paths = $paths
    artifactSourceSha = $ExpectedPublishHead; expectedAssemblySha256 = $ExpectedPublishAssemblySha256
    fixtureSourceSha = $head; buildProfile = 'Default'; publishProvenance = $null
    baselineSourceRepository = $baselineRepository; baselineToolchainSourceRef = $BaselineToolchainSourceRef
    baselinePublishProvenance = $null; baselineArtifact = $null; currentArtifact = $null
    fixtureInputs = @(); browserInputs = @(); fixtureAssemblySha256 = $null; fixtureExit = $null; fixture = $null
    toolchain = @{ pins = $pins; sdk = $sdk; dotnet = $dotnet; runtimes = @(& $dotnet --list-runtimes); powerShell = $PSVersionTable.PSVersion.ToString() }; errors = @(); scratchCleanup = 'NOT_CREATED'; logHashes = @{}; partialLogHashes = @{}
    hosted = $(if ($Stage -ceq 'PG03A') { @{ 'PG03A-12' = 'PENDING_COMPOSITE' } } elseif ($Stage -ceq 'PG02') { @{ 'PG02-12' = 'PENDING'; 'PG02-13' = 'PENDING'; 'PG02-14' = 'PENDING_COMPOSITE' } } else { @{ 'PG01-10' = 'PENDING'; 'PG01-11' = 'PENDING'; 'PG01-12' = 'PENDING_COMPOSITE' } })
    ci = @{ githubSha = $env:GITHUB_SHA; runId = $env:GITHUB_RUN_ID; runAttempt = $env:GITHUB_RUN_ATTEMPT;
        repository = $env:GITHUB_REPOSITORY; workflow = $env:GITHUB_WORKFLOW; job = $env:GITHUB_JOB }
}
function Save-PostgresReceipt {
    $temporary = "$receiptPath.tmp"
    $json = $receipt | ConvertTo-Json -Depth 100
    if ($receipt.fixture) {
        # Preserve the exact inner JSON number tokens, including numeric(19,6) and numeric(28,6).
        $outer = [System.Text.Json.Nodes.JsonNode]::Parse($json)
        $outer['fixture'] = [System.Text.Json.Nodes.JsonNode]::Parse([IO.File]::ReadAllText((Join-Path $report 'fixture.json')))
        $json = $outer.ToJsonString([System.Text.Json.JsonSerializerOptions]@{ WriteIndented = $true })
    }
    [IO.File]::WriteAllText($temporary, $json)
    Move-Item -LiteralPath $temporary -Destination $receiptPath -Force
}
$scratch = $null
Save-PostgresReceipt
try {
    $receipt.phase = 'qualified publications'
    $scratch = New-QualificationScratch $scratchRoot
    $receipt.scratchCleanup = 'PENDING'
    $receipt.scratch = $scratch
    $currentRoot = Join-Path $scratch.path 'current'
    $null = [IO.Directory]::CreateDirectory($currentRoot)
    $app = Join-Path $currentRoot 'published'
    $receipt.publishProvenance = Copy-QualifiedPublish $publish $app $ExpectedPublishHead $context
    Copy-Item -LiteralPath $currentQualified.manifestPath -Destination (Join-Path $currentRoot 'publish-provenance.json')
    $receipt.runtimeOptions = Read-WhmsPinnedRuntimeConfig $app $pins
    $receipt.currentCopyStorage = Get-QualificationDirectoryStorage 'current publication copy' $app $false
    if ($receipt.currentCopyStorage.status -cne 'MEASURED') { throw 'Current application copy storage observation is incomplete.' }
    $receipt.publishAssemblySha256 = $actualAssembly
    $receipt.currentArtifact = @{ directory = $app; sourceSha = $ExpectedPublishHead; assemblySha256 = $actualAssembly; manifestSha256 = $currentQualified.manifestSha256.ToLowerInvariant() }
    if ($needsBaseline) {
        $baselineRoot = Join-Path $scratch.path 'baseline'
        $null = [IO.Directory]::CreateDirectory($baselineRoot)
        $baselineApp = Join-Path $baselineRoot 'published'
        $receipt.baselinePublishProvenance = Copy-QualifiedPublish $baselinePublish $baselineApp $ExpectedBaselineHead $baselineContext
        Copy-Item -LiteralPath $baselineQualified.manifestPath -Destination (Join-Path $baselineRoot 'publish-provenance.json')
        $receipt.baselineRuntimeOptions = Read-WhmsPinnedRuntimeConfig $baselineApp $pins
        $receipt.baselineCopyStorage = Get-QualificationDirectoryStorage 'temporary baseline copy' $baselineApp $false
        if ($receipt.baselineCopyStorage.status -cne 'MEASURED') { throw 'Baseline application copy storage observation is incomplete.' }
        $receipt.baselineCopyLifetime = 'Baseline process disposed after upgrade setup; copy retained under the original scratch token until fixture final cleanup.'
        $receipt.baselineArtifact = @{ directory = $baselineApp; sourceSha = $ExpectedBaselineHead; assemblySha256 = $baselineAssembly; manifestSha256 = $baselineQualified.manifestSha256.ToLowerInvariant() }
    }
    $fixtureSource = Join-Path $repo 'tests/postgres'
    $compile = Join-Path $scratch.path 'compile'
    $null = [IO.Directory]::CreateDirectory($compile)
    $inputs = @(Get-ChildItem -LiteralPath $fixtureSource -File | Where-Object Extension -In '.cs', '.csproj')
    foreach ($input in $inputs) { Copy-Item -LiteralPath $input.FullName -Destination $compile }
    $receipt.fixtureInputs = @(foreach ($input in $inputs) { @{ path = "tests/postgres/$($input.Name)"; sha256 = (Get-FileHash -LiteralPath $input.FullName -Algorithm SHA256).Hash.ToLowerInvariant() } })
    if ($Stage -ceq 'PG02' -and $CheckSet -cin 'Browser', 'Full') {
        $browserInputs = @('tests/masterdata/Browser/exact-decimal.mjs', 'tests/masterdata/Browser/master-grid-excel.mjs',
            'tests/masterdata/Browser/accent-lookup.mjs', 'tests/masterdata/Browser/warehouse-scope.mjs',
            'tests/masterdata/Browser/browser-errors.mjs', 'tests/masterdata/Browser/package.json', 'tests/masterdata/Browser/package-lock.json')
        $receipt.browserInputs = @(foreach ($relative in $browserInputs) {
            $path = Join-Path $repo $relative
            @{ path = $relative; sha256 = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() }
        })
    }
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
    $artifactPlanPath = Join-Path $report 'artifact-plan.json'
    $artifactPlan = [ordered]@{
        current = $receipt.currentArtifact; baseline = $receipt.baselineArtifact; sourceRepository = $repo
        baselineSourceRepository = $baselineRepository; baselineToolchainSourceRef = $(if ($needsBaseline) { $baselineContext.activeToolchainSourceSha } else { $null })
        currentPublishDirectory = $publish; baselinePublishDirectory = $baselinePublish
        scratchRoot = $scratch.root; scratchPath = $scratch.path; scratchToken = $scratch.token; fixtureAssemblySha256 = $receipt.fixtureAssemblySha256
    }
    $artifactPlan | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $artifactPlanPath -Encoding utf8
    $receipt.artifactPlanSha256 = (Get-FileHash -LiteralPath $artifactPlanPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $receipt.phase = 'fixture execution'
    Save-PostgresReceipt
    Push-Location $app
    try {
        if (($Stage -ceq 'PG02' -and $CheckSet -ceq 'Full') -or $Stage -ceq 'PG03A') {
            & $dotnet exec --depsfile ./MyWHMS.Web.deps.json --runtimeconfig ./MyWHMS.Web.runtimeconfig.json ./PostgresFixture.dll --contract-probe 1> (Join-Path $report 'contract-probe.json') 2> (Join-Path $report 'contract-probe.stderr.log')
            if ($LASTEXITCODE -ne 0) { throw 'Full ledger, purpose or artifact contract probe failed.' }
        }
        if ($PG03AInitialRed) {
            $receipt.phase = 'PG03A initial RED diagnostic'
            Save-PostgresReceipt
            # Separate process and ownership-only receipt; PG02 Full ledger remains unchanged.
            $redDirectory = Join-Path $report 'pg03a-initial-red'
            $scanPattern = 'InventoryLocks[.]Acquire|InventoryWrites[.]Atomic|InventoryOperationIdentity[.]Lock|BusinessUnitOfWork[.]Begin|RequireActiveConnection|LockAuthorized|RequireForWrite|RequireAllForWrite|RequireForWarehouseChange|LockCompany|LockProduct|LockBaseUnitForChange|PermissionUpdateLock[.]|CommercialStockOperation[.]Execute|catch[[:space:]]*[(]|SqlState|ConstraintName|SqlException|PostgresException'
            & git -C $repo grep -n -E $scanPattern $head -- src/MyWHMS.Web/Modules src/MyWHMS.Web/Initialization 1> (Join-Path $report 'pg03a-source-scan.log') 2> (Join-Path $report 'pg03a-source-scan.stderr.log')
            if ($LASTEXITCODE -ne 0) { throw 'PG03A exact source scan failed.' }
            & $dotnet exec --depsfile ./MyWHMS.Web.deps.json --runtimeconfig ./MyWHMS.Web.runtimeconfig.json ./PostgresFixture.dll --pg03a-initial-red $redDirectory $ExpectedPublishHead $head --disposable --stage PG02 --check-set Full --artifacts $artifactPlanPath 1> (Join-Path $report 'pg03a-red.stdout.log') 2> (Join-Path $report 'pg03a-red.stderr.log')
            $redExit = $LASTEXITCODE
            $redPath = Join-Path $redDirectory 'red.json'
            if (!(Test-Path -LiteralPath $redPath -PathType Leaf)) { throw 'PG03A initial RED did not retain its result.' }
            $red = Get-Content -LiteralPath $redPath -Raw | ConvertFrom-Json -AsHashtable
            $receipt.pg03aInitialRed = @{
                exit = $redExit; path = 'pg03a-initial-red/red.json'; sha256 = (Get-FileHash -LiteralPath $redPath -Algorithm SHA256).Hash.ToLowerInvariant()
                status = $red.status; sourceSha = $red.sourceSha; fixtureSha = $red.fixtureSha; sqlState = $red.sqlState
                qualificationEligible = $false; legacyLockBlob = $legacyLockBlob
            }
            Save-PostgresReceipt
            if ($redExit -ne 1 -or $red.schemaVersion -cne 'whms-pg03a-initial-red-v1' -or $red.status -cne 'EXPECTED_RED' -or
                $red.sourceSha -cne $ExpectedPublishHead -or $red.fixtureSha -cne $head -or $red.assemblySha256 -cne $actualAssembly -or
                $red.fixtureAssemblySha256 -cne $receipt.fixtureAssemblySha256 -or $red.manifestSha256 -cne $receipt.currentArtifact.manifestSha256 -or
                $red.sqlState -cne '42601' -or $red.acquisitionReturned -ne $false -or $red.ownerActiveBefore -ne $true -or
                $red.serverVersionNumber -cne '180007' -or $red.driverVersion -cne '10.0.3.0' -or $red.runtimeVersion -cne '10.0.16' -or
                $null -eq $red.lockCountAfterOwner -or $red.lockCountAfterOwner -ne 0 -or $red.databaseRemoved -ne $true -or $red.qualificationEligible -ne $false) {
                throw 'PG03A initial RED did not establish the exact baseline failure and safe cleanup; no arbitrary failure is accepted.'
            }
            Write-Host "PG03A initial RED observed 42601 at exact source $head; runtime qualification remains false."
            $receipt.phase = 'fixture execution'
            Save-PostgresReceipt
        }
        & $dotnet exec --depsfile ./MyWHMS.Web.deps.json --runtimeconfig ./MyWHMS.Web.runtimeconfig.json ./PostgresFixture.dll $report $ExpectedPublishHead $head --disposable --stage $Stage --check-set $CheckSet --artifacts $artifactPlanPath 1> (Join-Path $report 'fixture.stdout.log') 2> (Join-Path $report 'fixture.stderr.log')
        $receipt.fixtureExit = $LASTEXITCODE
    } finally { Pop-Location }
    $inner = Join-Path $report 'fixture.json'
    if (!(Test-Path -LiteralPath $inner -PathType Leaf)) { throw 'The PostgreSQL fixture did not retain its required receipt.' }
    $receipt.fixture = Get-Content -LiteralPath $inner -Raw | ConvertFrom-Json -AsHashtable
    $receipt.fixtureReceiptSha256 = (Get-FileHash -LiteralPath $inner -Algorithm SHA256).Hash.ToLowerInvariant()
    $expectedStatus = if ($CheckSet -ceq 'Full') { 'PASS' } else { 'FOCUSED_PASS' }
    $receipt.checkedVector = $receipt.fixture.checkedVector
    $receipt.outstandingFull = $receipt.fixture.outstandingFull
    $receipt.createdDatabaseVector = $receipt.fixture.databases
    if ($receipt.fixtureExit -ne 0 -or $receipt.fixture.status -cne $expectedStatus -or $receipt.fixture.artifactSourceSha -cne $ExpectedPublishHead -or
        $receipt.fixture.fixtureSourceSha -cne $head -or $receipt.fixture.facts.artifacts.'MyWHMS.Web.dll' -cne $actualAssembly -or
        $receipt.fixture.facts.artifacts.'PostgresFixture.dll' -cne $receipt.fixtureAssemblySha256 -or $receipt.fixture.completenessErrors.Count -ne 0 -or
        $receipt.fixture.stage -cne $Stage -or $receipt.fixture.checkSet -cne $CheckSet -or
        $receipt.fixture.qualificationEligible -ne ($CheckSet -ceq 'Full') -or $receipt.fixture.compositeQualificationEligible -ne $false -or
        ($CheckSet -cne 'Full' -and !$receipt.fixture.outstandingFull.Count) -or
        ($CheckSet -ceq 'Full' -and $receipt.fixture.outstandingFull.Count -ne 0) -or
        (Compare-Object @($receipt.fixture.requiredVector | Sort-Object -CaseSensitive) @($receipt.fixture.checkedVector | Sort-Object -CaseSensitive))) {
        throw 'Required PostgreSQL local cases or exact source/artifact reconciliation failed.'
    }
    if ($needsBaseline -and ($receipt.fixture.baselineArtifact.sourceSha -cne $ExpectedBaselineHead -or
        $receipt.fixture.baselineArtifact.assemblySha256 -cne $baselineAssembly -or
        $receipt.fixture.baselineArtifact.manifestSha256 -cne $baselineQualified.manifestSha256.ToLowerInvariant())) {
        throw 'The separately qualified baseline identity was not retained by the fixture.'
    }
    if ($Stage -ceq 'PG03A') {
        # Exact source-authored 38-row Locks selection, not a count-only
        # diagnostic or a PG02 alias. Retain all remaining 44 Full rows.
        $locks = @($receipt.fixture.requiredVector)
        $checked = @($receipt.fixture.checkedVector)
        $diagnostics = @($receipt.fixture.facts.lockDiagnostics)
        $diagnosticIds = @($diagnostics | ForEach-Object { $_.id })
        $expectedDiagnostics = @($receipt.fixture.facts.expectedDiagnostics)
        $map = $receipt.fixture.facts.diagnosticMap
        if ($receipt.fixture.schemaVersion -cne 'whms-pg03a-fixture-v1' -or
            $receipt.fixture.currentArtifact.manifestSha256 -cne $receipt.currentArtifact.manifestSha256 -or
            $receipt.fixture.qualificationEligible -ne $false -or $receipt.fixture.compositeQualificationEligible -ne $false -or
            $receipt.fixture.primaryFailure -ne $null -or $receipt.fixture.cleanupFailures.Count -ne 0 -or
            $locks.Count -ne 38 -or $checked.Count -ne 38 -or
            @($locks | Sort-Object -CaseSensitive -Unique).Count -ne 38 -or
            @($checked | Sort-Object -CaseSensitive -Unique).Count -ne 38 -or
            (Compare-Object $locks $checked -CaseSensitive) -or
            @($receipt.fixture.assertions | Where-Object { $_.passed -ne $true }).Count -ne 0 -or
            $receipt.fixture.outstandingFull.Count -ne 44 -or
            @($receipt.fixture.outstandingFull | Where-Object { $_ -cmatch '^PG03A-0[1-5]/' }).Count -ne 0 -or
            $receipt.fixture.facts.databaseRemoved -ne $true -or $receipt.fixture.facts.processesStopped -ne $true -or
            $receipt.fixture.databases.Count -ne 1 -or $receipt.fixture.databases[0].purpose -cne 'locks' -or
            $receipt.fixture.facts.provider.serverVersionNumber -cne '180007' -or
            $receipt.fixture.facts.provider.driverVersion -cne '10.0.3.0' -or
            $receipt.fixture.facts.provider.runtimeVersion -cne '10.0.16' -or
            $diagnostics.Count -ne 98 -or $expectedDiagnostics.Count -ne 98 -or
            @($diagnosticIds | Sort-Object -CaseSensitive -Unique).Count -ne 98 -or
            @($diagnostics | Where-Object { $_.passed -ne $true }).Count -ne 0 -or
            (Compare-Object $expectedDiagnostics $diagnosticIds -CaseSensitive) -or
            $map.Count -ne 38 -or (Compare-Object @($map.Keys) $locks -CaseSensitive)) {
            throw 'PG03A Locks source, formal vector, provider or cleanup reconciliation failed.'
        }
        foreach ($assertion in $receipt.fixture.assertions) {
            $id = "$($assertion.case)/$($assertion.id)"
            $expected = @($map[$id])
            $actual = @($assertion.actual.observations)
            if (!$expected.Count -or $actual.Count -ne $expected.Count -or
                (Compare-Object $expected @($actual | ForEach-Object { $_.id }) -CaseSensitive) -or
                @($actual | Where-Object { $_.passed -ne $true }).Count -ne 0 -or
                @($expected | Where-Object { $_ -cnotin $diagnosticIds }).Count -ne 0) {
                throw "PG03A Locks proof mapping differs for $id."
            }
        }
    }
    $receipt.status = $expectedStatus
    $receipt.qualificationEligible = $receipt.fixture.qualificationEligible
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
    if ($receipt.status -cnotin 'PASS', 'FOCUSED_PASS') { $receipt.qualificationEligible = $false }
    Save-PostgresReceipt
}
if ($receipt.status -cnotin 'PASS', 'FOCUSED_PASS') { throw 'PostgreSQL fixture failed or is incomplete; retained receipts and logs identify the original failure.' }
Write-Host "PostgreSQL $Stage/$CheckSet $($receipt.status). QualificationEligible=$($receipt.qualificationEligible). Hosted/composite obligations remain separate."
