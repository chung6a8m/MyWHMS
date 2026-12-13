function Measure-QualificationPhase([string]$Name, [scriptblock]$Action) {
    $ErrorActionPreference = 'Stop'
    $PSNativeCommandUseErrorActionPreference = $true
    $phaseOutput = [Collections.Generic.List[object]]::new()
    $phaseFailure = $null
    $phaseStartedUtc = [datetimeoffset]::UtcNow
    $phaseTimer = [Diagnostics.Stopwatch]::StartNew()
    try {
        & $Action | ForEach-Object { $phaseOutput.Add($_) }
    } catch {
        $phaseFailure = $_
    } finally {
        $phaseTimer.Stop()
        $phaseEndedUtc = [datetimeoffset]::UtcNow
    }

    $result = [ordered]@{
        name = $Name
        status = 'PASS'
        startedUtc = $phaseStartedUtc
        endedUtc = $phaseEndedUtc
        elapsedMilliseconds = $phaseTimer.Elapsed.TotalMilliseconds
        output = $phaseOutput.ToArray()
        error = $phaseFailure
    }
    if ($null -ne $phaseFailure) {
        $result.status = 'FAIL'
        $result.failure = [ordered]@{
            message = $phaseFailure.Exception.Message
            exceptionType = $phaseFailure.Exception.GetType().FullName
            errorId = $phaseFailure.FullyQualifiedErrorId
            position = $phaseFailure.InvocationInfo.PositionMessage
        }
        if ($phaseFailure.Exception.PSObject.Properties['ExitCode']) {
            $result.failure.exitCode = $phaseFailure.Exception.ExitCode
        }
    }
    $result
}

function Read-QualificationFileLength([IO.FileInfo]$File) {
    try {
        $File.Refresh()
        $File.Length
    } catch [IO.FileNotFoundException], [IO.DirectoryNotFoundException] {
        # The entry existed at enumeration time. No length is available now.
        return $null
    }
}

function Test-QualificationOwnedJunction([IO.FileSystemInfo]$Entry, [string]$Root) {
    # Keep the established opt-in/receipt names: POSIX package aliases may target directories or files.
    $linkType = if ($IsWindows) { 'Junction' } else { 'SymbolicLink' }
    $comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    if (($IsWindows -and $Entry -isnot [IO.DirectoryInfo]) -or $Entry.LinkType -cne $linkType) { return $false }
    try {
        $target = $Entry.ResolveLinkTarget($false)
        if ($null -eq $target) { return $false }
        $prefix = $Root.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
        if (!$target.FullName.StartsWith($prefix, $comparison)) { return $false }
        $attributes = [IO.File]::GetAttributes($target.FullName)
        if ($attributes -band [IO.FileAttributes]::ReparsePoint) { return $false }
        $targetIsDirectory = [bool]($attributes -band [IO.FileAttributes]::Directory)
        if ($targetIsDirectory -ne ($Entry -is [IO.DirectoryInfo])) { return $false }
        $parent = if ($targetIsDirectory) { [IO.DirectoryInfo]::new($target.FullName) } else { [IO.FileInfo]::new($target.FullName).Directory }
        for (; !$parent.FullName.Equals($Root, $comparison); $parent = $parent.Parent) {
            $attributes = [IO.File]::GetAttributes($parent.FullName)
            if (!($attributes -band [IO.FileAttributes]::Directory) -or ($attributes -band [IO.FileAttributes]::ReparsePoint)) { return $false }
        }
        return $true
    } catch [IO.IOException], [UnauthorizedAccessException] { return $false }
}

