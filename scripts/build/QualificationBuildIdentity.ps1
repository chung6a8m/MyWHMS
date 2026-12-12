. (Join-Path $PSScriptRoot 'QualificationProvenance.ps1')
. (Join-Path $PSScriptRoot 'ToolchainPins.ps1')
$script:QualificationBuildDirectory = $PSScriptRoot

function Read-QualificationGitText([string]$Repository, [string[]]$Arguments) {
    $command = (Get-Command git -CommandType Application -TotalCount 1).Source
    $start = [Diagnostics.ProcessStartInfo]::new($command)
    $start.WorkingDirectory = $Repository
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.StandardOutputEncoding = [Text.UTF8Encoding]::new($false, $true)
    foreach ($argument in $Arguments) { $start.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($start)
    try {
        $stderr = $process.StandardError.ReadToEndAsync()
        $stdout = $process.StandardOutput.ReadToEnd()
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "Git $($Arguments[0]) failed: $($stderr.GetAwaiter().GetResult())" }
        $stdout
    } finally { $process.Dispose() }
}

function Resolve-QualificationCommit([string]$Repository, [string]$Ref) {
    $sha = (Read-QualificationGitText $Repository @('rev-parse', '--verify', '--end-of-options', "$Ref^{commit}")).Trim()
    if ($sha -cnotmatch '^[0-9a-f]{40}$') { throw "Could not resolve qualification commit '$Ref'." }
    $sha
}

function Get-QualificationSourceInventory([string]$Repository, [string]$Sha) {
    $tree = Read-QualificationGitText $Repository @('ls-tree', '-rz', '--full-tree', $Sha)
    $comparison = if ($IsWindows) { [StringComparer]::OrdinalIgnoreCase } else { [StringComparer]::Ordinal }
    $seen = [Collections.Generic.HashSet[string]]::new($comparison)
    foreach ($record in $tree.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)) {
        $path = $record.Substring($record.IndexOf("`t") + 1)
        if ($path -cmatch '^(docs|vendor)(/|$)') { continue }
        if ($record -cnotmatch '^100(644|755) blob ([0-9a-f]{40})\t[^\r\n]+$' -or
            $path -match '(^|/)\.\.?(/|$)|^/|[\\\x00-\x1f]' -or !$seen.Add($path)) {
            throw "Unsupported linked, duplicate or non-file qualification source: $path."
        }
        [ordered]@{ path = $path; mode = "100$($Matches[1])"; blob = $Matches[2] }
    }
}

function Get-QualificationUtf8Hash([string]$Text) {
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($Text))).ToLowerInvariant()
}

