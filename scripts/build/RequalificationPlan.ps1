#Requires -Version 7.0

function Read-RequalificationPlan([string]$Path) {
    $document = Get-Content -LiteralPath $Path -Raw -ErrorAction Stop | ConvertFrom-Json -AsHashtable -ErrorAction Stop
    if ($document -isnot [hashtable] -or $document.schemaVersion -cne 1) { throw "Unsupported requalification plan schema in '$Path'." }
    $document
}

function Invoke-RequalificationGit([string]$Repository, [string[]]$Arguments) {
    $PSNativeCommandUseErrorActionPreference = $false
    $output = & git -C $Repository @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Git $($Arguments -join ' ') failed: $output" }
    $output
}

function Get-RequalificationGitTree([string]$Repository, [string]$Sha) {
    if ($Sha -cnotmatch '^[0-9a-f]{40}$' -or
        (Invoke-RequalificationGit $Repository @('rev-parse', '--verify', "$Sha^{commit}")) -cne $Sha) {
        throw "Expected a full commit SHA, got '$Sha'."
    }
    Invoke-RequalificationGit $Repository @('rev-parse', '--verify', "$Sha^{tree}")
}

function Get-RequalificationGitDelta([string]$Repository, [string]$From, [string]$To) {
    $null = Get-RequalificationGitTree $Repository $From
    $null = Get-RequalificationGitTree $Repository $To
    $raw = (Invoke-RequalificationGit $Repository @('diff', '--no-ext-diff', '--name-status', '--no-renames', '-z', $From, $To, '--')) -join "`n"
    $paths = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    if ($raw.Length) {
        $entries = $raw.Split([char]0)
        if ($entries[-1] -cne '' -or $entries.Count % 2 -ne 1) { throw 'Git change output is incomplete.' }
        for ($index = 0; $index -lt $entries.Count - 1; $index += 2) {
            $paths.Add($entries[$index + 1], $entries[$index])
        }
    }
    return ,$paths
}

function Assert-RequalificationText($Value, [string]$Field) {
    if ($Value -isnot [string] -or [string]::IsNullOrWhiteSpace($Value)) { throw "Missing or invalid $Field." }
}

function Assert-RequalificationField($Value, [type]$Type, [string]$Field) {
    if ($Value -isnot $Type) { throw "Missing or invalid $Field." }
}

function Get-RequalificationIndex([object[]]$Items, [string]$Label) {
    $index = @{}
    foreach ($item in $Items) {
        if ($item -isnot [hashtable] -or $item.id -cnotmatch '^[A-Za-z0-9][A-Za-z0-9._-]*$') { throw "Invalid $Label ID." }
        if ($index.ContainsKey($item.id)) { throw "Duplicate $Label ID '$($item.id)'." }
        $index.Add($item.id, $item)
    }
    return ,$index
}

function Assert-RequalificationIds($Ids, [string]$Label) {
    Assert-RequalificationField $Ids ([array]) $Label
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($id in $Ids) {
        Assert-RequalificationText $id $Label
        if (!$seen.Add($id)) { throw "Duplicate $Label '$id'." }
    }
}

function Test-RequalificationValue($Expected, $Actual) {
    if ($Expected -is [hashtable]) {
        if ($Actual -isnot [hashtable] -or $Expected.Count -ne $Actual.Count) { return $false }
        foreach ($key in $Expected.Keys) {
            if (!$Actual.Contains($key) -or !(Test-RequalificationValue $Expected[$key] $Actual[$key])) { return $false }
        }
        return $true
    }
    if ($Expected -is [array]) {
        if ($Actual -isnot [array] -or $Expected.Count -ne $Actual.Count) { return $false }
        for ($index = 0; $index -lt $Expected.Count; $index++) {
            if (!(Test-RequalificationValue $Expected[$index] $Actual[$index])) { return $false }
        }
        return $true
    }
    return ($Expected -ceq $Actual)
}

function Get-RequalificationEvidencePath([string]$Root, [string]$Path) {
    Assert-RequalificationText $Path 'receipt or archive path'
    [IO.Path]::GetFullPath($Path, $Root)
}