function Get-QualificationDirectoryStorage([string]$Name, [string]$Path, [bool]$AllowOwnedJunctions) {
    $category = [ordered]@{
        name = $Name
        path = $Path
        status = 'ABSENT'
        logicalBytes = 0L
        observedLogicalBytes = 0L
        observedFileCount = 0
        inaccessibleEntryCount = 0
        disappearedEntryCount = 0
        excludedLinkCount = 0
        ownedJunctionCount = 0
    }

    # Check ancestors as well as the requested root to avoid counting someone else's files through a junction.
    $directory = [IO.DirectoryInfo]::new($Path)
    $rootPresent = $false
    for ($ancestor = $directory; $null -ne $ancestor; $ancestor = $ancestor.Parent) {
        try { $attributes = [IO.File]::GetAttributes($ancestor.FullName) }
        catch [IO.FileNotFoundException], [IO.DirectoryNotFoundException] { continue }

        if ($attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Qualification storage root '$Name' has a linked path component at $($ancestor.FullName)."
        }
        if (!($attributes -band [IO.FileAttributes]::Directory)) {
            throw "Qualification storage root '$Name' must be a directory: $($ancestor.FullName)"
        }
        if ($ancestor -eq $directory) { $rootPresent = $true }
    }
    if (!$rootPresent) { return $category }

    $category.status = 'MEASURED'
    $directories = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
    $directories.Push($directory)
    while ($directories.Count) {
        $current = $directories.Pop()
        try {
            $attributes = [IO.File]::GetAttributes($current.FullName)
            if ($attributes -band [IO.FileAttributes]::ReparsePoint) {
                $category.excludedLinkCount++
                continue
            }
            $entries = $current.GetFileSystemInfos()
        } catch [IO.FileNotFoundException], [IO.DirectoryNotFoundException] {
            $category.disappearedEntryCount++
            continue
        } catch [IO.IOException], [UnauthorizedAccessException] {
            $category.inaccessibleEntryCount++
            continue
        }

        foreach ($entry in $entries) {
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                # An approved local alias is counted only through its ordinary target's walk.
                if ($AllowOwnedJunctions -and (Test-QualificationOwnedJunction $entry $Path)) { $category.ownedJunctionCount++ }
                else { $category.excludedLinkCount++ }
            } elseif ($entry -is [IO.DirectoryInfo]) {
                $directories.Push($entry)
            } else {
                try { $length = Read-QualificationFileLength $entry }
                catch [IO.IOException], [UnauthorizedAccessException] {
                    $category.inaccessibleEntryCount++
                    continue
                }
                if ($null -eq $length) {
                    $category.disappearedEntryCount++
                } else {
                    $category.observedLogicalBytes += $length
                    $category.observedFileCount++
                }
            }
        }
    }
    if ($category.disappearedEntryCount -or $category.inaccessibleEntryCount -or $category.excludedLinkCount) {
        $category.status = 'INCOMPLETE'
        $category.logicalBytes = $null
    } else {
        $category.logicalBytes = $category.observedLogicalBytes
    }
    $category
}

function Get-QualificationStorage([hashtable]$Roots, [string[]]$AllowOwnedJunctions = @()) {
    if (!$Roots.Count) { throw 'Declare at least one owned qualification storage root.' }
    foreach ($name in $AllowOwnedJunctions) {
        if (!$Roots.ContainsKey($name)) { throw "Unknown storage category '$name' for owned junctions." }
    }
    $paths = [ordered]@{}
    $separator = [IO.Path]::DirectorySeparatorChar
    $comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    foreach ($name in ($Roots.Keys | Sort-Object)) {
        $path = $Roots[$name]
        if ($path -isnot [string] -or ![IO.Path]::IsPathFullyQualified($path)) {
            throw "Qualification storage root '$name' needs an absolute filesystem path."
        }
        $path = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($path))
        $prefix = $path.TrimEnd($separator) + $separator
        foreach ($other in $paths.Values) {
            $otherPrefix = $other.TrimEnd($separator) + $separator
            if ($prefix.StartsWith($otherPrefix, $comparison) -or $otherPrefix.StartsWith($prefix, $comparison)) {
                throw "Qualification storage roots overlap: '$path' and '$other'."
            }
        }
        $paths.Add($name, $path)
    }

    $started = [datetimeoffset]::UtcNow
    $categories = @(foreach ($name in $paths.Keys) { Get-QualificationDirectoryStorage $name $paths[$name] ($name -in $AllowOwnedJunctions) })
    $observed = 0L
    foreach ($category in $categories) { $observed += $category.observedLogicalBytes }
    $incomplete = $categories.status -contains 'INCOMPLETE'
    [ordered]@{
        startedUtc = $started
        endedUtc = [datetimeoffset]::UtcNow
        status = if ($incomplete) { 'INCOMPLETE' } else { 'MEASURED' }
        byteKind = 'logicalFileLength'
        logicalBytes = if (!$incomplete) { $observed }
        observedLogicalBytes = $observed
        categories = $categories
        allocatedBytes = @{ status = 'UNAVAILABLE'; reason = 'File allocation was not measured.' }
        diskIo = @{ status = 'UNAVAILABLE'; reason = 'Disk I/O counters were not collected.' }
        limitation = 'A live filesystem walk sums file lengths and is not an atomic storage snapshot.'
    }
}

function Measure-QualificationCleanup([hashtable]$Roots, [scriptblock]$Action) {
    $before = Get-QualificationStorage $Roots
    $phase = Measure-QualificationPhase 'cleanup' $Action
    $after = Get-QualificationStorage $Roots
    [ordered]@{ before = $before; after = $after; phase = $phase }
}

