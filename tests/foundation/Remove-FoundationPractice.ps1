function Remove-PracticeDirectory([string]$Parent, [string]$Name) {
    $directory = Join-Path $Parent $Name
    if (!(Test-Path -LiteralPath $directory)) { return }
    $item = Get-Item -LiteralPath $directory -Force
    if (!$item.PSIsContainer -or $item.FullName -ne $directory -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Practice cleanup path changed.'
    }
    Remove-Item -LiteralPath $item.FullName -Recurse -Force
}

function Invoke-FoundationCleanup(
    [string]$Instance,
    [bool]$InstanceCreated,
    [string]$LocalDb,
    [string]$SqlCmd,
    [string[]]$SqlArgs,
    [string]$TempRoot
) {
    if ($Instance -cnotmatch '^MyWhms00C_([0-9a-f]{32})$') { throw 'Invalid practice instance name.' }
    $scratchName = 'mywhms-foundation-' + $Matches[1]
    $steps = [ordered]@{}
    foreach ($step in 'FoundationFresh', 'FoundationUpgrade', 'stop', 'delete', 'verifyInstanceAbsent', 'diagnostics') {
        $steps[$step] = @{ status = 'not-needed' }
    }

    function Invoke-CleanupStep([string]$Name, [scriptblock]$Action) {
        try {
            & $Action | Out-Host
            $steps[$Name] = @{ status = 'passed' }
        } catch {
            $steps[$Name] = @{ status = 'failed'; error = $_.Exception.Message }
        }
    }

    if ($InstanceCreated) {
        if ($SqlArgs) {
            foreach ($database in 'FoundationFresh', 'FoundationUpgrade') {
                Invoke-CleanupStep $database {
                    Invoke-Checked $SqlCmd ($SqlArgs + @('-d', 'master', '-Q',
                        "IF DB_ID(N'$database') IS NOT NULL BEGIN ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database]; END;"))
                }
            }
        }

        Invoke-CleanupStep 'stop' { Invoke-Checked $LocalDb @('stop', $Instance, '-k') }
        Invoke-CleanupStep 'delete' { Invoke-Checked $LocalDb @('delete', $Instance) }
        Invoke-CleanupStep 'verifyInstanceAbsent' {
            $registered = Invoke-Checked $LocalDb @('info') | ForEach-Object Trim
            if ($registered -contains $Instance) { throw 'The practice instance remains registered.' }
        }
        if ($steps.verifyInstanceAbsent.status -eq 'passed') {
            # An already-stopped or absent instance can return a nonzero exit before confirmed removal.
            foreach ($step in 'stop', 'delete') {
                if ($steps[$step].status -eq 'failed') { $steps[$step].status = 'recovered' }
            }
            Invoke-CleanupStep 'diagnostics' {
                $instanceRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Microsoft/Microsoft SQL Server Local DB/Instances'
                Remove-PracticeDirectory $instanceRoot $Instance
            }
        } else {
            $steps.diagnostics = @{ status = 'blocked' }
        }
    }

    Invoke-CleanupStep 'scratch' { Remove-PracticeDirectory $TempRoot $scratchName }
    $failed = @($steps.Keys | Where-Object { $steps[$_].status -in 'failed', 'blocked' })
    return @{
        status = if ($failed.Count) { 'failed' } else { 'passed' }
        steps = $steps
        incomplete = $failed
    }
}