function Read-RequalificationEvidence([string]$Path, [string]$Sha256) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Evidence file missing at '$Path'." }
    $bytes = [IO.File]::ReadAllBytes($Path)
    $actual = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    if ($Sha256 -notmatch '^[0-9a-f]{64}$' -or $actual -ne $Sha256) { throw "Evidence hash mismatch at '$Path'." }
    [Text.Encoding]::UTF8.GetString($bytes).TrimStart([char]0xfeff) | ConvertFrom-Json -AsHashtable -ErrorAction Stop
}

function Assert-RequalificationEvidence([hashtable]$Receipt, [string]$Id, [string]$Sha, [hashtable]$Environment) {
    if ($Receipt.schemaVersion -cne 1 -or $Receipt.evidenceId -cne $Id -or $Receipt.testedSha -cne $Sha -or
        !(Test-RequalificationValue $Environment $Receipt.environment)) {
        throw "Receipt identity or environment mismatch for '$Id'."
    }
    Assert-RequalificationText $Receipt.suiteId "receipt suite ID for '$Id'"
    Assert-RequalificationField $Receipt.counts ([hashtable]) "receipt counts for '$Id'"
    foreach ($count in 'passed', 'failed', 'skipped') {
        $value = $Receipt.counts[$count]
        if (($value -isnot [int] -and $value -isnot [long]) -or $value -lt 0) { throw "Invalid receipt count '$count' for '$Id'." }
    }
    Assert-RequalificationField $Receipt.limitations ([array]) "receipt limitations for '$Id'"
    Assert-RequalificationField $Receipt.failures ([array]) "receipt failed attempts for '$Id'"
    if ($Receipt.status -cnotin 'PASS', 'FAIL', 'FAILED', 'SKIPPED', 'CANCELLED', 'BLOCKED', 'NOT_VERIFIED') {
        throw "Unexpected receipt result for '$Id'."
    }
    if ($Receipt.status -ceq 'PASS' -and (!$Receipt.counts.passed -or $Receipt.counts.failed -or $Receipt.counts.skipped -or
        @($Receipt.failures | Where-Object { [string]::IsNullOrWhiteSpace($_.resolution) }).Count)) {
        throw "Receipt for '$Id' contains unresolved failures, skipped checks or no successful assertions."
    }
}

