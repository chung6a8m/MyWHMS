#requires -Version 7.4
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$script:Repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$script:DefaultWorkspace = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyWHMS/Dev'
$script:WorkspaceVersion = 1

function Assert-Name([string]$Name) {
    if ($Name -cnotmatch '^[A-Za-z][A-Za-z0-9_]{0,79}$') { throw "Invalid trial SQL name '$Name'." }
}

function Assert-Id([string]$Id) {
    if ($Id -cnotmatch '^[0-9a-f]{32}$') { throw 'Invalid trial resource identity.' }
}

function Get-TrialPathAttributes([string]$Path) {
    try { [IO.File]::GetAttributes($Path) }
    catch [IO.FileNotFoundException], [IO.DirectoryNotFoundException] { }
}

function Assert-PlainPath([string]$Path) {
    for ($item = [IO.FileInfo]::new($Path); $null -ne $item; $item = [IO.Directory]::GetParent($item.FullName)) {
        if ((Get-TrialPathAttributes $item.FullName) -band [IO.FileAttributes]::ReparsePoint) {
            throw "Trial paths must not use links or junctions: $($item.FullName)"
        }
    }
}

function Write-DevJson([string]$Path, [System.Collections.IDictionary]$Object) {
    Assert-PlainPath $Path
    $temporary = "$Path.$([guid]::NewGuid().ToString('N')).tmp"
    $bytes = [Text.Encoding]::UTF8.GetBytes(($Object | ConvertTo-Json -Depth 20))
    $stream = [IO.FileStream]::new($temporary, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
    try { $stream.Write($bytes); $stream.Flush($true) } finally { $stream.Dispose() }
    [IO.File]::Move($temporary, $Path, $true)
}

function Read-DevJson([string]$Path) {
    Assert-PlainPath $Path
    Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable
}

function Enter-DevWorkspace([string]$Workspace, [switch]$Create) {
    if (!$IsWindows) { throw 'Laptop trial requires Windows and PowerShell 7.4 or later.' }
    if (!$Workspace) { $Workspace = $script:DefaultWorkspace }
    $root = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($Workspace))
    $drive = [IO.DriveInfo]::new([IO.Path]::GetPathRoot($root))
    if ($drive.DriveType -ne 'Fixed' -or $drive.DriveFormat -ne 'NTFS' -or $root -eq $drive.RootDirectory.FullName -or
        $root -eq $script:Repository -or $root.StartsWith("$script:Repository\", [StringComparison]::OrdinalIgnoreCase) -or
        $script:Repository.StartsWith("$root\", [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Choose a dedicated workspace on a local NTFS drive outside the repository.'
    }
    Assert-PlainPath $root
    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User
    $system = [Security.Principal.SecurityIdentifier]::new('S-1-5-18')
    if (![IO.Directory]::Exists($root)) {
        if (!$Create) { return }
        $acl = [Security.AccessControl.DirectorySecurity]::new()
        $acl.SetOwner($sid)
        $acl.SetAccessRuleProtection($true, $false)
        foreach ($principal in @($sid, $system)) {
            $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($principal, 'FullControl',
                'ContainerInherit,ObjectInherit', 'None', 'Allow'))
        }
        [void][IO.FileSystemAclExtensions]::CreateDirectory($acl, $root)
    }
    $acl = Get-Acl -LiteralPath $root
    if ($acl.GetOwner([Security.Principal.SecurityIdentifier]) -ne $sid -or !$acl.AreAccessRulesProtected -or
        @($acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier]) | Where-Object {
            $_.IdentityReference -notin @($sid, $system)
        }).Count) { throw "Workspace must be private to the current Windows account and SYSTEM: $root" }
    $statePath = Join-Path $root 'workspace.json'
    $lockPath = Join-Path $root 'workspace.lock'
    if (!(Test-Path -LiteralPath $statePath) -and @(
        Get-ChildItem -LiteralPath $root -Force | Where-Object Name -ne 'workspace.lock'
    ).Count) { throw 'Unregistered workspace is not empty. Choose a new workspace.' }

    Assert-PlainPath $lockPath
    try { $lock = [IO.File]::Open($lockPath, 'OpenOrCreate', 'ReadWrite', 'None') }
    catch [IO.IOException] { throw "Workspace is locked by another trial command. Retry after it finishes: $root" }
    try {
        $state = $null
        if (Test-Path -LiteralPath $statePath) {
            $state = Read-DevJson $statePath
            if ($state.Version -ne $script:WorkspaceVersion -or $state.Root -ne $root -or
                $state.Repository -ne $script:Repository -or $state.Owner -ne $sid.Value) {
                throw 'Workspace version, location, repository or Windows owner does not match.'
            }
            Assert-Id $state.Id
            Assert-Name $state.Instance
            Assert-Name $state.DatabaseBase
            if ([int]$state.Port -lt 1024 -or [int]$state.Port -gt 65535) { throw 'Invalid trial HTTP port.' }
        }
        elseif (!$Create) { $lock.Dispose(); return }
        [pscustomobject]@{ Root = $root; StatePath = $statePath; State = $state; Lock = $lock }
    } catch { $lock.Dispose(); throw }
}

