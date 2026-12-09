#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Workspace,
    [string]$NodeDirectory,
    [string]$CacheRoot,
    [string]$ScratchRoot,
    [ValidateRange(1024,65535)][int]$Port = 5027,
    [ValidateRange(1,20)][int]$Cycles = 10
)
$ErrorActionPreference = 'Stop'
$dev = Join-Path $PSScriptRoot '../../scripts/dev'
$instance = 'Trial_' + [guid]::NewGuid().ToString('N')
if (Test-Path -LiteralPath $Workspace) { throw 'Choose a fresh disposable workspace.' }
function Assert($condition, $message) {
    if (!$condition) { throw $message }
}
function Status { & "$dev/Get-DevStatus.ps1" -Workspace $Workspace }
Assert ((Status).Status -eq 'NOT_INITIALIZED') 'Fresh workspace must report NOT_INITIALIZED.'
$initialize = Measure-Command {
    & "$dev/Initialize-Dev.ps1" -Workspace $Workspace -Instance $instance -NodeDirectory $NodeDirectory `
        -CacheRoot $CacheRoot -ScratchRoot $ScratchRoot -Port $Port
}
$initial = Status
Assert ($initial.Status -eq 'STOPPED') 'Initialization must finish stopped.'
& "$dev/Initialize-Dev.ps1" -Workspace $Workspace
Assert ((Status).Release -eq $initial.Release) 'Repeat initialize must reuse the active release.'
function Reject([scriptblock]$Action, [string]$Message) {
    try { & $Action | Out-Null }
    catch { if ($_.Exception.Message -match $Message) { return }; throw }
    throw "Expected rejection matching $Message"
}
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Port)
try {
    $listener.Start()
    Reject { & "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser } 'Port .* occupied'
    Assert ($listener.Server.IsBound) 'Port conflict must not affect the existing listener.'
} finally { $listener.Stop() }
$fileLock = [IO.File]::Open((Join-Path $Workspace 'workspace.lock'), 'Open', 'ReadWrite', 'None')
try {
    Reject { & "$dev/Stop-Dev.ps1" -Workspace $Workspace } 'Workspace is locked'
    Reject { & "$dev/Reset-Dev.ps1" -Workspace $Workspace -WhatIf } 'Workspace is locked'
} finally { $fileLock.Dispose() }
try {
    $samples = @(for ($i = 0; $i -lt $Cycles; $i++) {
        $elapsed = Measure-Command {
            pwsh -NoProfile -File "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser | Out-Host
            Assert ($LASTEXITCODE -eq 0) 'Child PowerShell Start failed.'
        }
        $started = Status
        Assert ($started.Status -eq 'READY') 'Start must establish HTTP and SQL readiness.'
        $repeat = Measure-Command { & "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser | Out-Null }
        Assert ((Status).Pid -eq $started.Pid) 'Repeated Start created another process.'
        $process = Get-Process -Id $started.Pid
        $workingSet = $process.WorkingSet64
        $privateMemory = $process.PrivateMemorySize64
        $serverPid = [int]((& sqlcmd -S "(localdb)\$instance" -d master -E -C -b -h -1 -W -Q "SET NOCOUNT ON; SELECT SERVERPROPERTY('ProcessID');") -join '').Trim()
        $sqlWorkingSet = (Get-Process -Id $serverPid).WorkingSet64
        $cpu = $process.CPU
        Start-Sleep -Milliseconds 500
        $process.Refresh()
        $idleDelta = $process.CPU - $cpu
        $stop = Measure-Command { & "$dev/Stop-Dev.ps1" -Workspace $Workspace }
        Assert ((Status).Status -eq 'STOPPED') 'Stop must leave no running app.'
        Assert (!(Get-Process -Id $started.Pid -ErrorAction SilentlyContinue)) 'Owned process remained after Stop.'
        Assert (!(Get-Process -Id $serverPid -ErrorAction SilentlyContinue)) 'LocalDB process remained after Stop.'
        [ordered]@{
            Cycle = $i + 1
            StartSeconds = $elapsed.TotalSeconds
            RepeatStartSeconds = $repeat.TotalSeconds
            StopSeconds = $stop.TotalSeconds
            WorkingSetBytes = $workingSet
            PrivateBytes = $privateMemory
            SqlWorkingSetBytes = $sqlWorkingSet
            IdleCpuSecondsIn500ms = $idleDelta
        }
    })
    [ordered]@{ InitializeSeconds = $initialize.TotalSeconds; PortConflict = 'PASS'; Lock = 'PASS'; Samples = $samples; Status = (Status) } |
        ConvertTo-Json -Depth 10
} finally { & "$dev/Stop-Dev.ps1" -Workspace $Workspace }