function Assert-RequalificationPlan {
    param([hashtable]$Plan, [string]$Repository, [string]$RegistryPath, [string]$EvidenceRoot = $Repository)

    $EvidenceRoot = [IO.Path]::GetFullPath($EvidenceRoot)
    if ($Plan.schemaVersion -cne 1) { throw 'Unsupported requalification plan schema.' }
    Assert-RequalificationText $Plan.increment 'increment'
    foreach ($field in 'environment', 'review', 'workload') { Assert-RequalificationField $Plan[$field] ([hashtable]) $field }
    if (!$Plan.environment.Count) { throw 'Record the expected environment.' }
    Assert-RequalificationText $Plan.review.reviewer 'reviewer'
    Assert-RequalificationText $Plan.review.rationale 'review rationale'
    Assert-RequalificationIds $Plan.requiredCiJobs 'required CI job'
    foreach ($field in 'evidence', 'suites', 'artifacts', 'changes') { Assert-RequalificationField $Plan[$field] ([array]) $field }
    $evidence = Get-RequalificationIndex $Plan.evidence 'evidence'
    $suites = Get-RequalificationIndex $Plan.suites 'suite'
    $artifacts = Get-RequalificationIndex $Plan.artifacts 'artifact'
    if (!$evidence.Count) { throw 'A plan needs at least one evidence obligation.' }

    $git = [ordered]@{
        candidateSha = $Plan.candidateSha
        candidateTree = Get-RequalificationGitTree $Repository $Plan.candidateSha
        reviewedBaseSha = $Plan.reviewedBaseSha
        reviewedBaseTree = Get-RequalificationGitTree $Repository $Plan.reviewedBaseSha
    }
    $null = Invoke-RequalificationGit $Repository @('merge-base', '--is-ancestor', $Plan.reviewedBaseSha, $Plan.candidateSha)
    if ($Plan.Contains('mergeSha')) {
        $git.mergeSha = $Plan.mergeSha
        $git.mergeTree = Get-RequalificationGitTree $Repository $Plan.mergeSha
        if ($git.mergeTree -cne $git.candidateTree) { throw 'The merge tree differs from the candidate tree. Review the new merge delta.' }
        $null = Invoke-RequalificationGit $Repository @('merge-base', '--is-ancestor', $Plan.candidateSha, $Plan.mergeSha)
    }

    $registryBytes = [IO.File]::ReadAllBytes([IO.Path]::GetFullPath($RegistryPath))
    $registryHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($registryBytes))
    $registry = [Text.Encoding]::UTF8.GetString($registryBytes).TrimStart([char]0xfeff) | ConvertFrom-Json -AsHashtable -ErrorAction Stop
    if ($registry.schemaVersion -cne 1 -or $registry.suites -isnot [hashtable] -or $registry.artifacts -isnot [hashtable]) {
        throw 'Unsupported suite registry schema.'
    }
    $requiredArtifacts = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $resolvedSuites = @{}
    foreach ($suite in $Plan.suites) {
        $definition = $registry.suites[$suite.id]
        if (!$definition) { throw "Unsupported suite '$($suite.id)'." }
        Assert-RequalificationText $definition.runner 'registered suite runner'
        Assert-RequalificationField $suite.arguments ([hashtable]) 'suite arguments'
        Assert-RequalificationField $definition.arguments ([hashtable]) 'registry arguments'
        foreach ($argument in $suite.arguments.Keys) {
            if (!$definition.arguments.Contains($argument) -or $suite.arguments[$argument] -cnotin $definition.arguments[$argument]) {
                throw "Unsupported argument '$argument' for suite '$($suite.id)'."
            }
        }
        foreach ($argument in $definition.arguments.Keys) {
            if (!$suite.arguments.Contains($argument)) { throw "Required argument '$argument' is absent for suite '$($suite.id)'." }
        }
        Assert-RequalificationIds $suite.evidenceIds 'suite evidence ID'
        if (!$suite.evidenceIds.Count) { throw "Suite '$($suite.id)' has no evidence obligation." }
        foreach ($id in $suite.evidenceIds) {
            $item = $evidence[$id]
            if ($item.suiteId -cne $suite.id -or $item.disposition -cne 'EXECUTE') { throw "Suite '$($suite.id)' references invalid execution evidence '$id'." }
        }
        Assert-RequalificationIds $suite.artifactIds 'suite artifact ID'
        Assert-RequalificationIds $definition.artifactIds 'registry artifact ID'
        if ($suite.artifactIds.Count -ne $definition.artifactIds.Count -or @($suite.artifactIds | Where-Object { $_ -cnotin $definition.artifactIds }).Count) {
            throw "Suite '$($suite.id)' artifact list differs from registry requirements."
        }
        foreach ($id in $suite.artifactIds) {
            if (!$registry.artifacts.Contains($id)) { throw "Unknown registered artifact requirement '$id'." }
            if (!$artifacts.Contains($id)) { throw "Missing required artifact '$id'." }
            $null = $requiredArtifacts.Add($id)
        }
        $resolvedSuites[$suite.id] = @{ id = $suite.id; runner = $definition.runner; arguments = $suite.arguments
            artifactIds = $suite.artifactIds; evidenceIds = $suite.evidenceIds }
    }
    foreach ($artifact in $Plan.artifacts) {
        if (!$requiredArtifacts.Contains($artifact.id)) { throw "Unexpected artifact '$($artifact.id)' outside the selected suites." }
        $definition = $registry.artifacts[$artifact.id]
        if ($artifact.role -cnotin 'candidate', 'baseline' -or $artifact.role -cne $definition.role -or
            $artifact.configuration -cne $definition.configuration) { throw "Artifact '$($artifact.id)' differs from registry role or configuration." }
        $expected = if ($artifact.role -ceq 'candidate') { $Plan.candidateSha } else { $definition.sourceSha }
        if ($expected -and $artifact.sourceSha -cne $expected) { throw "Artifact '$($artifact.id)' source SHA differs from registry requirements." }
        $null = Get-RequalificationGitTree $Repository $artifact.sourceSha
        if ($artifact.role -ceq 'baseline') {
            if ($artifact.sourceSha -ceq $Plan.candidateSha) { throw "Baseline '$($artifact.id)' duplicates the candidate source." }
            $null = Invoke-RequalificationGit $Repository @('merge-base', '--is-ancestor', $artifact.sourceSha, $Plan.candidateSha)
        }
    }

    $deltaSources = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $receiptPaths = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $receiptHashes = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $null = $deltaSources.Add($Plan.reviewedBaseSha)
    foreach ($item in $Plan.evidence) {
        Assert-RequalificationText $item.rationale "rationale for '$($item.id)'"
        Assert-RequalificationIds $item.gateIds 'gate ID'
        if (!$item.gateIds.Count) { throw "Evidence '$($item.id)' has no gate IDs." }
        if ($item.disposition -cnotin 'EXECUTE', 'REUSE_EVIDENCE', 'NOT_APPLICABLE', 'NOT_VERIFIED', 'BLOCKED') {
            throw "Unsupported disposition '$($item.disposition)' for '$($item.id)'."
        }
        if ($item.disposition -cin 'EXECUTE', 'REUSE_EVIDENCE') {
            if (!$receiptPaths.Add((Get-RequalificationEvidencePath $EvidenceRoot $item.receiptPath))) { throw 'Duplicate evidence receipt path.' }
        }
        if ($item.disposition -ceq 'EXECUTE') {
            Assert-RequalificationText $item.suiteId "execution suite ID for '$($item.id)'"
            if ($item.id -cnotin $suites[$item.suiteId].evidenceIds) { throw "No selected execution suite for '$($item.id)'." }
            if (@('status', 'result', 'receiptSha256', 'testedSha') | Where-Object { $item.Contains($_) }) {
                throw "The plan claims an existing result for candidate execution '$($item.id)'."
            }
        }
        if ($item.disposition -ceq 'REUSE_EVIDENCE') {
            if ($item.receiptSha256 -notmatch '^[0-9a-f]{64}$' -or !$receiptHashes.Add($item.receiptSha256)) { throw 'Duplicate or invalid evidence receipt hash.' }
            Assert-RequalificationField $item.environment ([hashtable]) 'original evidence environment'
            if (!$item.environment.Count -or $item.deltaFrom -cne $item.testedSha -or $item.deltaTo -cne $Plan.candidateSha) {
                throw "Missing complete tested SHA delta or environment for '$($item.id)'."
            }
            $null = Get-RequalificationGitTree $Repository $item.testedSha
            $null = $deltaSources.Add($item.testedSha)
        }
    }

    $coveredDeltas = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($delta in $Plan.changes) {
        if (!$deltaSources.Contains($delta.fromSha) -or $delta.toSha -cne $Plan.candidateSha -or !$coveredDeltas.Add($delta.fromSha)) {
            throw "Unexpected, stale or duplicate delta '$($delta.fromSha)' to '$($delta.toSha)'."
        }
        Assert-RequalificationField $delta.paths ([array]) 'reviewed changed paths'
        $unreviewed = Get-RequalificationGitDelta $Repository $delta.fromSha $delta.toSha
        foreach ($change in $delta.paths) {
            Assert-RequalificationText $change.path 'changed path'
            if (!$unreviewed.ContainsKey($change.path) -or $unreviewed[$change.path] -cne $change.status) { throw "Unexpected, duplicate or incorrect change '$($change.path)'." }
            $null = $unreviewed.Remove($change.path)
            if ($change.category -cnotin 'documentation', 'application', 'migration', 'dependency', 'toolchain', 'generated', 'build', 'harness', 'environment', 'vendor', 'ci') {
                throw "Unknown change category for '$($change.path)'."
            }
            if ($change.category -ceq 'documentation' -and $change.path -cnotmatch '^(docs/.+\.md|(?:.*/)?(?:README|AGENTS|CHANGELOG)\.md)$') {
                throw "Path '$($change.path)' cannot be classified as a documentation change."
            }
            Assert-RequalificationText $change.rationale "impact rationale for '$($change.path)'"
            Assert-RequalificationIds $change.affectedEvidenceIds 'affected evidence ID'
            foreach ($id in $change.affectedEvidenceIds) {
                $item = $evidence[$id]
                if (!$item -or $item.disposition -ceq 'NOT_APPLICABLE') { throw "Change '$($change.path)' affects unknown or excluded evidence '$id'." }
                if ($item.disposition -ceq 'REUSE_EVIDENCE' -and $item.testedSha -ceq $delta.fromSha) {
                    throw "Change '$($change.path)' affects reused evidence '$id'."
                }
            }
        }
        if ($unreviewed.Count) { throw "Delta from '$($delta.fromSha)' omits $($unreviewed.Keys -join ', ')." }
    }
    if (!$coveredDeltas.SetEquals($deltaSources)) { throw 'At least one complete reviewed-base or evidence-tested-SHA delta is missing.' }

    $reused = [Collections.Generic.List[object]]::new()
    $unmet = [Collections.Generic.List[object]]::new()
    foreach ($item in $Plan.evidence) {
        if ($item.disposition -cin 'NOT_VERIFIED', 'BLOCKED') {
            $unmet.Add(@{ evidenceId = $item.id; status = $item.disposition; reason = $item.rationale })
        }
        if ($item.disposition -cne 'REUSE_EVIDENCE') { continue }
        $reference = @{ evidenceId = $item.id; status = 'NOT_VERIFIED'; originalTestedSha = $item.testedSha
            receiptPath = $item.receiptPath; receiptSha256 = $item.receiptSha256; receiptRehashed = $false
            archivePath = $item.archivePath; archiveSha256 = $item.archiveSha256; archiveRehashed = $false
            deltaFrom = $item.deltaFrom; deltaTo = $item.deltaTo; rationale = $item.rationale }
        $reused.Add($reference)
        try {
            $original = Read-RequalificationEvidence (Get-RequalificationEvidencePath $EvidenceRoot $item.receiptPath) $item.receiptSha256
            $reference.receiptRehashed = $true
            $reference.receipt = $original
            Assert-RequalificationEvidence $original $item.id $item.testedSha $item.environment
            if ($original.status -cne 'PASS') { throw "Prior receipt does not establish a successful result for '$($item.id)'." }
            if ($original.archiveSha256 -or $item.archiveSha256 -or $item.archivePath) {
                if ($item.archiveSha256 -notmatch '^[0-9a-f]{64}$' -or $original.archiveSha256 -ne $item.archiveSha256) {
                    throw 'Original archive hash differs from the plan.'
                }
                if (!$item.archivePath) { throw 'Required archive path missing. Archive was not rehashed.' }
                $archive = Get-RequalificationEvidencePath $EvidenceRoot $item.archivePath
                if (!(Test-Path -LiteralPath $archive -PathType Leaf)) { throw 'Required archive missing. Archive was not rehashed.' }
                if ((Get-FileHash -LiteralPath $archive -ErrorAction Stop).Hash -ne $item.archiveSha256) { throw 'Archive hash mismatch.' }
                $reference.archiveRehashed = $true
            }
            $reference.status = 'REUSE_EVIDENCE'
        } catch {
            $reference.inspectionLimitation = $_.Exception.Message
            $unmet.Add(@{ evidenceId = $item.id; status = 'NOT_VERIFIED'; reason = $reference.inspectionLimitation })
        }
    }
    return @{ git = $git; suites = $resolvedSuites; artifacts = $artifacts; executionEligible = !$unmet.Count
        registrySha256 = $registryHash; reusedEvidence = $reused.ToArray(); unmetRequirements = $unmet.ToArray() }
}

