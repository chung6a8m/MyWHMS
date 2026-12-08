#requires -Version 7.4
param([Parameter(Mandatory)][string]$Workspace, [Parameter(Mandatory)][string]$EvidenceDirectory)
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
    $files = Get-FileHash -LiteralPath @((Join-Path $paths 'trial.mdf'), (Join-Path $paths 'trial.ldf'), $upload)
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
    } finally {
        if (!$proc.HasExited) { $proc.Kill(); $null = $proc.WaitForExit(10000) }
        $proc.Dispose()
    }
    Assert ((State).Database.Id -eq $initial.DatabaseId) 'Interrupted recovery did not activate its candidate.'
    Start-Sleep -Seconds 2
    $restored = & "$dev/Restore-Dev.ps1" -Workspace $Workspace -BackupId $checkpoint.Id -Recover
    Assert ($restored.DatabaseId -ne $initial.DatabaseId -and !$restored.Pending) 'Recovery retry activates a different validated generation.'
    $null = SqlLocalDB start $initial.Instance
    Assert ((Master "SELECT state_desc FROM sys.databases WHERE name = N'$($initial.Database)';") -eq 'OFFLINE') 'Original database is still registered and offline.'
    foreach ($file in $files) {
        Assert ((Get-FileHash -LiteralPath $file.Path).Hash -ceq $file.Hash) "Retained file hash unchanged: $([IO.Path]::GetFileName($file.Path))"
    }
    Assert ((& "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser).Status -eq 'READY') 'Restored generation serves ready HTTP.'
    [ordered]@{ Head = (git -C "$dev/../.." rev-parse HEAD); Checkpoint = $checkpoint.Id
        Retained = $initial.DatabaseId; Active = $restored.DatabaseId; Status = 'PASS' } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $EvidenceDirectory 'recovery.json')
} finally { & "$dev/Stop-Dev.ps1" -Workspace $Workspace | Out-Null }