function Save-DevWorkspace($Dev) { Write-DevJson $Dev.StatePath $Dev.State }

function Get-DevFolder($Dev, [string]$Relative, [switch]$Create) {
    $path = Join-Path $Dev.Root $Relative
    Assert-PlainPath $path
    if ($Create) { [void][IO.Directory]::CreateDirectory($path) }
    $path
}

function Assert-FreeSpace($Dev, [long]$Bytes) {
    $drive = [IO.DriveInfo]::new([IO.Path]::GetPathRoot($Dev.Root))
    if ($drive.AvailableFreeSpace -lt $Bytes) { throw "Need at least $Bytes free bytes in $($Dev.Root)." }
}

function Invoke-DevNative([string]$Program, [string[]]$Arguments) {
    $output = & $Program @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "$Program failed ($LASTEXITCODE). $($output -join ' ')" }
    $output
}

function Get-DevHead { (Invoke-DevNative git @('-C', $script:Repository, 'rev-parse', 'HEAD')).Trim() }

function Get-LocalInstances { @(Invoke-DevNative SqlLocalDB @('info') | ForEach-Object { ([string]$_).Trim() }) }

function Get-LocalRunning($Dev) {
    if ($Dev.State.Instance -notin (Get-LocalInstances)) { return $false }
    $info = Invoke-DevNative SqlLocalDB @('info', $Dev.State.Instance)
    [bool]($info -match '\\\\\.\\pipe\\LOCALDB#')
}

function Quote-Sql([string]$Value) { "N'" + $Value.Replace("'", "''") + "'" }

function Invoke-DevSql($Dev, [string]$Database, [string]$Query, [int]$Timeout = 90) {
    Assert-Name $Database
    $path = Join-Path (Get-DevFolder $Dev 'state' -Create) ("query-" + [guid]::NewGuid().ToString('N') + '.sql')
    try {
        [IO.File]::WriteAllText($path, "SET NOCOUNT ON; SET XACT_ABORT ON;" + [Environment]::NewLine + $Query, [Text.Encoding]::UTF8)
        $args = @('-S', "(localdb)\$($Dev.State.Instance)", '-d', $Database, '-E', '-C', '-I',
            '-b', '-r1', '-x', '-l', '5', '-t', "$Timeout", '-w', '65535', '-h', '-1', '-W', '-s', '|', '-f', '65001', '-i', $path)
        Invoke-DevNative sqlcmd $args | ForEach-Object { ([string]$_).Trim() } | Where-Object { $_ }
    } finally { [IO.File]::Delete($path) }
}

function Assert-LocalOwner($Dev) {
    $actual = Invoke-DevSql $Dev master @"
IF CONVERT(int, SERVERPROPERTY('IsLocalDB')) <> 1 THROW 51000, 'Expected LocalDB.', 1;
SELECT CONVERT(varchar(32), WorkspaceId) FROM dbo.MyWhmsTrialOwner;
"@
    if (@($actual).Count -ne 1 -or $actual -cne $Dev.State.Id) { throw 'LocalDB workspace ownership mismatch.' }
}

function Start-LocalOwner($Dev) {
    if ($Dev.State.Instance -notin (Get-LocalInstances)) { throw 'Registered LocalDB instance is missing. Inspect workspace recovery state.' }
    # Verify ownership before a start if the instance already exposes a pipe. When it is stopped,
    # compare the per-user LocalDB registration identity before starting it.
    $registration = Get-LocalRegistration $Dev.State.Instance
    if ($registration -ne $Dev.State.Registration) { throw 'LocalDB registration identity changed.' }
    if (!(Get-LocalRunning $Dev)) { $null = Invoke-DevNative SqlLocalDB @('start', $Dev.State.Instance) }
    Assert-LocalOwner $Dev
}