function Get-RequalificationCiStatus([hashtable]$Plan, [object[]]$CiResults) {
    $jobs = [Collections.Generic.List[object]]::new()
    foreach ($name in $Plan.requiredCiJobs) {
        $observations = @($CiResults | Where-Object job -CEQ $name)
        if ($observations.Count -gt 1) { throw "Duplicate hosted CI results for '$name'." }
        $observed = $observations | Select-Object -First 1
        if ($observed -and ($observed.testedSha -cne $Plan.candidateSha -or $observed.runUrl -notmatch '^https://[^\s]+$' -or
            $observed.status -cnotin 'PASS', 'FAIL', 'PENDING', 'SKIPPED', 'CANCELLED')) {
            throw "Invalid hosted CI observation for '$name'."
        }
        if (!$observed) { $observed = @{ job = $name; status = 'NOT_VERIFIED' } }
        $jobs.Add($observed)
    }
    if (@($CiResults | Where-Object { $_.job -cnotin $Plan.requiredCiJobs }).Count) { throw 'Unexpected hosted CI job.' }
    $status = if ($jobs.Count -and !@($jobs | Where-Object status -CNE 'PASS').Count) { 'PASS' } else { 'NOT_VERIFIED' }
    return @{ scope = 'DECLARED_PLAN_JOBS'; status = $status; jobs = $jobs.ToArray() }
}

