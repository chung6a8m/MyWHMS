#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Workspace,
    [string]$NodeDirectory,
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
    & "$dev/Initialize-Dev.ps1" -Workspace $Workspace -Instance $instance -NodeDirectory $NodeDirectory
}
$initial = Status
Assert ($initial.Status -eq 'STOPPED') 'Initialization must finish stopped.'
& "$dev/Initialize-Dev.ps1" -Workspace $Workspace
Assert ((Status).Release -eq $initial.Release) 'Repeat initialize must reuse the active release.'
try {
    $samples = @(for ($i = 0; $i -lt $Cycles; $i++) {
        $elapsed = Measure-Command {
            pwsh -NoProfile -File "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser | Out-Host
            Assert ($LASTEXITCODE -eq 0) 'Child PowerShell Start failed.'
        }
        $started = Status
        Assert ($started.Status -eq 'READY') 'Start must establish HTTP and SQL readiness.'
        & "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser
        Assert ((Status).Pid -eq $started.Pid) 'Repeated Start created another process.'
        $process = Get-Process -Id $started.Pid
        $workingSet = $process.WorkingSet64
        $privateMemory = $process.PrivateMemorySize64
        $stop = Measure-Command { & "$dev/Stop-Dev.ps1" -Workspace $Workspace }
        Assert ((Status).Status -eq 'STOPPED') 'Stop must leave no running app.'
        Assert (!(Get-Process -Id $started.Pid -ErrorAction SilentlyContinue)) 'Owned process remained after Stop.'
        [ordered]@{
            Cycle = $i + 1
            StartSeconds = $elapsed.TotalSeconds
            StopSeconds = $stop.TotalSeconds
            WorkingSetBytes = $workingSet
            PrivateBytes = $privateMemory
        }
    })
    [ordered]@{ InitializeSeconds = $initialize.TotalSeconds; Samples = $samples; Status = (Status) } |
        ConvertTo-Json -Depth 10
} finally { & "$dev/Stop-Dev.ps1" -Workspace $Workspace }
