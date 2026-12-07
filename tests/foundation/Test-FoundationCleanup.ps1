#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Remove-FoundationPractice.ps1')

$instance = 'MyWhms00C_' + ('0' * 32)
$calls = [Collections.Generic.List[string]]::new()

function Invoke-Checked([string]$Command, [string[]]$Arguments) {
    if ($Command -eq 'sqlcmd') {
        $query = $Arguments[-1]
        $name = if ($query.Contains('[FoundationFresh]')) { 'FoundationFresh' } else { 'FoundationUpgrade' }
        $calls.Add($name)
        if ($name -eq 'FoundationFresh') { throw 'Injected first database drop failure.' }
        return
    }

    if ($Command -ne 'sqllocaldb') { throw "Unexpected command $Command." }
    $step = $Arguments[0]
    $calls.Add($step)
    switch ($step) {
        'stop' { throw 'Injected LocalDB stop failure.' }
        'delete' { if ($scenario -eq 'instance-remains') { throw 'Injected LocalDB delete failure.' } }
        'info' {
            if ($scenario -eq 'instance-remains') { return $instance }
            if ($scenario -eq 'verification-fails') { throw 'Injected LocalDB registration check failure.' }
        }
        default { throw "Unexpected LocalDB command $step." }
    }
}

function Remove-PracticeDirectory([string]$Parent, [string]$Name) {
    $calls.Add($(if ($Name -eq $instance) { 'diagnostics' } else { 'scratch' }))
}

function Assert-Equal($Expected, $Actual, [string]$Check) {
    if ($Expected -cne $Actual) { throw "$Check expected '$Expected' but observed '$Actual'." }
}

$scenario = 'already-stopped'
$observed = Invoke-FoundationCleanup $instance $true 'sqllocaldb' 'sqlcmd' $null 'temporary'
Assert-Equal 'stop,delete,info,diagnostics,scratch' ($calls -join ',') 'Cleanup after start failure'
Assert-Equal 'passed' $observed.status 'Cleanup after confirmed instance deletion'
Assert-Equal 'recovered' $observed.steps.stop.status 'Stop error with confirmed recovery'
Assert-Equal 'not-needed' $observed.steps.FoundationFresh.status 'Database cleanup before startup'

$calls.Clear()
$scenario = 'instance-remains'
$observed = Invoke-FoundationCleanup $instance $true 'sqllocaldb' 'sqlcmd' @('-S', 'disposable') 'temporary'
Assert-Equal 'FoundationFresh,FoundationUpgrade,stop,delete,info,scratch' ($calls -join ',') 'Independent cleanup attempts'
Assert-Equal 'failed' $observed.status 'Incomplete cleanup result'
Assert-Equal 'Injected first database drop failure.' $observed.steps.FoundationFresh.error 'Database failure retained'
Assert-Equal 'passed' $observed.steps.FoundationUpgrade.status 'Second database cleanup'
Assert-Equal 'failed' $observed.steps.delete.status 'Instance deletion failure retained'
Assert-Equal 'blocked' $observed.steps.diagnostics.status 'Diagnostic directory preserved for a registered instance'

$calls.Clear()
$scenario = 'verification-fails'
$observed = Invoke-FoundationCleanup $instance $true 'sqllocaldb' 'sqlcmd' $null 'temporary'
Assert-Equal 'stop,delete,info,scratch' ($calls -join ',') 'Unverified deletion leaves diagnostics alone'
Assert-Equal 'failed' $observed.status 'Unverified instance deletion result'
Assert-Equal 'failed' $observed.steps.verifyInstanceAbsent.status 'Registration check failure retained'

'Foundation cleanup fault-path tests passed (3 scenarios).'