function Get-LocalRegistration([string]$Instance) {
    Assert-Name $Instance
    # LocalDB stores private instance registrations under the current account.
    $path = 'HKCU:\Software\Microsoft\Microsoft SQL Server\UserInstances'
    $directory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) "Microsoft/Microsoft SQL Server Local DB/Instances/$Instance"
    $registrations = @(Get-ChildItem -LiteralPath $path -ErrorAction SilentlyContinue | Where-Object {
        $_.GetValue('DataDirectory') -eq $directory -and $_.GetValue('InstanceName') -match '^LOCALDB#[0-9A-F]+$'
    })
    if ($registrations.Count -ne 1) { throw "Cannot verify private LocalDB registration for '$Instance'." }
    $registrations[0].PSChildName
}

function New-LocalOwner($Dev) {
    if ($Dev.State.Instance -in (Get-LocalInstances)) { throw 'LocalDB name is already in use. Choose another -Instance.' }
    $null = Invoke-DevNative SqlLocalDB @('create', $Dev.State.Instance)
    $Dev.State.Registration = Get-LocalRegistration $Dev.State.Instance
    Save-DevWorkspace $Dev
    $null = Invoke-DevNative SqlLocalDB @('start', $Dev.State.Instance)
    $null = Invoke-DevSql $Dev master @"
IF CONVERT(int, SERVERPROPERTY('IsLocalDB')) <> 1 THROW 51000, 'Expected LocalDB.', 1;
CREATE TABLE dbo.MyWhmsTrialOwner (WorkspaceId char(32) NOT NULL PRIMARY KEY);
INSERT dbo.MyWhmsTrialOwner VALUES ($(Quote-Sql $Dev.State.Id));
"@
    Assert-LocalOwner $Dev
}

function Get-DatabasePaths($Dev, $Database, [switch]$Create) {
    Assert-Name $Database.Name
    Assert-Id $Database.Id
    $folder = Get-DevFolder $Dev "data/$($Database.Id)" -Create:$Create
    [pscustomobject]@{ Mdf = Join-Path $folder 'trial.mdf'; Ldf = Join-Path $folder 'trial.ldf'
        Upload = Get-DevFolder $Dev "data/$($Database.Id)/upload" -Create:$Create }
}

function Assert-Database($Dev, $Database) {
    Assert-LocalOwner $Dev
    $paths = Get-DatabasePaths $Dev $Database
    $query = "SELECT physical_name FROM sys.database_files ORDER BY file_id;"
    $actual = @(Invoke-DevSql $Dev $Database.Name @"
IF DB_NAME() <> $(Quote-Sql $Database.Name) OR NOT EXISTS (
    SELECT 1 FROM dbo.MyWhmsTrialDatabase WHERE WorkspaceId = $(Quote-Sql $Dev.State.Id)
        AND DatabaseIdentity = $(Quote-Sql $Database.Id))
    THROW 51001, 'Unexpected trial database identity.', 1;
$query
"@)
    if ($actual.Count -ne 2 -or $actual[0] -ne $paths.Mdf -or $actual[1] -ne $paths.Ldf) {
        throw 'LocalDB physical files do not match the registered trial database.'
    }
    Assert-PlainPath $paths.Mdf
    Assert-PlainPath $paths.Ldf
}

function New-DatabaseIdentity($Dev, [switch]$Initial) {
    $id = [guid]::NewGuid().ToString('N')
    $name = if ($Initial) { $Dev.State.DatabaseBase } else { "$($Dev.State.DatabaseBase.Substring(0,[Math]::Min(40,$Dev.State.DatabaseBase.Length)))_$id" }
    @{ Name = $name; Id = $id }
}

function New-DevDatabase($Dev, $Database) {
    Assert-LocalOwner $Dev
    $paths = Get-DatabasePaths $Dev $Database -Create
    $null = Invoke-DevSql $Dev master @"
IF DB_ID($(Quote-Sql $Database.Name)) IS NOT NULL THROW 51002, 'Database name already in use.', 1;
CREATE DATABASE [$($Database.Name)] ON
    (NAME = N'TrialData', FILENAME = $(Quote-Sql $paths.Mdf))
    LOG ON (NAME = N'TrialLog', FILENAME = $(Quote-Sql $paths.Ldf));
"@
    $null = Invoke-DevSql $Dev $Database.Name @"
CREATE TABLE dbo.MyWhmsTrialDatabase (WorkspaceId char(32) NOT NULL, DatabaseIdentity char(32) NOT NULL PRIMARY KEY);
INSERT dbo.MyWhmsTrialDatabase VALUES ($(Quote-Sql $Dev.State.Id), $(Quote-Sql $Database.Id));
"@
    Assert-Database $Dev $Database
}

function Get-DevSchema($Dev, $Database) {
    @(Invoke-DevSql $Dev $Database.Name 'SELECT Version FROM dbo.VersionInfo ORDER BY Version;')
}

function Assert-Schema($Dev, $Database, $Release, [switch]$AllowSubset) {
    $actual = @(Get-DevSchema $Dev $Database)
    if (!$Release.Migrations.Count -or !$actual.Count -or
        ($AllowSubset -and @($actual | Where-Object { $_ -notin $Release.Migrations }).Count) -or
        (!$AllowSubset -and ($actual -join ',') -cne ($Release.Migrations -join ','))) {
        throw "Schema does not match release $($Release.Commit). Inspect migrations or explicitly restore a compatible backup."
    }
}

function Get-DevInventory([string]$Path) {
    Assert-PlainPath $Path
    if (!(Test-Path -LiteralPath $Path)) { return }
    $items = Get-ChildItem -LiteralPath $Path -Recurse -Force
    foreach ($item in $items) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Unexpected linked item: $($item.FullName)"
        }
        if (!$item.PSIsContainer) {
            [ordered]@{
                Path = [IO.Path]::GetRelativePath($Path, $item.FullName)
                Bytes = $item.Length
                Sha256 = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
            }
        }
    }
}