function Get-QualificationBaselineAssessment($Observation) {
    $functionalStatus = $Observation.functionalStatus
    $legacyReport = !$functionalStatus
    if ($legacyReport) {
        # The original reports recorded aggregate status; derive functional success from the captured phases.
        $functionalPhases = @($Observation.phases | Where-Object name -CNE 'cleanup')
        $functionalStatus = if (!$Observation.error -and $functionalPhases.Count -and
            !@($functionalPhases | Where-Object status -CNE 'PASS').Count) { 'PASS' } else { 'FAILED' }
    }
    $cleanup = @($Observation.phases | Where-Object name -CEQ 'cleanup')
    $cleanupConfirmed = !$Observation.cleanupError -and $cleanup.Count -eq 1 -and $cleanup[0].status -ceq 'PASS'
    $issues = [Collections.Generic.List[string]]::new()
    if ($legacyReport -and $Observation.status -cne 'PASS') { $issues.Add('The original aggregate measurement did not pass.') }
    foreach ($snapshot in 'storageBeforeCleanup', 'storageAfterCleanup') {
        $storage = $Observation[$snapshot]
        if (!$storage) {
            $issues.Add("$snapshot is unavailable.")
            continue
        }
        if ($storage.status -cne 'MEASURED' -or $storage.byteKind -cne 'logicalFileLength' -or $null -eq $storage.logicalBytes) {
            $issues.Add("$snapshot is not a complete logical-byte observation.")
        }
        foreach ($name in 'durableReport', 'publishCache', 'releaseSourceAndBuild', 'scratch') {
            $categories = @($storage.categories | Where-Object name -CEQ $name)
            if ($categories.Count -ne 1) {
                $issues.Add("$snapshot/$name requires exactly one mandatory category.")
                continue
            }
            $category = $categories[0]
            $expectedAbsent = $snapshot -ceq 'storageAfterCleanup' -and $name -ceq 'scratch' -and $cleanupConfirmed
            if ($expectedAbsent -and $category.status -ceq 'ABSENT' -and $null -ne $category.logicalBytes -and
                $category.logicalBytes -eq 0 -and $null -ne $category.observedLogicalBytes -and $category.observedLogicalBytes -eq 0) {
                continue
            }
            if ($category.status -cne 'MEASURED' -or $null -eq $category.logicalBytes -or $category.logicalBytes -lt 0 -or
                $category.logicalBytes -ne $category.observedLogicalBytes -or
                $category.inaccessibleEntryCount -or $category.disappearedEntryCount -or $category.excludedLinkCount) {
                $issues.Add("$snapshot/$name has status '$($category.status)' or incomplete logical bytes.")
            } elseif ($snapshot -ceq 'storageAfterCleanup' -and $name -ceq 'scratch') {
                $issues.Add("$snapshot/$name still exists after cleanup.")
            }
        }
    }
    [ordered]@{
        functionalStatus = $functionalStatus
        cleanupStatus = if ($cleanupConfirmed) { 'PASS' } else { 'NOT_VERIFIED' }
        measurementStatus = if ($issues.Count) { 'INCOMPLETE' } else { 'COMPLETE' }
        baselineStatus = if ($functionalStatus -ceq 'PASS' -and $cleanupConfirmed -and !$issues.Count) { 'ELIGIBLE' } else { 'NOT_VERIFIED' }
        measurementIssues = $issues.ToArray()
    }
}

function Get-QualificationSampling([object[]]$Samples = @(), [double]$IntervalSeconds) {
    if (!$Samples.Count) {
        return [ordered]@{
            status = 'NOT_SAMPLED'
            samples = @()
            gaps = @()
            limitation = 'No periodic observations were collected.'
        }
    }
    if ($IntervalSeconds -le 0 -or ![double]::IsFinite($IntervalSeconds)) {
        throw 'A positive nominal sampling interval is required with samples.'
    }

    $gaps = [Collections.Generic.List[object]]::new()
    $previous = $null
    $maximum = 0L
    $observations = @(foreach ($sample in $Samples) {
        if ($null -eq $sample.timestampUtc -or ($sample.logicalBytes -isnot [long] -and $sample.logicalBytes -isnot [int]) -or
            $sample.logicalBytes -lt 0) {
            throw 'Samples require a timestamp and nonnegative logical byte count.'
        }
        $timestamp = ([datetimeoffset]$sample.timestampUtc).ToUniversalTime()
        if ($null -ne $previous) {
            $seconds = ($timestamp - $previous).TotalSeconds
            if ($seconds -le 0) { throw 'Sample timestamps must be strictly increasing.' }
            if ($seconds -gt $IntervalSeconds) {
                $gaps.Add([ordered]@{ fromUtc = $previous; toUtc = $timestamp; durationSeconds = $seconds })
            }
        }
        $previous = $timestamp
        $maximum = [Math]::Max($maximum, $sample.logicalBytes)
        [ordered]@{ timestampUtc = $timestamp; logicalBytes = $sample.logicalBytes }
    })

    [ordered]@{
        status = 'SAMPLED'
        intervalSeconds = $IntervalSeconds
        byteKind = 'logicalFileLength'
        samples = $observations
        gaps = $gaps.ToArray()
        sampledObservedMaximumBytes = $maximum
        limitation = 'The maximum is over collected observations. Gaps are intervals between observations longer than the nominal interval.'
    }
}
