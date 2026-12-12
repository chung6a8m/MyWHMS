function Get-DevReleaseBuildProfile($Release) {
    $context = $Release['BuildContext']
    $name = if ($context -and $context.inputs['buildProfile']) { $context.inputs.buildProfile.name } else { 'Default' }
    Get-WhmsBuildProfile $name
}

function Assert-DotNetRuntime([string]$Version, [string]$BuildProfile = 'Default') {
    $dotnet = (Get-Command dotnet -CommandType Application -TotalCount 1).Source
    $runtimes = Invoke-DevNative $dotnet @('--list-runtimes')
    foreach ($framework in 'Microsoft.NETCore.App', 'Microsoft.AspNetCore.App') {
        if (!($runtimes -match "^$([regex]::Escape($framework)) $([regex]::Escape($Version)) \[")) {
            throw "Install exact $framework runtime $Version."
        }
    }
    if ($BuildProfile -ceq 'LaptopWinX64' -and
        (!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64' -or
        !(Invoke-DevNative $dotnet @('--info') -match '^\s*Architecture:\s*x64\s*$'))) {
        throw 'LaptopWinX64 trial requires Windows x64 and an x64 dotnet host.'
    }
    $dotnet
}

function Get-DevSourceMigrations([string]$Head) {
    $lines = @(Invoke-DevNative git @('-C', $script:Repository, 'grep', '-h', '-E', 'MigrationKey\(', $Head, '--',
        'src/MyWHMS.Web/Migrations/DefaultDB/*.cs'))
    $migrations = @(foreach ($line in $lines) {
        foreach ($match in [regex]::Matches($line, '\bMigrationKey\((\d{8})_(\d{4})')) {
            $match.Groups[1].Value + $match.Groups[2].Value + '00'
        }
    })
    if (!$migrations.Count -or @($migrations | Sort-Object -Unique).Count -ne $migrations.Count) {
        throw 'Could not derive a unique migration contract from the checked-in source.'
    }
    $migrations | Sort-Object
}

