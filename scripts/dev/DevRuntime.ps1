function Get-DevToolchain([string]$NodeDirectory, [string]$Source) {
    foreach ($command in 'git', 'dotnet', 'node', 'npm.cmd', 'SqlLocalDB', 'sqlcmd') {
        if (!(Get-Command $command -ErrorAction SilentlyContinue)) { throw "Required tool '$command' is missing from PATH." }
    }
    $sdk = (Read-DevJson (Join-Path $Source 'global.json')).sdk.version
    $node = (Get-Content -Raw -LiteralPath (Join-Path $Source '.node-version')).Trim()
    $project = Join-Path $Source 'src/MyWHMS.Web'
    $projectXml = [xml](Get-Content -Raw -LiteralPath (Join-Path $project 'MyWHMS.Web.csproj'))
    $runtime = $projectXml.SelectSingleNode('//RuntimeFrameworkVersion').InnerText
    $npm = (Read-DevJson (Join-Path $project 'package.json')).engines.npm
    $actualSdk = Invoke-DevNative dotnet @('--version')
    $actualNode = Invoke-DevNative node @('--version')
    $actualNpm = Invoke-DevNative npm.cmd @('--version')
    if ($actualSdk -ne $sdk -or $actualNode -ne "v$node" -or $actualNpm -ne $npm) {
        throw "Required SDK/Node/npm: $sdk / $node / $npm. Found $actualSdk / $actualNode / $actualNpm. Use -NodeDirectory for a pinned Node/npm installation."
    }
    $null = Assert-DotNetRuntime $runtime
    $local = Invoke-DevNative SqlLocalDB @('versions')
    if (!$local) { throw 'Install SQL Server Express LocalDB.' }
    [ordered]@{ Sdk = $sdk; Runtime = $runtime; Node = $node; Npm = $npm; NodeDirectory = $NodeDirectory
        PowerShell = $PSVersionTable.PSVersion.ToString(); LocalDb = @($local | Where-Object { $_ }) }
}

function Assert-DotNetRuntime([string]$Version) {
    $dotnet = (Get-Command dotnet -CommandType Application -TotalCount 1).Source
    $runtimes = Invoke-DevNative $dotnet @('--list-runtimes')
    foreach ($framework in 'Microsoft.NETCore.App', 'Microsoft.AspNetCore.App') {
        if (!($runtimes -match "^$([regex]::Escape($framework)) $([regex]::Escape($Version)) \[")) {
            throw "Install exact $framework runtime $Version."
        }
    }
    $dotnet
}