function Convert-RequalificationTimestamp($Value, [string]$Field) {
    if ($Value -is [datetimeoffset]) { return $Value }
    if ($Value -is [datetime] -and $Value.Kind -ne [DateTimeKind]::Unspecified) { return [datetimeoffset]$Value }
    $parsed = [datetimeoffset]::MinValue
    if ($Value -is [string] -and $Value -match 'T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:\d{2})$' -and
        [datetimeoffset]::TryParse($Value, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$parsed)) {
        return $parsed
    }
    throw "Missing or invalid execution timestamp '$Field'."
}

function Assert-RequalificationExecution($Execution, [hashtable]$Suite, [hashtable]$Artifacts, [string]$EvidenceRoot,
    [Collections.Generic.HashSet[string]]$UsedLogHashes) {
    Assert-RequalificationField $Execution ([hashtable]) 'execution metadata'
    if (!(Test-RequalificationValue $Suite.arguments $Execution.arguments)) { throw 'Execution arguments differ from the reviewed suite.' }
    $expectedArtifacts = @{}
    foreach ($id in $Suite.artifactIds) { $expectedArtifacts[$id] = $Artifacts[$id].sourceSha }
    if (!(Test-RequalificationValue $expectedArtifacts $Execution.artifacts)) { throw 'Execution artifact source SHAs differ from the reviewed suite.' }
    Assert-RequalificationField $Execution.commands ([array]) 'execution commands'
    if (!$Execution.commands.Count) { throw 'Execution commands are missing.' }
    foreach ($command in $Execution.commands) { Assert-RequalificationText $command 'execution command' }
    $start = Convert-RequalificationTimestamp $Execution.startedUtc 'startedUtc'
    $end = Convert-RequalificationTimestamp $Execution.endedUtc 'endedUtc'
    if ($end -lt $start) { throw 'Execution end time predates start time.' }

    Assert-RequalificationField $Execution.logs ([array]) 'execution logs'
    if (!$Execution.logs.Count) { throw 'Execution logs are missing.' }
    $verified = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($log in $Execution.logs) {
        Assert-RequalificationField $log ([hashtable]) 'execution log reference'
        $path = Get-RequalificationEvidencePath $EvidenceRoot $log.path
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Execution log missing at '$path'." }
        if ($log.sha256 -notmatch '^[0-9a-f]{64}$' -or (Get-FileHash -LiteralPath $path -ErrorAction Stop).Hash -ne $log.sha256) {
            throw "Execution log hash mismatch at '$path'."
        }
        if ($UsedLogHashes.Contains($log.sha256) -or !$verified.Add($log.sha256)) { throw "Duplicate raw execution evidence at '$path'." }
    }
    $UsedLogHashes.UnionWith($verified)
}

