#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Workspace,
    [Parameter(Mandatory)][string]$EvidenceDirectory,
    [ValidateSet('None','Mdf','Ldf')][string]$MissingFile = 'None'
)
$ErrorActionPreference = 'Stop'
$dev = (Resolve-Path (Join-Path $PSScriptRoot '../../scripts/dev')).Path
$stateFile = Join-Path $Workspace 'workspace.json'
$null = New-Item -ItemType Directory -Path $EvidenceDirectory -Force
function Status { & "$dev/Get-DevStatus.ps1" -Workspace $Workspace }
function State { Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json }
function Assert($result, [string]$message) {
    if (!$result) { throw $message }
    $message | Add-Content (Join-Path $EvidenceDirectory 'checks.txt')
}
function Reject([scriptblock]$Action, [string]$Pattern) {
    try { & $Action | Out-Null }
    catch { if ($_.Exception.Message -match $Pattern) { return $true }; throw }
    $false
}
$initial = Status
if ($initial.Instance -cnotmatch '^Trial_[0-9a-f]{32}$' -or $initial.Database -cnotmatch '^MyWHMS_Trial(_[a-f0-9]{32})?$' -or
    $initial.Status -ne 'STOPPED' -or (State).Process) { throw 'Use a stopped disposable Test-DevLifecycle workspace.' }