function Assert-DevBuildInputs([string]$Source, [string]$AuditDirectory) {
    $assets = Read-DevJson (Join-Path $Source 'src/MyWHMS.Web/obj/project.assets.json')
    $dotnet = Split-Path -Parent (Get-Command dotnet -CommandType Application -TotalCount 1).Source
    $roots = @($Source, (Join-Path $dotnet 'sdk'), (Join-Path $dotnet 'packs')) + @($assets.packageFolders.Keys)
    $rootPatterns = @(foreach ($root in $roots) {
        [regex]::Escape([IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($root)) + '\')
    })
    $allowed = '^(?:' + ($rootPatterns -join '|') + ')'
    foreach ($name in 'compiler.txt', 'typescript.txt', 'publish.txt') {
        $lines = @(Get-Content -LiteralPath (Join-Path $AuditDirectory $name))
        if (!$lines.Count) { throw "Build input audit is empty: $name." }
        foreach ($line in $lines) {
            $inputPath = $line.Split('|', 2)[0]
            if (![IO.Path]::IsPathFullyQualified($inputPath) -or [IO.Path]::GetFullPath($inputPath) -notmatch $allowed) {
                throw "Build input is outside the source snapshot, SDK and NuGet caches: $inputPath."
            }
        }
    }
}

function New-DevRelease($Dev, [string]$NodeDirectory) {
    Push-Location -LiteralPath $script:Repository
    $originalPath = $env:PATH
    $source = $null
    try {
        if ($NodeDirectory) {
            $NodeDirectory = [IO.Path]::GetFullPath($NodeDirectory)
            if (!(Test-Path -LiteralPath (Join-Path $NodeDirectory 'node.exe')) -or
                !(Test-Path -LiteralPath (Join-Path $NodeDirectory 'npm.cmd'))) { throw 'NodeDirectory must contain node.exe and npm.cmd.' }
            $env:PATH = "$NodeDirectory;$originalPath"
        }
        $head = Get-DevHead
        if (Invoke-DevNative git @('status', '--porcelain', '--untracked-files=normal')) {
            throw 'Commit source changes and put aside untracked files before building a SHA-bound trial release.'
        }
        Assert-FreeSpace $Dev 2GB
        $id = [guid]::NewGuid().ToString('N')
        $folder = Get-DevFolder $Dev "runtime/$id" -Create
        Write-DevJson (Join-Path $folder 'build.json') @{ Id = $id; WorkspaceId = $Dev.State.Id; Commit = $head }
        $source = Join-Path $folder 'source'
        Export-QualificationSource $script:Repository $head $source
        $inputs = @(Get-DevInventory $source)
        $archiveHash = (Get-FileHash -LiteralPath "$source.tar" -Algorithm SHA256).Hash
        $tree = Invoke-DevNative git @('rev-parse', "$head^{tree}")
        Set-Location -LiteralPath $source
        $toolchain = Get-DevToolchain $NodeDirectory $source

        # End upward MSBuild configuration discovery at the archived repository root.
        foreach ($name in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props') {
            $boundary = Join-Path $source $name
            if (!(Test-Path -LiteralPath $boundary)) { [IO.File]::WriteAllText($boundary, '<Project />') }
        }
        $publish = Join-Path $folder 'published'
        $project = Join-Path $source 'src/MyWHMS.Web/MyWHMS.Web.csproj'
        $audit = @("-p:CustomAfterMicrosoftCommonTargets=$(Join-Path $source 'scripts/build/VendorIsolation.targets')",
            "-p:MyWhmsVendorAuditPath=$folder", '-p:SkipTSBuild=false')
        $log = Join-Path $folder 'build.log'
        Write-Host "Building $head. Build log: $log"
        dotnet restore MyWHMS.slnx --locked-mode --configfile (Join-Path $source 'NuGet.Config') --tl:off @audit *> $log
        if ($LASTEXITCODE -ne 0) { throw "Locked NuGet restore failed. See $log." }
        dotnet build MyWHMS.slnx -c Release --no-restore --tl:off @audit *>> $log
        if ($LASTEXITCODE -ne 0) { throw "Release build (including npm ci and Serenity generation) failed. See $log." }
        & (Join-Path $source 'scripts/build/Test-TypeScript.ps1') -ProjectPath $project *>> $log
        dotnet publish $project -c Release --no-build --no-restore --tl:off -o $publish @audit *>> $log
        if ($LASTEXITCODE -ne 0) { throw "Release publish failed. See $log." }
        . (Join-Path $source 'scripts/build/ToolchainPins.ps1')
        $null = Read-WhmsPinnedRuntimeConfig $publish (Get-WhmsToolchainPins $source)
        Assert-DevBuildInputs $source $folder
        foreach ($inputFile in $inputs) {
            $path = Join-Path $source $inputFile.Path
            if (!(Test-Path -LiteralPath $path -PathType Leaf) -or
                (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -cne $inputFile.Sha256) {
                throw "Archived source or checked-in generator output changed: $($inputFile.Path). See $log."
            }
        }
        foreach ($item in 'MyWHMS.Web.dll', 'appsettings.Development.json', 'wwwroot/esm/Modules/Membership/Account/Login/LoginPage.js') {
            if (!(Test-Path -LiteralPath (Join-Path $publish $item) -PathType Leaf)) { throw "Publish output is missing $item." }
        }
        $migrations = @(Get-ChildItem -LiteralPath (Join-Path $source 'src/MyWHMS.Web/Migrations/DefaultDB') -Filter '*.cs' |
            Select-String -Pattern '\bMigrationKey\((\d{8}_\d{4})' -AllMatches |
            ForEach-Object { foreach ($match in $_.Matches) { $match.Groups[1].Value.Replace('_', '') + '00' } } |
            Sort-Object)
        if (!$migrations.Count -or @($migrations | Sort-Object -Unique).Count -ne $migrations.Count) {
            throw 'Could not derive a unique migration contract from the checked-in source.'
        }
        $manifest = Join-Path $folder 'publish-provenance.json'
        Write-PublishProvenance $manifest $head $publish
        $release = [ordered]@{ Id = $id; WorkspaceId = $Dev.State.Id; Commit = $head; BuiltUtc = [DateTime]::UtcNow.ToString('o')
            Source = @{ Tree = $tree; ArchiveSha256 = $archiveHash; Files = $inputs.Count
                PublishManifestSha256 = (Get-FileHash -LiteralPath $manifest -Algorithm SHA256).Hash }
            Toolchain = $toolchain; Migrations = $migrations; Files = @(Get-DevInventory $publish) }
        Write-DevJson (Join-Path $folder 'release.json') $release
        $release
    } finally {
        $env:PATH = $originalPath
        Pop-Location
        if ($source) {
            Assert-PlainPath $source
            Assert-PlainPath "$source.tar"
            if (Test-Path -LiteralPath $source) { Remove-Item -LiteralPath $source -Recurse -Force }
            [IO.File]::Delete("$source.tar")
        }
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
        FilePath = Assert-DotNetRuntime $Release.Toolchain.Runtime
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