function New-DevRelease($Dev, [string]$NodeDirectory, [string]$SourceRef, [string]$CacheRoot, [string]$ScratchRoot,
    [string]$BuildProfile = 'Default') {
    $profile = Get-WhmsBuildProfile $BuildProfile
    $originalPath = $env:PATH
    $artifact = $null
    try {
        if ($NodeDirectory) {
            $NodeDirectory = [IO.Path]::GetFullPath($NodeDirectory)
            if (!(Test-Path -LiteralPath (Join-Path $NodeDirectory 'node.exe')) -or
                !(Test-Path -LiteralPath (Join-Path $NodeDirectory 'npm.cmd'))) {
                throw 'NodeDirectory must contain node.exe and npm.cmd.'
            }
            $env:PATH = "$NodeDirectory;$originalPath"
        }
        $active = Get-DevHead
        if (Invoke-DevNative git @('-C', $script:Repository, 'status', '--porcelain', '--untracked-files=normal')) {
            throw 'Commit source changes and put aside untracked files before building a SHA-bound trial release.'
        }
        if (!$SourceRef) { $SourceRef = $active }
        $head = Invoke-DevNative git @('-C', $script:Repository, 'rev-parse', '--verify', '--end-of-options', "$SourceRef^{commit}")
        $null = Get-WhmsProfileLockIdentity $script:Repository $head $profile
        $migrations = @(Get-DevSourceMigrations $head)
        Assert-FreeSpace $Dev 2GB
        $localData = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MyWHMS'
        if (!$CacheRoot) { $CacheRoot = Join-Path $localData 'QualificationCache' }
        if (!$ScratchRoot) { $ScratchRoot = Join-Path $localData 'Scratch' }
        foreach ($root in @($CacheRoot, $ScratchRoot)) {
            $path = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($root))
            Assert-PlainPath $path
            if ($path -eq $Dev.Root -or $path.StartsWith("$($Dev.Root)\", [StringComparison]::OrdinalIgnoreCase) -or
                $Dev.Root.StartsWith("$path\", [StringComparison]::OrdinalIgnoreCase)) {
                throw 'Build cache and scratch must be separate from the trial workspace.'
            }
        }
        $request = @{
            Repository = $script:Repository; SourceRef = $head; ToolchainSourceRef = $active; Configuration = 'Release'
            BuildProfile = $profile.name
        }
        $id = [guid]::NewGuid().ToString('N')
        $folder = Get-DevFolder $Dev "runtime/$id" -Create
        Write-DevJson (Join-Path $folder 'build.json') @{ Id = $id; WorkspaceId = $Dev.State.Id; Commit = $head }
        Write-Host "Building $head through the verified publish cache at $CacheRoot."
        $artifact = Get-VerifiedQualificationPublish $request $CacheRoot $ScratchRoot
        if ((Get-DevHead) -cne $active) { throw 'Active toolchain source changed during the trial build.' }

        $publish = Join-Path $folder 'published'
        $manifest = Join-Path $folder 'publish-provenance.json'
        $null = Copy-QualifiedPublish $artifact.publishPath $publish $head $artifact.identity
        [IO.File]::Copy($artifact.manifestPath, $manifest)
        $manifestHash = (Get-FileHash -LiteralPath $manifest -Algorithm SHA256).Hash
        if ($manifestHash -ne $artifact.manifestSha256) { throw 'Copied trial publish manifest fingerprint changed.' }
        $pins = $artifact.identity.inputs.pins
        $null = Read-WhmsPinnedRuntimeConfig $publish $pins
        foreach ($item in 'MyWHMS.Web.dll', 'appsettings.Development.json', 'wwwroot/esm/Modules/Membership/Account/Login/LoginPage.js') {
            if (!(Test-Path -LiteralPath (Join-Path $publish $item) -PathType Leaf)) { throw "Publish output is missing $item." }
        }
        $release = [ordered]@{
            Version = 2; Id = $id; WorkspaceId = $Dev.State.Id; Commit = $head; BuiltUtc = [DateTime]::UtcNow.ToString('o')
            Source = @{ Tree = $artifact.identity.inputs.sourceTree
                PublishManifestSha256 = $manifestHash; CacheDisposition = $artifact.disposition }
            BuildContext = @{ key = $artifact.identity.key; inputs = $artifact.identity.inputs }
            Toolchain = @{ Sdk = $pins.sdk; Runtime = $pins.runtime; NodeDirectory = $NodeDirectory
                Node = $artifact.identity.inputs.toolVersions.node; Npm = $artifact.identity.inputs.toolVersions.npm
                PowerShell = $PSVersionTable.PSVersion.ToString(); LocalDb = @(Invoke-DevNative SqlLocalDB @('versions')) }
            Migrations = $migrations; Files = @(Get-DevInventory $publish)
        }
        Write-DevJson (Join-Path $folder 'release.json') $release
        $release
    } finally {
        try { if ($artifact) { $artifact.lease.Dispose() } }
        finally { $env:PATH = $originalPath }
    }
}

function Get-TrialUrl($Dev, [int]$Port = $Dev.State.Port) { "http://localhost:$Port" }

function Get-TrialEnvironment($Dev, $Database) {
    $paths = Get-DatabasePaths $Dev $Database
    $overrides = @{}
    foreach ($name in [Environment]::GetEnvironmentVariables().Keys) {
        if ($name -match '^(ASPNETCORE_|DOTNET_|COREHOST_|CORECLR_|Data[:_]|ConnectionStrings[:_]|Kestrel[:_]|URLs$|HTTP_PORTS$|HTTPS_PORTS$|LaptopTrial[:_]|StartNodeScripts$|ClamAV[:_]|SmtpSettings[:_]|UploadSettings[:_]|DataProtection[:_]|UseForwardedHeaders$|Logging[:_]|EnvironmentSettings[:_]|BackgroundJobs[:_])') {
            $overrides[$name] = $null
        }
    }
    $overrides['DOTNET_ENVIRONMENT'] = 'Development'
    $overrides['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $overrides['Data__Default__ConnectionString'] = "Server=(localdb)\$($Dev.State.Instance);Initial Catalog=$($Database.Name);Integrated Security=true;Encrypt=false;TrustServerCertificate=true;Connect Timeout=5"
    $overrides['Data__Default__ProviderName'] = 'Microsoft.Data.SqlClient'
    $overrides['StartNodeScripts'] = ''
    $overrides['ClamAV__Enabled'] = 'false'
    $overrides['Logging__LogLevel__Default'] = 'Warning'
    $overrides['Logging__LogLevel__Serenity.Data'] = 'Warning'
    $overrides['UploadSettings__Path'] = $paths.Upload
    $overrides['SmtpSettings__PickupPath'] = Get-DevFolder $Dev "data/$($Database.Id)/mail" -Create
    $overrides['DataProtection__FolderPath'] = Get-DevFolder $Dev 'state/keys' -Create
    $overrides['LaptopTrial__DatabaseIdentity'] = $Database.Id
    $overrides
}

function Get-ManagedProcess($Dev) {
    $record = $Dev.State.Process
    if (!$record) { return }
    Assert-Id $record.Token
    $criterion = if ($record.Pid) { "ProcessId = $([int]$record.Pid)" } else { "Name = 'dotnet.exe'" }
    $processes = @(Get-CimInstance Win32_Process -Filter $criterion | Where-Object {
        $_.ExecutablePath -eq $record.Executable -and $_.CommandLine -and
        $_.CommandLine.EndsWith("--LaptopTrial:LifetimeToken=$($record.Token)", [StringComparison]::Ordinal)
    })
    if ($processes.Count -gt 1) { throw 'Ambiguous trial process identity. Inspect the workspace.' }
    if (!$processes.Count) {
        if ($record.Pid -and $record.StartTicks) {
            $existing = Get-Process -Id $record.Pid -ErrorAction SilentlyContinue
            if ($existing -and $existing.StartTime.ToUniversalTime().Ticks -eq $record.StartTicks) {
                throw 'The recorded trial PID is still live but its executable or launch token cannot be verified.'
            }
        }
        return
    }
    $process = Get-Process -Id $processes[0].ProcessId -ErrorAction SilentlyContinue
    if ($process -and (!$record.StartTicks -or $process.StartTime.ToUniversalTime().Ticks -eq $record.StartTicks)) {
        $null = $process.Handle
        if (!$process.HasExited -and
            [Math]::Abs(($process.StartTime - $processes[0].CreationDate).TotalMilliseconds) -lt 20) { $process }
    }
}

function Assert-PortFree([int]$Port) {
    if ([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains $Port) {
        throw "Port $Port is occupied. Stop its owner separately or initialize with another -Port."
    }
}

function Get-ProbePort {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    try {
        $listener.Start()
        $listener.LocalEndpoint.Port
    } finally { $listener.Stop() }
}

function Test-DevHttp($Dev, $Process, [int]$Port) {
    if (!$Process -or $Process.HasExited) { return $false }
    $client = [Net.Http.HttpClientHandler]::new()
    $client.AllowAutoRedirect = $false
    $client.UseProxy = $false
    $http = [Net.Http.HttpClient]::new($client)
    $http.Timeout = [TimeSpan]::FromSeconds(2)
    $http.BaseAddress = [uri](Get-TrialUrl $Dev $Port)
    try {
        $login = $http.GetAsync('/Account/Login/').GetAwaiter().GetResult()
        $asset = $http.GetAsync('/esm/Modules/Membership/Account/Login/LoginPage.js').GetAwaiter().GetResult()
        $dashboard = $http.GetAsync('/').GetAwaiter().GetResult()
        if ($Process.HasExited -or [int]$login.StatusCode -ne 200 -or [int]$asset.StatusCode -ne 200 -or
            $asset.Content.Headers.ContentType.MediaType -notin @('text/javascript', 'application/javascript') -or
            [int]$dashboard.StatusCode -ne 302 -or "$($dashboard.Headers.Location)" -notmatch '/Account/Login/') { return $false }
        $listeners = @(Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue)
        $listeners.Count -gt 0 -and !@($listeners | Where-Object {
            $_.OwningProcess -ne $Process.Id -or $_.LocalAddress -notin '127.0.0.1','::1'
        }).Count
    } catch [System.Net.Http.HttpRequestException], [System.Threading.Tasks.TaskCanceledException] { $false }
    finally { $http.Dispose() }
}

function Get-TrialLaunch($Dev, $Database, $Release) {
    @{
        FilePath = Assert-DotNetRuntime $Release.Toolchain.Runtime (Get-DevReleaseBuildProfile $Release).name
        WorkingDirectory = Get-ReleaseFolder $Dev $Release
        PassThru = $true
        WindowStyle = 'Hidden'
        Environment = Get-TrialEnvironment $Dev $Database
    }
}

function Start-TrialProcess($Dev, $Database, $Release, [int]$Port) {
    Assert-PortFree $Port
    Assert-Database $Dev $Database
    Assert-Schema $Dev $Database $Release
    $launch = Get-TrialLaunch $Dev $Database $Release
    $log = Get-DevFolder $Dev 'logs' -Create
    $token = [guid]::NewGuid().ToString('N')
    $Dev.State.Process = @{ Token = $token; Pid = $null; StartTicks = $null; Executable = $launch.FilePath; Port = $Port }
    $Dev.State.Last = 'STARTING'
    Save-DevWorkspace $Dev
    $start = [Diagnostics.ProcessStartInfo]::new($launch.FilePath)
    $start.WorkingDirectory = $launch.WorkingDirectory
    $start.UseShellExecute = $true
    $start.WindowStyle = 'Hidden'
    foreach ($argument in @('MyWHMS.Web.dll', '--urls', (Get-TrialUrl $Dev $Port), "--LaptopTrial:LifetimeToken=$token")) {
        $start.ArgumentList.Add($argument)
    }
    $launch.Environment['LaptopTrial__LogDirectory'] = $log
    $original = @{}
    $launchLock = [Threading.Mutex]::new($false, "Local\MyWhmsTrialLaunch-$PID")
    $acquired = $false
    try {
        try { $acquired = $launchLock.WaitOne(5000) } catch [Threading.AbandonedMutexException] { $acquired = $true }
        if (!$acquired) { throw 'Another trial app launch is preparing the environment. Retry Start.' }
        # ShellExecute detaches the app from a caller whose PowerShell streams are piped.
        # Apply this launch's environment only while creating the Windows process.
        foreach ($entry in $launch.Environment.GetEnumerator()) {
            $original[$entry.Key] = [Environment]::GetEnvironmentVariable($entry.Key)
            [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value)
        }
        $process = [Diagnostics.Process]::Start($start)
    } finally {
        foreach ($entry in $original.GetEnumerator()) {
            [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value)
        }
        if ($acquired) { $launchLock.ReleaseMutex() }
        $launchLock.Dispose()
    }
    try {
        $Dev.State.Process.Pid = $process.Id
        $Dev.State.Process.StartTicks = $process.StartTime.ToUniversalTime().Ticks
        Save-DevWorkspace $Dev
        $deadline = [Diagnostics.Stopwatch]::StartNew()
        while ($deadline.Elapsed.TotalSeconds -lt 40 -and !$process.HasExited) {
            if (Test-DevHttp $Dev $process $Port) {
                $Dev.State.Last = 'READY'
                Save-DevWorkspace $Dev
                return
            }
            Start-Sleep -Milliseconds 300
        }
        throw "Application exited or failed the HTTP readiness checks. Inspect $log."
    } catch {
        $Dev.State.Last = 'FAILED'
        Save-DevWorkspace $Dev
        throw
    } finally { $process.Dispose() }
}

function Stop-TrialProcess($Dev, [switch]$Force) {
    $process = Get-ManagedProcess $Dev
    if ($process) {
        if ($Force) {
            Write-Warning 'Force-stopping the verified trial process can interrupt transactions.'
            $process.Kill()
        } else {
            try {
                $event = [Threading.EventWaitHandle]::OpenExisting("Local\MyWhmsTrial-$($Dev.State.Process.Token)")
                try { $null = $event.Set() } finally { $event.Dispose() }
            } catch [Threading.WaitHandleCannotBeOpenedException] {
                if (!$process.HasExited) { throw 'Shutdown signal is unavailable. Retry or explicitly use Stop-Dev.ps1 -Force.' }
            }
        }
        if (!$process.WaitForExit(12000)) { throw 'Trial process did not stop. Retry or explicitly use Stop-Dev.ps1 -Force.' }
    }
    $Dev.State.Process = $null
    Save-DevWorkspace $Dev
}

function Stop-LocalOwner($Dev) {
    if (!(Get-LocalRunning $Dev)) { return }
    Assert-NoMigrationProcess $Dev
    Start-LocalOwner $Dev
    $knownFiles = @{}
    foreach ($database in ($Dev.State.Databases + @($Dev.State['Candidates'] | Where-Object { $_ }))) {
        $paths = Get-DatabasePaths $Dev $database
        $knownFiles[$database.Name] = @($paths.Mdf, $paths.Ldf)
    }
    $files = Invoke-DevSql $Dev master @'
SELECT CONCAT(d.name, '|', f.physical_name)
FROM sys.databases d JOIN sys.master_files f ON f.database_id = d.database_id
WHERE d.database_id > 4;
'@
    foreach ($file in $files) {
        $name, $path = $file.Split('|', 2)
        if ($path -notin $knownFiles[$name]) { throw "Leaving LocalDB running because it contains an unregistered database or file: $name." }
    }
    if ((Invoke-DevSql $Dev master 'SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE is_user_process = 1 AND session_id <> @@SPID;') -ne '0') {
        throw 'Leaving LocalDB running because another client is connected. Close it and retry Stop.'
    }
    $null = Invoke-DevNative SqlLocalDB @('stop', $Dev.State.Instance, '-i')
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while ((Get-LocalRunning $Dev) -and $timer.Elapsed.TotalSeconds -lt 10) { Start-Sleep -Milliseconds 200 }
    if (Get-LocalRunning $Dev) { throw 'LocalDB still exposes a pipe after Stop. Check for active connections.' }
}

function Invoke-DevMigration($Dev, $Database, $Release) {
    Assert-Database $Dev $Database
    $launch = Get-TrialLaunch $Dev $Database $Release
    $log = Get-DevFolder $Dev 'logs' -Create
    $assembly = Join-Path $launch.WorkingDirectory 'MyWHMS.Web.dll'
    $operation = Start-Process @launch -ArgumentList @('"' + $assembly + '"', 'migrate') -RedirectStandardOutput (Join-Path $log 'migration.log') -RedirectStandardError (Join-Path $log 'migration-error.log')
    if (!$operation.WaitForExit(180000)) {
        $operation.Kill()
        $null = $operation.WaitForExit(5000)
        throw "Migration exceeded its time limit. Inspect $log and the pending operation."
    }
    if ($operation.ExitCode -ne 0) { throw "Native migrations failed; inspect $log and the pending operation." }
    Assert-Schema $Dev $Database $Release
}

function Assert-NoMigrationProcess($Dev) {
    if (!$Dev.State.Pending) { return }
    $id = $Dev.State.Pending.Release
    Assert-Id $id
    $assembly = Get-DevFolder $Dev "runtime/$id/published/MyWHMS.Web.dll"
    $suffix = '"' + $assembly + '" migrate'
    if (Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" | Where-Object {
        $_.CommandLine -and $_.CommandLine.EndsWith($suffix, [StringComparison]::OrdinalIgnoreCase)
    }) { throw 'A native migration for this release is still running. Wait before stopping or recovering.' }
}

function Test-DevCandidate($Dev, $Database, $Release) {
    Start-TrialProcess $Dev $Database $Release (Get-ProbePort)
    Stop-TrialProcess $Dev
}
