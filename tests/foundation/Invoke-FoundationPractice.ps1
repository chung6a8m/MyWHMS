#Requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$ReportDirectory)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
if (!$IsWindows) { throw 'The foundation practice requires Windows LocalDB and sqlcmd.' }

$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$head = git -C $root rev-parse --verify HEAD
if ($LASTEXITCODE -ne 0) { throw 'Could not resolve the source revision.' }

$id = [guid]::NewGuid().ToString('N')
$temp = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path
$scratch = Join-Path $temp "mywhms-foundation-$id"
$instance = "MyWhms00C_$id"
$report = [IO.Path]::GetFullPath($ReportDirectory)
$app = Join-Path $scratch 'src/MyWHMS.Web'
$project = Join-Path $app 'MyWHMS.Web.csproj'
$assembly = Join-Path $app 'bin/Release/net10.0/MyWHMS.Web.dll'
$migration = 'DefaultDB_20261207_0000_FoundationProbe.cs'
$assertSql = Join-Path $PSScriptRoot 'Assert-FoundationProbe.sql'
$typeCheck = Join-Path $root 'scripts/build/Test-TypeScript.ps1'
$instanceCreated = $false
$sql = $null
$receipt = [ordered]@{ head = $head; status = 'failed'; checks = [ordered]@{} }

function Invoke-Checked([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command failed with exit $LASTEXITCODE." }
}

function Find-SqlUtility([string]$Name, [string]$InstalledPath) {
    $command = Get-Command $Name -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) { return $command.Source }
    $file = Get-ChildItem -Path $InstalledPath -File -ErrorAction SilentlyContinue |
        Sort-Object { $_.VersionInfo.FileVersionRaw } -Descending | Select-Object -First 1
    if (!$file) { throw "$Name is required for the foundation practice." }
    return $file.FullName
}

function Invoke-Migration([string]$Database) {
    $oldConnection = $env:Data__Default__ConnectionString
    $oldProvider = $env:Data__Default__ProviderName
    try {
        $env:Data__Default__ConnectionString = "Server=(localdb)\$instance;Database=$Database;Integrated Security=true;Encrypt=false"
        $env:Data__Default__ProviderName = 'Microsoft.Data.SqlClient'
        Invoke-Checked dotnet @($assembly, 'migrate')
    } finally {
        $env:Data__Default__ConnectionString = $oldConnection
        $env:Data__Default__ProviderName = $oldProvider
    }
}

function Test-Probe([string]$Database, [int]$ExpectedRows, [int]$IsUpgrade) {
    Invoke-Checked $sqlcmd ($sql + @('-d', $Database, '-i', $assertSql,
        '-v', "BaselineVersions=$baselineVersions", "ExpectedRows=$ExpectedRows", "IsUpgrade=$IsUpgrade"))
}

function Remove-PracticeDirectory([string]$Parent, [string]$Name) {
    $directory = Join-Path $Parent $Name
    if (!(Test-Path -LiteralPath $directory -PathType Container)) { return }
    $item = Get-Item -LiteralPath $directory -Force
    if ($item.FullName -ne $directory -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Practice cleanup path changed.'
    }
    Remove-Item -LiteralPath $item.FullName -Recurse -Force
}

