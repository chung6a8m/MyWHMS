function Get-WhmsBuildProfile([string]$Name = 'Default') {
    if ($Name -cnotin 'Default', 'LaptopWinX64') {
        throw "Unknown build profile '$Name'. Choose Default or LaptopWinX64."
    }
    $laptop = $Name -ceq 'LaptopWinX64'
    [ordered]@{
        name = $Name
        configuration = 'Release'
        targetFramework = 'net10.0'
        targetRuntimeIdentifier = $(if ($laptop) { 'win-x64' } else { '' })
        selfContained = $false
        lockFilePath = $(if ($laptop) { 'src/MyWHMS.Web/packages.laptop-win-x64.lock.json' } else { 'src/MyWHMS.Web/packages.lock.json' })
    }
}

function Get-WhmsProfileLockIdentity([string]$Repository, [string]$SourceSha, [System.Collections.IDictionary]$Profile) {
    if ($SourceSha -cnotmatch '^[0-9a-f]{40}$') { throw 'A full source commit SHA is required for profile lock selection.' }
    $path = $Profile.lockFilePath
    # Hash raw Git blob bytes so the identity agrees with a source archive on either platform.
    $git = (Get-Command git -CommandType Application -TotalCount 1).Source
    $start = [Diagnostics.ProcessStartInfo]::new($git)
    $start.WorkingDirectory = $Repository
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($argument in 'cat-file', 'blob', "${SourceSha}:$path") { $start.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($start)
    try {
        $stderr = $process.StandardError.ReadToEndAsync()
        $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($process.StandardOutput.BaseStream)).ToLowerInvariant()
        $process.WaitForExit()
        $null = $stderr.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) { throw "Source $SourceSha has no committed $($Profile.name) lock at '$path'." }
        [ordered]@{ sourceSha = $SourceSha; path = $path; sha256 = $hash }
    } finally { $process.Dispose() }
}