function Get-QualificationOverlay([string]$Repository, [string]$Source, [string]$Active) {
    $globalPath = 'global.json'
    $projectPath = 'src/MyWHMS.Web/MyWHMS.Web.csproj'
    $global = Read-QualificationGitText $Repository @('show', "${Source}:$globalPath")
    $project = Read-QualificationGitText $Repository @('show', "${Source}:$projectPath")
    $declared = Read-WhmsToolchainPins $global $project
    $effective = Read-WhmsToolchainPins (Read-QualificationGitText $Repository @('show', "${Active}:$globalPath")) `
        (Read-QualificationGitText $Repository @('show', "${Active}:$projectPath"))
    $changes = [ordered]@{}
    $edits = @(foreach ($pin in 'sdk', 'runtime') {
        if ($declared[$pin] -ceq $effective[$pin]) { continue }
        $pattern = if ($pin -ceq 'sdk') { '(?<prefix>"version"\s*:\s*")' + [regex]::Escape($declared[$pin]) + '(?<suffix>")' }
            else { '(?<prefix><RuntimeFrameworkVersion>)' + [regex]::Escape($declared[$pin]) + '(?<suffix></RuntimeFrameworkVersion>)' }
        $path = if ($pin -ceq 'sdk') { $globalPath } else { $projectPath }
        $original = if ($pin -ceq 'sdk') { $global } else { $project }
        if ([regex]::Matches($original, $pattern).Count -ne 1) { throw "Unrecognized .NET pin overlay layout in $path." }
        $replacement = '${prefix}' + $effective[$pin] + '${suffix}'
        $updated = [regex]::Replace($original, $pattern, $replacement)
        $changes[$path] = $updated
        [ordered]@{
            path = $path; pin = $pin; declared = $declared[$pin]; effective = $effective[$pin]
            beforeSha256 = Get-QualificationUtf8Hash $original
            afterSha256 = Get-QualificationUtf8Hash $updated
        }
    })
    $overlay = [ordered]@{ schemaVersion = 1; edits = $edits }
    [ordered]@{ declared = $declared; effective = $effective; overlay = $overlay; changes = $changes }
}

function Get-QualificationBuildIdentity([System.Collections.IDictionary]$Request) {
    $repository = Get-QualificationPlainDirectory $Request.Repository -Existing
    if (!$Request.SourceRef -or !$Request.ToolchainSourceRef) { throw 'Expected explicit source and active toolchain refs.' }
    if ($Request.Configuration -cne 'Release') { throw 'Qualification supports the Release configuration.' }
    foreach ($property in $Request.Keys) {
        if ($property -cnotin 'Repository', 'SourceRef', 'ToolchainSourceRef', 'Configuration', 'BuildProfile') {
            throw "Unsupported qualification build request property '$property'."
        }
    }
    $profile = Get-WhmsBuildProfile ($Request['BuildProfile'] ?? 'Default')
    $sha = Resolve-QualificationCommit $repository $Request.SourceRef
    $profileLock = Get-WhmsProfileLockIdentity $repository $sha $profile
    $active = Resolve-QualificationCommit $repository $Request.ToolchainSourceRef
    $sourceTree = (Read-QualificationGitText $repository @('rev-parse', '--verify', "$sha^{tree}")).Trim()
    $inventory = @(Get-QualificationSourceInventory $repository $sha)
    $sourceInventoryHash = Get-QualificationValueHash $inventory
    $resolvedOverlay = Get-QualificationOverlay $repository $sha $active
    $overlayHash = Get-QualificationValueHash $resolvedOverlay.overlay
    $drivers = [ordered]@{}
    foreach ($name in 'Invoke-BuildSmoke.ps1', 'BuildProfiles.ps1', 'QualificationProvenance.ps1', 'QualificationBuildIdentity.ps1',
        'ToolchainPins.ps1', 'QualificationStorage.ps1', 'QualificationCache.ps1', 'QualificationMetrics.ps1') {
        $drivers[$name] = (Get-FileHash -LiteralPath (Join-Path $script:QualificationBuildDirectory $name)).Hash.ToLowerInvariant()
    }
    $dependencyInputs = @($inventory | Where-Object {
        $_.path -ceq $profile.lockFilePath -or
        $_.path -match '(?i)(^|/)(\.node-version|\.npmrc|nuget\.config|package(?:-lock)?\.json|dotnet-tools\.json|Directory\.(?:Build|Packages)\.(?:props|targets))$'
    })
    $generatorInputs = @($inventory | Where-Object path -Match '(^|/)(sergen\.json|tsbuild\.[cm]?js|(?:ts|js)config(?:\.[^.]+)?\.json)$')
    $node = (Read-QualificationGitText $repository @('show', "${sha}:.node-version")).Trim()
    $npm = (Read-QualificationGitText $repository @('show', "${sha}:src/MyWHMS.Web/package.json") | ConvertFrom-Json -AsHashtable).engines.npm
    if ($node -cnotmatch '^\d+\.\d+\.\d+$' -or $npm -cnotmatch '^\d+\.\d+\.\d+$') { throw 'Expected exact Node and npm pins.' }
    $isolationFiles = @(foreach ($name in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props') {
        if ($name -cnotin $inventory.path) {
            # Stop parent-directory MSBuild configuration discovery without altering a committed file.
            [ordered]@{ path = $name; content = '<Project />' }
        }
    })
    $inputs = [ordered]@{
        sourceSha = $sha; sourceTree = $sourceTree; sourceInventorySha256 = $sourceInventoryHash
        buildProfile = $profile; profileLock = $profileLock
        overlay = $resolvedOverlay.overlay; overlaySha256 = $overlayHash
        effectiveSourceSha256 = Get-QualificationValueHash ([ordered]@{ sourceInventorySha256 = $sourceInventoryHash; overlaySha256 = $overlayHash; isolationFiles = $isolationFiles })
        sourceDeclaredPins = $resolvedOverlay.declared
        pins = $resolvedOverlay.effective
        toolVersions = [ordered]@{ node = $node; npm = $npm; powerShell = $PSVersionTable.PSVersion.ToString() }
        buildProperties = [ordered]@{
            configuration = 'Release'; lockedRestore = $true; frameworkDependent = $true; skipTSBuild = $false
            isolationFiles = $isolationFiles; frontendEnvironment = 'committed-npmrc-with-empty-user-and-global-config'
        }
        platform = [ordered]@{
            runtimeIdentifier = [Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
            osArchitecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
            processArchitecture = [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString()
        }
        buildDrivers = $drivers; dependencyInputs = $dependencyInputs; generatorInputs = $generatorInputs
    }
    [ordered]@{
        schemaVersion = 2; key = Get-QualificationValueHash $inputs; inputs = $inputs
        activeToolchainSourceSha = $active; sourceDeclaredPins = $resolvedOverlay.declared; sourceInventory = $inventory
    }
}

function Set-QualificationBuildOverlay([string]$Repository, [string]$Source, [System.Collections.IDictionary]$Identity) {
    $resolved = Get-QualificationOverlay $Repository $Identity.inputs.sourceSha $Identity.activeToolchainSourceSha
    if ((Get-QualificationValueHash $resolved.overlay) -cne $Identity.inputs.overlaySha256) { throw 'Qualification overlay identity changed.' }
    foreach ($edit in $resolved.overlay.edits) {
        $file = Get-QualificationPlainFile (Join-Path $Source $edit.path)
        if ((Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant() -cne $edit.beforeSha256) { throw "Archived input differs from original overlay declaration: $($edit.path)." }
        [IO.File]::WriteAllText($file, $resolved.changes[$edit.path])
    }
    Assert-QualificationOverlay $Source $Identity
}

function Assert-QualificationOverlay([string]$Source, [System.Collections.IDictionary]$Identity) {
    foreach ($edit in $Identity.inputs.overlay.edits) {
        $file = Get-QualificationPlainFile (Join-Path $Source $edit.path)
        if ((Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant() -cne $edit.afterSha256) { throw "Effective overlay file changed: $($edit.path)." }
    }
    if ((Get-QualificationValueHash (Get-WhmsToolchainPins $Source)) -cne (Get-QualificationValueHash $Identity.inputs.pins)) {
        throw 'Exported build does not use the effective exact .NET pins.'
    }
}