function Master([string]$Query) {
    $result = & sqlcmd -S "(localdb)\$($initial.Instance)" -d master -E -C -b -l 5 -t 15 -h -1 -W -Q "SET NOCOUNT ON; $Query" 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($result -join ' ') }
    $result
}
$missing = $null
$held = $null
$passed = $false
try {
    $checkpoint = & "$dev/Backup-Dev.ps1" -Workspace $Workspace
    $null = & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id -Recover -RetainUnavailableDatabase
    Assert ((State).Transition.Operation.SafetyBackup -and (State).Transition.Operation.SafetyBackup -ne $checkpoint.Id) 'Online restore recorded a new verified safety backup.'
    $initial = Status
    $null = SqlLocalDB start $initial.Instance
    $null = Master "ALTER DATABASE [$($initial.Database)] SET OFFLINE;"
    $paths = Join-Path $Workspace "data/$($initial.DatabaseId)"
    $upload = Join-Path $paths 'upload/offline-sentinel.txt'
    [IO.File]::WriteAllText($upload, 'preserve offline generation')
    $originalPaths = @((Join-Path $paths 'trial.mdf'), (Join-Path $paths 'trial.ldf'), $upload)
    if ($MissingFile -ne 'None') {
        $missing = Join-Path $paths ("trial." + $MissingFile.ToLowerInvariant())
        $held = Join-Path $paths ("held-" + [guid]::NewGuid().ToString('N') + '.' + $MissingFile.ToLowerInvariant())
        # The disposable workspace and the generation are verified by the initial backup and restore.
        [IO.File]::Move($missing, $held)
        Assert (!(Test-Path -LiteralPath $missing) -and (Test-Path -LiteralPath $held -PathType Leaf)) 'The disposable fixture retained the moved file and left its registered path missing.'
    }
    $files = Get-FileHash -LiteralPath @($originalPaths | ForEach-Object { if ($_ -ceq $missing) { $held } else { $_ } })
    Assert (!(State).Pending) 'Offline fixture has no pending operation.'
    Assert (Reject { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id -Recover } 'RetainUnavailableDatabase') 'Offline restore requires explicit consent.'
    Assert (Reject { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId ([guid]::NewGuid().ToString('N')) -Recover -RetainUnavailableDatabase } 'No complete registered backup') 'Missing backup was rejected.'
    $invalid = Join-Path $Workspace "backups/$($checkpoint.Id)/database.bak"
    $length = (Get-Item -LiteralPath $invalid).Length
    try {
        [IO.File]::AppendAllText($invalid, 'tampered')
        Assert (Reject { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id -Recover -RetainUnavailableDatabase } 'SHA-256') 'Tampered backup was rejected while the active database was offline.'
    } finally {
        $stream = [IO.File]::OpenWrite($invalid)
        try { $stream.SetLength($length) } finally { $stream.Dispose() }
    }
    Assert ((State).Database.Id -eq $initial.DatabaseId -and !(State).Pending) 'Rejected restore leaves active identity and journal unchanged.'

    if ($missing) {
        $originalState = [IO.File]::ReadAllBytes($stateFile)
        try {
            $altered = State
            $altered.Database.Id = [guid]::NewGuid().ToString('N')
            $altered | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $stateFile
            Assert (Reject { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id -Recover -RetainUnavailableDatabase } 'not a registered trial generation') 'An unregistered active identity was rejected.'
            $registration = @($altered.Databases | Where-Object Id -eq $initial.DatabaseId)[0]
            $registration.Id = $altered.Database.Id
            $altered | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $stateFile
            Assert (Reject { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id -Recover -RetainUnavailableDatabase } 'physical files do not match') 'Workspace registration with paths that differ from LocalDB metadata was rejected.'
            Assert (!(State).Pending) 'Identity and path rejection did not stage a restore.'
        } finally { [IO.File]::WriteAllBytes($stateFile, $originalState) }

        $null = New-Item -ItemType Junction -Path $missing -Target (Split-Path -Parent $upload)
        try {
            Assert (Reject { & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id -Recover -RetainUnavailableDatabase } 'links or junctions') 'A reparse point at the registered file path was rejected.'
        } finally { [IO.Directory]::Delete($missing) }
    }

    $start = [Diagnostics.ProcessStartInfo]::new((Get-Command pwsh).Source)
    $start.UseShellExecute = $true
    $start.WindowStyle = 'Hidden'
    foreach ($arg in @('-NoProfile','-File',"$dev/Restore-Dev.ps1",'-Workspace',$Workspace,'-BackupId',$checkpoint.Id,'-Recover','-RetainUnavailableDatabase')) {
        $start.ArgumentList.Add($arg)
    }
    $proc = [Diagnostics.Process]::Start($start)
    try {
        $deadline = [Diagnostics.Stopwatch]::StartNew()
        do {
            $pending = (State).Pending
            if ($pending.Action -eq 'Restore') { break }
            if ($proc.HasExited) { throw "Recovery exited before journaling ($($proc.ExitCode))." }
            Start-Sleep -Milliseconds 25
        } while ($deadline.Elapsed.TotalSeconds -lt 30)
        Assert ($pending.Action -eq 'Restore' -and $pending.RetainedUnavailable.Database.Id -eq $initial.DatabaseId) 'Recovery journal binds the inaccessible generation before restore.'
        if ($missing) {
            Assert ($pending.RetainedUnavailable.MissingPaths.Count -eq 1 -and $pending.RetainedUnavailable.MissingPaths[0] -eq $missing) 'The journal records the exact missing file path.'
            $expectedRetained = @($originalPaths | Where-Object { $_ -ne $missing } | ForEach-Object {
                if ($_ -eq $upload) { Split-Path -Parent $_ } else { $_ }
            })
            Assert ($pending.RetainedUnavailable.RetainedPaths.Count -eq $expectedRetained.Count -and
                !@($expectedRetained | Where-Object { $_ -notin $pending.RetainedUnavailable.RetainedPaths }).Count) 'The journal records the remaining database file and upload directory.'
        }
    } finally {
        if (!$proc.HasExited) { $proc.Kill(); $null = $proc.WaitForExit(10000) }
        $proc.Dispose()
    }
    Assert ((State).Database.Id -eq $initial.DatabaseId) 'Interrupted recovery did not activate its candidate.'
    Start-Sleep -Seconds 2
    $restored = & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id -Recover
    Assert ($restored.DatabaseId -ne $initial.DatabaseId -and !$restored.Pending) 'Recovery retry activates a different validated generation.'
    $null = SqlLocalDB start $initial.Instance
    $null = Master "DBCC CHECKDB ([$($restored.Database)]) WITH NO_INFOMSGS, ALL_ERRORMSGS;"
    Assert $true 'Independent DBCC CHECKDB passed for the activated generation.'
    Assert ((Master "SELECT DatabaseIdentity FROM [$($restored.Database)].dbo.MyWhmsTrialDatabase;") -eq $restored.DatabaseId) 'SQL reports the new generation identity.'
    Assert ((Master "SELECT state_desc FROM sys.databases WHERE name = N'$($initial.Database)';") -eq 'OFFLINE') 'Original database is still registered and offline.'
    if ($missing) {
        Assert (!(Test-Path -LiteralPath $missing)) 'Recovery did not recreate the missing original file.'
        Assert ((State).Transition.Operation.RetainedUnavailable.MissingPaths[0] -eq $missing) 'The committed transition retains the missing-file receipt.'
    }
    foreach ($file in $files) {
        Assert ((Get-FileHash -LiteralPath $file.Path).Hash -ceq $file.Hash) "Retained file hash unchanged: $([IO.Path]::GetFileName($file.Path))"
    }
    Assert ((& "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser).Status -eq 'READY') 'Restored generation serves ready HTTP.'
    [ordered]@{ Head = (git -C "$dev/../.." rev-parse HEAD); RuntimeHead = $restored.RuntimeCommit; Checkpoint = $checkpoint.Id
        Retained = $initial.DatabaseId; Active = $restored.DatabaseId; MissingFile = $MissingFile; Status = 'PASS' } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $EvidenceDirectory 'recovery.json')
    $passed = $true
} finally {
    try {
        if (!$passed -and $held -and [IO.File]::Exists($held) -and !(Test-Path -LiteralPath $missing)) {
            [IO.File]::Move($held, $missing)
        }
    } finally { & "$dev/Stop-Dev.ps1" -Workspace $Workspace | Out-Null }
}