function Write-RequalificationReceipt {
    param(
        [hashtable]$Plan, [object[]]$Results, [string]$ReportDirectory,
        [string]$Repository = (Join-Path $PSScriptRoot '../..'),
        [string]$RegistryPath = (Join-Path $Repository 'tests/qualification/suite-registry.json'),
        [string]$EvidenceRoot = $Repository, [object[]]$CiResults = @(), [switch]$ValidateOnly
    )

    if ($ValidateOnly -and ($Results.Count -or $CiResults.Count)) { throw 'Validate-only mode cannot record execution or hosted CI results.' }
    $EvidenceRoot = [IO.Path]::GetFullPath($EvidenceRoot)
    $resolved = Assert-RequalificationPlan $Plan $Repository $RegistryPath -EvidenceRoot $EvidenceRoot
    $resultsById = @{}
    foreach ($result in $Results) {
        Assert-RequalificationText $result.evidenceId 'execution evidence ID'
        if ($resultsById.Contains($result.evidenceId) -or $result.evidenceId -cnotin @($Plan.evidence | Where-Object disposition -CEQ 'EXECUTE').id) {
            throw "Unexpected or duplicate execution result '$($result.evidenceId)'."
        }
        $resultsById[$result.evidenceId] = $result
    }
    $usedHashes = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $usedLogHashes = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($item in $resolved.reusedEvidence) { $null = $usedHashes.Add($item.receiptSha256) }
    $executed = [Collections.Generic.List[object]]::new()
    $unmet = [Collections.Generic.List[object]]::new()
    foreach ($entry in $resolved.unmetRequirements) { $unmet.Add($entry) }
    foreach ($item in ($Plan.evidence | Where-Object disposition -CEQ 'EXECUTE')) {
        $result = $resultsById[$item.id]
        try {
            if (!$result) { throw 'Required execution receipt was not supplied.' }
            if (!$usedHashes.Add($result.receiptSha256)) { throw 'Duplicate execution receipt hash.' }
            $actual = Read-RequalificationEvidence (Get-RequalificationEvidencePath $EvidenceRoot $item.receiptPath) $result.receiptSha256
            Assert-RequalificationEvidence $actual $item.id $Plan.candidateSha $Plan.environment
            if ($actual.suiteId -cne $item.suiteId) { throw 'Execution suite identity mismatch.' }
            Assert-RequalificationExecution $actual.execution $resolved.suites[$item.suiteId] $resolved.artifacts $EvidenceRoot $usedLogHashes
            $executed.Add(@{ evidenceId = $item.id; receiptPath = $item.receiptPath; receiptSha256 = $result.receiptSha256; receipt = $actual })
            if ($actual.status -cne 'PASS') { $unmet.Add(@{ evidenceId = $item.id; status = $actual.status; reason = 'Required execution did not pass.' }) }
        } catch {
            $unmet.Add(@{ evidenceId = $item.id; status = 'NOT_VERIFIED'; reason = $_.Exception.Message })
        }
    }

    $planJson = ConvertTo-Json -InputObject $Plan -Depth 60 -Compress
    $planSha256 = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($planJson)))
    $ci = Get-RequalificationCiStatus $Plan $CiResults
    $passed = @($executed | Where-Object { $_.receipt.status -ceq 'PASS' }).Count
    $localStatus = 'NOT_VERIFIED'
    if (!$ValidateOnly) {
        if (@($unmet | Where-Object { $_.status -cin 'FAIL', 'FAILED', 'SKIPPED', 'CANCELLED' }).Count) { $localStatus = 'FAIL' }
        elseif (@($unmet | Where-Object status -CEQ 'BLOCKED').Count) { $localStatus = 'BLOCKED' }
        elseif (!$unmet.Count -and ($executed.Count -or $resolved.reusedEvidence.Count)) { $localStatus = 'PASS' }
    }
    $receipt = [ordered]@{
        schemaVersion = 1; increment = $Plan.increment; candidateSha = $Plan.candidateSha; git = $resolved.git
        planSha256 = $planSha256; planHashFormat = 'utf8-embedded-plan-json'; planJson = $planJson
        registrySha256 = $resolved.registrySha256; environment = $Plan.environment
        runnerSha256 = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot '../../tests/qualification/Invoke-Requalification.ps1') -ErrorAction Stop).Hash
        validatorSha256 = (Get-FileHash -LiteralPath $PSCommandPath -ErrorAction Stop).Hash
        localStatus = $localStatus; requiredCi = $ci; executionEligible = $resolved.executionEligible
        validatedOnly = [bool]$ValidateOnly; suites = $resolved.suites; artifacts = $resolved.artifacts
        executionSummary = @{ total = $executed.Count; passed = $passed; other = $executed.Count - $passed }
        executed = $executed.ToArray(); reusedEvidence = $resolved.reusedEvidence
        unmetRequirements = $unmet.ToArray(); exclusions = @($Plan.evidence | Where-Object disposition -CEQ 'NOT_APPLICABLE')
        limitations = @('Local evidence status is independent of hosted CI, independent review and Owner acceptance.')
    }
    if ($ValidateOnly) {
        $receipt.limitations += 'No candidate execution receipts were supplied. Plan validation does not execute a suite.'
    }
    $report = [IO.Path]::GetFullPath($ReportDirectory)
    $null = [IO.Directory]::CreateDirectory($report)
    $destination = Join-Path $report 'requalification.json'
    $stream = [IO.File]::Open($destination, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $receipt -Depth 65) + "`n")
        $stream.Write($bytes, 0, $bytes.Length)
    } finally { $stream.Dispose() }
    $receipt
}