$localDb = Find-SqlUtility 'SqlLocalDB.exe' "$env:ProgramFiles/Microsoft SQL Server/*/Tools/Binn/SqlLocalDB.exe"
$sqlcmd = Find-SqlUtility 'SQLCMD.EXE' "$env:ProgramFiles/Microsoft SQL Server/Client SDK/ODBC/*/Tools/Binn/SQLCMD.EXE"
$null = New-Item -ItemType Directory -Force -Path $report
$null = New-Item -ItemType Directory -Path $scratch
Push-Location $scratch
try {
    $receipt.inputSha256 = [ordered]@{}
    $paths = foreach ($file in $PSCommandPath, $assertSql, (Join-Path $PSScriptRoot $migration), $typeCheck) {
        $relative = [IO.Path]::GetRelativePath($root, $file).Replace('\', '/')
        $receipt.inputSha256[$relative] = (Get-FileHash -LiteralPath $file).Hash
        $relative
    }
    $inputChanges = git -C $root status --porcelain=v1 --untracked-files=all -- @paths
    if ($LASTEXITCODE -ne 0) { throw 'Could not check the fixture revision.' }
    $receipt.inputsMatchHead = !$inputChanges

    $archive = Join-Path $scratch 'source.tar'
    Invoke-Checked git @('-C', $root, 'archive', '--format=tar', "--output=$archive", $head,
        '.node-version', 'global.json', 'NuGet.Config', 'MyWHMS.slnx', 'src/MyWHMS.Web')
    Invoke-Checked tar @('-xf', $archive)
    $receipt.sdk = dotnet --version
    $receipt.node = node --version
    $receipt.npm = npm --version
    $package = Get-Content -Raw -LiteralPath (Join-Path $app 'package.json') | ConvertFrom-Json
    if ($receipt.node -ne "v$((Get-Content -Raw .node-version).Trim())" -or $receipt.npm -ne $package.engines.npm) {
        throw 'Use the Node and npm versions pinned by the application.'
    }

    Invoke-Checked $localDb @('create', $instance)
    $instanceCreated = $true
    Invoke-Checked $localDb @('start', $instance)
    $sql = @('-S', "(localdb)\$instance", '-E', '-C', '-l', '15', '-b')
    $receipt.sqlVersion = (Invoke-Checked $sqlcmd ($sql + @('-h', '-1', '-W', '-Q',
        "SET NOCOUNT ON; SELECT CONVERT(varchar(32), SERVERPROPERTY('ProductVersion'));")) | Out-String).Trim()

    Invoke-Checked dotnet @('restore', 'MyWHMS.slnx', '--locked-mode')
    Push-Location $app
    try {
        $build = @('build', $project, '-c', 'Release', '--no-restore', '--tl:off')
        Invoke-Checked dotnet ($build + '-p:SkipTSBuild=true')
        Invoke-Migration FoundationUpgrade
        $negative = & $sqlcmd @sql -d FoundationUpgrade -i $assertSql -v BaselineVersions=0 ExpectedRows=0 IsUpgrade=1 2>&1
        $negativeExit = $LASTEXITCODE
        $negativeText = $negative -join "`n"
        $negativeText
        if ($negativeExit -eq 0 -or $negativeText -notmatch '\b51000\b' -or $negativeText -notmatch 'FoundationProbe table is missing') {
            throw 'The baseline must fail specifically because the probe table is absent.'
        }
        $receipt.checks.baseline = @{ exit = $negativeExit; expectedSqlError = 51000 }
        $versions = Invoke-Checked $sqlcmd ($sql + @('-d', 'FoundationUpgrade', '-h', '-1', '-W', '-Q',
            'SET NOCOUNT ON; SELECT Version FROM dbo.VersionInfo ORDER BY Version;'))
        # Use an alphanumeric SQLCMD variable value. ODBC sqlcmd splits values at punctuation.
        $baselineVersions = ($versions | ForEach-Object Trim | Where-Object { $_ }) -join 'x'
        if ($baselineVersions -cnotmatch '^[0-9]{14}(x[0-9]{14})*$') { throw 'Invalid baseline migration history.' }
        $receipt.baselineVersions = $baselineVersions.Split('x')
        Invoke-Checked $sqlcmd ($sql + @('-d', 'FoundationUpgrade', '-Q',
            "INSERT INTO dbo.Languages (LanguageId, LanguageName) VALUES (N'zz-00c', N'Upgrade sentinel');"))

        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $migration) -Destination (Join-Path $app "Migrations/DefaultDB/$migration")
        Invoke-Checked dotnet ($build + '-p:SkipTSBuild=true')
        Invoke-Migration FoundationUpgrade
        Test-Probe FoundationUpgrade 0 1
        $receipt.checks.upgrade = 'passed'
        Invoke-Migration FoundationFresh
        Test-Probe FoundationFresh 0 0
        $receipt.checks.fresh = 'passed'
        Invoke-Checked $sqlcmd ($sql + @('-d', 'FoundationFresh', '-Q',
            "INSERT INTO dbo.FoundationProbe (Label) VALUES (N'Repeat sentinel');"))
        Invoke-Migration FoundationFresh
        Test-Probe FoundationFresh 1 0
        $receipt.checks.repeat = 'passed'

        # Sergen reads project settings. Only the isolated export receives this connection.
        $settingsPath = Join-Path $app 'appsettings.json'
        $settings = Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
        $settings.Data.Default.ConnectionString = "Server=(localdb)\$instance;Database=FoundationFresh;Integrated Security=true;Encrypt=false"
        $settings.Data.Default.ProviderName = 'Microsoft.Data.SqlClient'
        $settings | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $settingsPath -Encoding utf8
        $receipt.sergen = (Get-Content -Raw .config/dotnet-tools.json | ConvertFrom-Json).tools.sergen.version
        Invoke-Checked dotnet @('sergen', 'g', '-prop:Configuration=Release', '--no-interactive', '--overwrite:no', '--connection-key',
            'Default', '--table', 'dbo.FoundationProbe', '--module', 'Foundation', '--identifier', 'FoundationProbe',
            '--permission', 'Administration:General', '--what', 'RSU')
        $files = @(Get-ChildItem -LiteralPath (Join-Path $app 'Modules/Foundation') -Recurse -File)
        $receipt.checks.scaffold = $files | ForEach-Object { [IO.Path]::GetRelativePath($app, $_.FullName).Replace('\', '/') } | Sort-Object
        $names = $files.Name
        foreach ($name in 'FoundationNavigation.cs', 'FoundationProbeRow.cs', 'FoundationProbeForm.cs', 'FoundationProbeColumns.cs',
            'FoundationProbeEndpoint.cs', 'FoundationProbePage.cs', 'FoundationProbeDialog.tsx', 'FoundationProbeGrid.tsx', 'FoundationProbePage.tsx',
            'FoundationProbeSaveHandler.cs', 'FoundationProbeListHandler.cs', 'FoundationProbeRetrieveHandler.cs',
            'FoundationProbeDeleteHandler.cs') {
            if ($name -notin $names) { throw "Sergen did not emit $name." }
        }
        $row = Get-Content -Raw -LiteralPath ($files | Where-Object Name -eq 'FoundationProbeRow.cs').FullName
        $endpoint = Get-Content -Raw -LiteralPath ($files | Where-Object Name -eq 'FoundationProbeEndpoint.cs').FullName
        foreach ($attribute in 'ReadPermission', 'ModifyPermission') {
            if (!$row.Contains(('[{0}("Administration:General")]' -f $attribute))) {
                throw "The row is missing the expected $attribute."
            }
        }
        foreach ($attribute in 'ServiceAuthorize', 'AuthorizeCreate', 'AuthorizeUpdate', 'AuthorizeDelete', 'AuthorizeRetrieve', 'AuthorizeList') {
            if (!$endpoint.Contains("$attribute(typeof(MyRow))")) { throw "The endpoint is missing $attribute." }
        }
        $receipt.checks.permissionAttributes = 'passed'

        # Compile the new C# row and generate ServerTypes before bundling its first TS imports.
        Invoke-Checked dotnet ($build + '-p:SkipTSBuild=true')
        $generated = Join-Path $app 'Modules/ServerTypes/Foundation'
        foreach ($name in 'FoundationProbeRow.ts', 'FoundationProbeForm.ts', 'FoundationProbeColumns.ts', 'FoundationProbeService.ts') {
            if (!(Test-Path -LiteralPath (Join-Path $generated $name) -PathType Leaf)) { throw "Missing ServerTypes file $name." }
        }
        Invoke-Checked dotnet $build
        & $typeCheck -ProjectPath $project
        $receipt.checks.buildAndTypes = 'passed'
        $receipt.status = 'passed'
    } finally { Pop-Location }
} finally {
    Pop-Location
    try {
        try {
            if ($instanceCreated) {
                try {
                    if ($sql) {
                        foreach ($database in 'FoundationFresh', 'FoundationUpgrade') {
                            Invoke-Checked $sqlcmd ($sql + @('-d', 'master', '-Q',
                                "IF DB_ID(N'$database') IS NOT NULL BEGIN ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database]; END;"))
                        }
                    }
                } finally {
                    Invoke-Checked $localDb @('stop', $instance, '-k')
                    Invoke-Checked $localDb @('delete', $instance)
                    $instanceRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Microsoft/Microsoft SQL Server Local DB/Instances'
                    Remove-PracticeDirectory $instanceRoot $instance
                }
            }
        } finally {
            Remove-PracticeDirectory $temp "mywhms-foundation-$id"
        }
        $receipt.cleanup = 'passed'
    } catch {
        $receipt.status = 'failed'
        $receipt.cleanup = 'failed'
        throw
    } finally {
        $receipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $report 'foundation-practice.json') -Encoding utf8
    }
}