function Assert-Inventory([string]$Path, $Expected) {
    $actual = @(Get-DevInventory $Path | Sort-Object { $_.Path })
    $expectedRows = @($Expected | Sort-Object { $_.Path })
    if ($actual.Count -ne $expectedRows.Count) { throw "File inventory count mismatch: $Path" }
    for ($i = 0; $i -lt $actual.Count; $i++) {
        if ($actual[$i].Path -cne $expectedRows[$i].Path -or $actual[$i].Bytes -ne $expectedRows[$i].Bytes -or
            $actual[$i].Sha256 -cne $expectedRows[$i].Sha256) { throw "File integrity check failed: $($actual[$i].Path)" }
    }
}

function Get-ReleaseFolder($Dev, $Release) {
    Assert-Id $Release.Id
    Get-DevFolder $Dev "runtime/$($Release.Id)/published"
}

function Get-Release($Dev, [string]$Id, [switch]$Verify) {
    Assert-Id $Id
    $file = Get-DevFolder $Dev "runtime/$Id/release.json"
    if (!(Test-Path -LiteralPath $file)) { throw 'Published release manifest is missing. Run Initialize-Dev.ps1 -Update.' }
    $release = Read-DevJson $file
    if ($release.Id -cne $Id -or $release.WorkspaceId -cne $Dev.State.Id -or $release.Commit -cnotmatch '^[0-9a-f]{40}$') {
        throw 'Published release identity mismatch.'
    }
    if ($Verify) {
        $published = Get-ReleaseFolder $Dev $release
        if ($release['Source']) {
            $manifest = Get-DevFolder $Dev "runtime/$Id/publish-provenance.json"
            if (!(Test-Path -LiteralPath $manifest -PathType Leaf) -or
                (Get-FileHash -LiteralPath $manifest -Algorithm SHA256).Hash -cne $release.Source.PublishManifestSha256) {
                throw 'Published release provenance manifest is missing or changed.'
            }
            if ($release['Version'] -eq 2 -and (!$release['BuildContext'] -or
                $release.BuildContext.inputs.sourceTree -cne $release.Source.Tree -or
                $release.BuildContext.inputs.pins.runtime -cne $release.Toolchain.Runtime -or
                $release.BuildContext.inputs.pins.sdk -cne $release.Toolchain.Sdk)) {
                throw 'Trial release effective toolchain context is missing or inconsistent.'
            }
            $null = Read-QualifiedPublish $published $release.Commit $release['BuildContext']
        } elseif ($release['Version'] -or $release['BuildContext']) {
            throw 'Versioned trial releases require publish provenance.'
        }
        if (!$release.Files.Count) { throw 'Published release inventory is empty.' }
        Assert-Inventory $published $release.Files
    }
    $release
}

function Get-DevDiskBytes([string]$Path) {
    if (!(Test-Path -LiteralPath $Path)) { return 0L }
    $files = @(Get-ChildItem -LiteralPath $Path -File -Recurse -Force)
    if (!$files.Count) { return 0L }
    [long]($files | Measure-Object Length -Sum).Sum
}

# Private implementation includes process transitions and data recovery.
. (Join-Path $PSScriptRoot '../build/QualificationCache.ps1')
. (Join-Path $PSScriptRoot 'DevRuntime.ps1')
. (Join-Path $PSScriptRoot 'DevRecovery.ps1')
. (Join-Path $PSScriptRoot 'DevRecoveryTransition.ps1')
. (Join-Path $PSScriptRoot 'DevSeed.ps1')
. (Join-Path $PSScriptRoot 'DevCommands.ps1')
Export-ModuleMember -Function Invoke-DevCommand
