#Requires -Version 7.0

. (Join-Path $PSScriptRoot 'BuildProfiles.ps1')

function Assert-RequalificationProfileFields([hashtable]$Plan) {
    if ($Plan.schemaVersion -cnotin 1, 2) { throw 'Unsupported requalification plan schema.' }
    foreach ($artifact in $Plan.artifacts) {
        if ($artifact -isnot [hashtable]) { throw 'Invalid requalification artifact.' }
        if ($Plan.schemaVersion -eq 1 -and 'buildProfile' -in $artifact.Keys) {
            throw 'A v1 plan cannot declare buildProfile.'
        }
        if ($Plan.schemaVersion -eq 2) {
            if (@($artifact.Keys | Where-Object { $_ -cnotin 'id', 'role', 'sourceSha', 'configuration', 'buildProfile' }).Count) {
                throw 'Unsupported v2 artifact field.'
            }
            Assert-RequalificationText $artifact.buildProfile 'v2 artifact buildProfile'
            $null = Get-WhmsBuildProfile $artifact.buildProfile
        }
    }
}

function Read-RequalificationPlan([string]$Path) {
    $document = Get-Content -LiteralPath $Path -Raw -ErrorAction Stop | ConvertFrom-Json -AsHashtable -ErrorAction Stop
    if ($document -isnot [hashtable]) { throw "Unsupported requalification plan schema in '$Path'." }
    Assert-RequalificationProfileFields $document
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

function Get-RequalificationGitDelta([string]$Repository, [string]$From, [string]$To, [switch]$IncludeIdentity) {
    $null = Get-RequalificationGitTree $Repository $From
    $null = Get-RequalificationGitTree $Repository $To
    $raw = (Invoke-RequalificationGit $Repository @('diff', '--no-ext-diff', '--raw', '--abbrev=40', '--no-renames', '-z', $From, $To, '--')) -join "`n"
    $paths = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    if ($raw.Length) {
        $entries = $raw.Split([char]0)
        if ($entries[-1] -cne '' -or $entries.Count % 2 -ne 1) { throw 'Git change output is incomplete.' }
        for ($index = 0; $index -lt $entries.Count - 1; $index += 2) {
            $identity = $entries[$index]
            if ($identity -cnotmatch '^:[0-7]{6} [0-7]{6} [0-9a-f]{40} [0-9a-f]{40} ([ADMT])$') {
                throw "Unexpected Git change identity '$identity'."
            }
            $status = $Matches[1]
            $value = if ($IncludeIdentity) { @{ identity = $identity; status = $status } } else { $status }
            $paths.Add($entries[$index + 1], $value)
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
    if ($Receipt.schemaVersion -cnotin 1, 2 -or $Receipt.evidenceId -cne $Id -or $Receipt.testedSha -cne $Sha -or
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

function Assert-RequalificationSuiteArguments([hashtable]$Definition, $Arguments, [string]$SuiteId) {
    Assert-RequalificationField $Arguments ([hashtable]) 'suite arguments'
    Assert-RequalificationField $Definition.arguments ([hashtable]) 'registry arguments'
    foreach ($argument in $Arguments.Keys) {
        if (!$Definition.arguments.Contains($argument) -or $Arguments[$argument] -cnotin $Definition.arguments[$argument]) {
            throw "Unsupported argument '$argument' for suite '$SuiteId'."
        }
    }
    foreach ($argument in $Definition.arguments.Keys) {
        if (!$Arguments.Contains($argument)) { throw "Required argument '$argument' is absent for suite '$SuiteId'." }
    }
}

function Get-RequalificationOriginalInputs($Item, [hashtable]$Registry, [string]$Repository) {
    Assert-RequalificationText $Item.suiteId 'original suite ID'
    $definition = $Registry.suites[$Item.suiteId]
    if (!$definition) { throw "No registered original suite for '$($Item.id)'." }
    $inputs = $Item.originalExecution
    Assert-RequalificationField $inputs ([hashtable]) 'reviewed original execution inputs'
    Assert-RequalificationSuiteArguments $definition $inputs.arguments $Item.suiteId
    Assert-RequalificationField $inputs.artifacts ([hashtable]) 'reviewed original artifact source SHAs'
    if ($inputs.artifacts.Count -ne $definition.artifactIds.Count) {
        throw 'Original artifact source IDs differ from the suite requirements.'
    }
    foreach ($id in $definition.artifactIds) {
        $artifact = $Registry.artifacts[$id]
        $sha = $inputs.artifacts[$id]
        $expected = if ($artifact.role -ceq 'candidate') { $Item.testedSha } else { $artifact.sourceSha }
        if (!$artifact -or !$sha -or ($expected -and $sha -cne $expected)) {
            throw "Original artifact source for '$id' differs from suite requirements."
        }
        $null = Get-RequalificationGitTree $Repository $sha
    }
    return $inputs
}

function Get-RequalificationC06CandidateId([string[]]$ArtifactIds, [hashtable]$Artifacts) {
    $candidates = @($ArtifactIds | Where-Object { $Artifacts[$_].role -ceq 'candidate' })
    if ($candidates.Count -ne 1) { throw 'DEV03-C06 requires exactly one candidate artifact for its evidence suite.' }
    $candidates[0]
}

function Assert-RequalificationPlan {
    param([hashtable]$Plan, [string]$Repository, [string]$RegistryPath, [string]$EvidenceRoot = $Repository,
        [string]$ExecutionEvidenceRoot = $EvidenceRoot)

    $EvidenceRoot = [IO.Path]::GetFullPath($EvidenceRoot)
    Assert-RequalificationProfileFields $Plan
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
        Assert-RequalificationSuiteArguments $definition $suite.arguments $suite.id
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
            artifactIds = $suite.artifactIds; evidenceIds = $suite.evidenceIds
            publishManifestIds = @($definition.publishManifestIds ?? @()); comparisonWorkload = $definition.comparisonWorkload }
    }
    foreach ($artifact in $Plan.artifacts) {
        if (!$requiredArtifacts.Contains($artifact.id)) { throw "Unexpected artifact '$($artifact.id)' outside the selected suites." }
        $definition = $registry.artifacts[$artifact.id]
        if ($artifact.role -cnotin 'candidate', 'baseline' -or $artifact.role -cne $definition.role -or
            $artifact.configuration -cne $definition.configuration) { throw "Artifact '$($artifact.id)' differs from registry role or configuration." }
        $expected = if ($artifact.role -ceq 'candidate') { $Plan.candidateSha } else { $definition.sourceSha }
        if ($expected -and $artifact.sourceSha -cne $expected) { throw "Artifact '$($artifact.id)' source SHA differs from registry requirements." }
        $null = Get-RequalificationGitTree $Repository $artifact.sourceSha
        if ($Plan.schemaVersion -eq 2) {
            $profile = Get-WhmsBuildProfile $artifact.buildProfile
            $null = Get-WhmsProfileLockIdentity $Repository $artifact.sourceSha $profile
        }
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
            if ('DEV03-C06' -in $item.gateIds -and $Plan.schemaVersion -ne 2) {
                throw 'DEV03-C06 requires a v2 plan.'
            }
            $receiptRoot = if ($item.disposition -ceq 'EXECUTE') { $ExecutionEvidenceRoot } else { $EvidenceRoot }
            if (!$receiptPaths.Add((Get-RequalificationEvidencePath $receiptRoot $item.receiptPath))) { throw 'Duplicate evidence receipt path.' }
        }
        if ($item.disposition -ceq 'EXECUTE') {
            Assert-RequalificationText $item.suiteId "execution suite ID for '$($item.id)'"
            if ($item.id -cnotin $suites[$item.suiteId].evidenceIds) { throw "No selected execution suite for '$($item.id)'." }
            if (@('status', 'result', 'receiptSha256', 'testedSha') | Where-Object { $item.Contains($_) }) {
                throw "The plan claims an existing result for candidate execution '$($item.id)'."
            }
            if ('DEV03-C06' -in $item.gateIds) {
                $candidateId = Get-RequalificationC06CandidateId $suites[$item.suiteId].artifactIds $artifacts
                if ($artifacts[$candidateId].buildProfile -cne 'LaptopWinX64') {
                    throw 'DEV03-C06 requires LaptopWinX64 on the selected candidate artifact.'
                }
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

    $applicableIds = @($Plan.evidence | Where-Object disposition -CNE 'NOT_APPLICABLE' | ForEach-Object id)
    $reviewedChanges = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    $coveredDeltas = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($delta in $Plan.changes) {
        if (!$deltaSources.Contains($delta.fromSha) -or $delta.toSha -cne $Plan.candidateSha -or !$coveredDeltas.Add($delta.fromSha)) {
            throw "Unexpected, stale or duplicate delta '$($delta.fromSha)' to '$($delta.toSha)'."
        }
        Assert-RequalificationField $delta.paths ([array]) 'reviewed changed paths'
        $unreviewed = Get-RequalificationGitDelta $Repository $delta.fromSha $delta.toSha -IncludeIdentity
        foreach ($change in $delta.paths) {
            Assert-RequalificationText $change.path 'changed path'
            $gitChange = if ($unreviewed.ContainsKey($change.path)) { $unreviewed[$change.path] }
            if (!$gitChange -or $gitChange.status -cne $change.status) { throw "Unexpected, duplicate or incorrect change '$($change.path)'." }
            $null = $unreviewed.Remove($change.path)
            if ($change.category -cnotin 'documentation', 'application', 'migration', 'dependency', 'toolchain', 'generated', 'build', 'harness', 'environment', 'vendor', 'ci') {
                throw "Unknown change category for '$($change.path)'."
            }
            if ($change.category -ceq 'documentation' -and $change.path -cnotmatch '^(docs/.+\.md|(?:.*/)?(?:README|AGENTS|CHANGELOG)\.md)$') {
                throw "Path '$($change.path)' cannot be classified as a documentation change."
            }
            Assert-RequalificationText $change.rationale "impact rationale for '$($change.path)'"
            Assert-RequalificationIds $change.affectedEvidenceIds 'affected evidence ID'
            Assert-RequalificationIds $change.unaffectedEvidenceIds 'unaffected evidence ID'
            $declaredIds = $change.affectedEvidenceIds + $change.unaffectedEvidenceIds
            if ($declaredIds.Count -ne $applicableIds.Count -or @($applicableIds | Where-Object { $_ -cnotin $declaredIds }).Count) {
                throw "Incomplete or overlapping impact dispositions for '$($change.path)'."
            }
            if (!$reviewedChanges.ContainsKey($change.path)) {
                $reviewedChanges[$change.path] = [Collections.Generic.List[object]]::new()
            }
            foreach ($previous in $reviewedChanges[$change.path]) {
                $sameDisposition = $change.category -ceq $previous.change.category -and
                    $change.affectedEvidenceIds.Count -eq $previous.change.affectedEvidenceIds.Count -and
                    !@($change.affectedEvidenceIds | Where-Object { $_ -cnotin $previous.change.affectedEvidenceIds }).Count
                if ($sameDisposition) { continue }
                if ($gitChange.identity -ceq $previous.identity) {
                    throw "Inconsistent impact dispositions for identical Git change '$($change.path)' from '$($previous.fromSha)' and '$($delta.fromSha)'."
                }
                Assert-RequalificationText $previous.change.overlapRationale "reviewed overlap rationale for '$($change.path)' from '$($previous.fromSha)'"
                Assert-RequalificationText $change.overlapRationale "reviewed overlap rationale for '$($change.path)' from '$($delta.fromSha)'"
            }
            $reviewedChanges[$change.path].Add(@{ identity = $gitChange.identity; change = $change; fromSha = $delta.fromSha })
        }
        if ($unreviewed.Count) { throw "Delta from '$($delta.fromSha)' omits $($unreviewed.Keys -join ', ')." }
    }
    if (!$coveredDeltas.SetEquals($deltaSources)) { throw 'At least one complete reviewed-base or evidence-tested-SHA delta is missing.' }

    foreach ($delta in $Plan.changes) {
        foreach ($change in $delta.paths) {
            foreach ($id in $change.affectedEvidenceIds) {
                $item = $evidence[$id]
                if ($item.disposition -ceq 'REUSE_EVIDENCE' -and $item.testedSha -ceq $delta.fromSha) {
                    throw "Change '$($change.path)' affects reused evidence '$id'."
                }
            }
        }
    }

    $acceptedExecutions = [Collections.Generic.List[object]]::new()
    $reused = [Collections.Generic.List[object]]::new()
    $unmet = [Collections.Generic.List[object]]::new()
    foreach ($item in $Plan.evidence) {
        if ($item.disposition -cin 'NOT_VERIFIED', 'BLOCKED') {
            $unmet.Add(@{ evidenceId = $item.id; status = $item.disposition; reason = $item.rationale })
        }
        if ($item.disposition -cne 'REUSE_EVIDENCE') { continue }
        $reference = @{ evidenceId = $item.id; status = 'NOT_VERIFIED'; originalTestedSha = $item.testedSha
            receiptPath = $item.receiptPath; receiptSha256 = $item.receiptSha256; receiptRehashed = $false
            originalEvidenceRoot = $item.originalEvidenceRoot; rawEvidenceRehashed = $false
            publishManifests = @(); publishedPayloadRehashed = $false; observationAssessments = @()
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
            if (!$item.suiteId -or $original.suiteId -cne $item.suiteId) { throw 'Original suite identity mismatch.' }
            $inputs = Get-RequalificationOriginalInputs $item $registry $Repository
            $profiles = @{}
            foreach ($id in $inputs.artifacts.Keys) {
                $name = if ($original.schemaVersion -eq 1) { 'Default' } else { $original.execution.artifactBuildProfiles[$id] }
                $profiles[$id] = (Get-WhmsBuildProfile $name).name
            }
            Assert-RequalificationExecutionProfiles $original.execution $original.schemaVersion $profiles
            $manifestIds = @($registry.suites[$item.suiteId].publishManifestIds ?? @())
            if ('DEV03-C06' -in $item.gateIds) {
                $candidateId = Get-RequalificationC06CandidateId $inputs.artifacts.Keys $registry.artifacts
                if ($original.schemaVersion -ne 2 -or $profiles[$candidateId] -cne 'LaptopWinX64') {
                    throw 'DEV03-C06 requires v2 evidence with LaptopWinX64 on the original candidate artifact.'
                }
                if ($candidateId -cnotin $manifestIds) { $manifestIds += $candidateId }
            } elseif ($Plan.increment -ceq 'WHMS-DEV-03C' -and $item.gateIds -cmatch '^DEV03-C0[1-9]$' -and
                'LaptopWinX64' -cnotin $profiles.Values) {
                throw 'Legacy Default evidence cannot satisfy DEV-03C profile obligations.'
            }
            $reference.artifactBuildProfiles = $profiles
            $originalRoot = if ($item.Contains('originalEvidenceRoot')) {
                Get-RequalificationEvidencePath $EvidenceRoot $item.originalEvidenceRoot
            } else { $EvidenceRoot }
            $verified = Assert-RequalificationExecution $original.execution $inputs.arguments $inputs.artifacts $originalRoot $item.rawEvidenceCoverage
            $reference.rawEvidenceRehashed = $true
            $reference.publishManifests = @(Assert-RequalificationPublishManifests $item.publishManifests $manifestIds $inputs.artifacts $verified.logs $originalRoot $profiles $original.schemaVersion $Repository)
            $comparison = $registry.suites[$item.suiteId].comparisonWorkload
            $reference.observationAssessments = @(Assert-RequalificationWorkloadMeasurements $Plan.workload $original $comparison $verified.logs $reference.publishManifests $EvidenceRoot)
            Add-RequalificationEvidenceCoverage $item.id $verified $acceptedExecutions
            $reference.status = 'REUSE_EVIDENCE'
        } catch {
            $reference.inspectionLimitation = $_.Exception.Message
            $unmet.Add(@{ evidenceId = $item.id; status = 'NOT_VERIFIED'; reason = $reference.inspectionLimitation })
        }
    }
    return @{ git = $git; suites = $resolvedSuites; artifacts = $artifacts; executionEligible = !$unmet.Count
        registrySha256 = $registryHash; acceptedExecutions = $acceptedExecutions; reusedEvidence = $reused.ToArray(); unmetRequirements = $unmet.ToArray() }
}

function Assert-RequalificationExecutionProfiles($Execution, [int]$SchemaVersion, [hashtable]$Expected) {
    if ($SchemaVersion -eq 1) {
        if ($Execution -is [System.Collections.IDictionary] -and $Execution.Contains('artifactBuildProfiles')) {
            throw 'A legacy execution receipt cannot declare artifact build profiles.'
        }
        return
    }
    if ($Execution.artifactBuildProfiles -isnot [hashtable] -or
        !(Test-RequalificationValue $Expected $Execution.artifactBuildProfiles)) {
        throw 'The execution artifact build profiles differ from the reviewed profiles.'
    }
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

function Test-RequalificationIndependentCoverage($Left, $Right) {
    return ($Left -and $Right -and !@($Left.assertionIds | Where-Object { $_ -in $Right.assertionIds }).Count)
}

function Assert-RequalificationExecution($Execution, [hashtable]$Arguments, [hashtable]$Artifacts, [string]$EvidenceRoot, $Coverage) {
    Assert-RequalificationField $Execution ([hashtable]) 'execution metadata'
    if (!(Test-RequalificationValue $Arguments $Execution.arguments)) { throw 'Execution arguments differ from the reviewed suite.' }
    if (!(Test-RequalificationValue $Artifacts $Execution.artifacts)) { throw 'Execution artifact source SHAs differ from the reviewed suite.' }
    Assert-RequalificationField $Execution.commands ([array]) 'execution commands'
    if (!$Execution.commands.Count) { throw 'Execution commands are missing.' }
    foreach ($command in $Execution.commands) { Assert-RequalificationText $command 'execution command' }
    $start = Convert-RequalificationTimestamp $Execution.startedUtc 'startedUtc'
    $end = Convert-RequalificationTimestamp $Execution.endedUtc 'endedUtc'
    if ($end -lt $start) { throw 'Execution end time predates start time.' }

    Assert-RequalificationField $Execution.logs ([array]) 'execution logs'
    if (!$Execution.logs.Count) { throw 'Execution logs are missing.' }
    if ($null -ne $Coverage) { Assert-RequalificationField $Coverage ([hashtable]) 'raw evidence coverage map' }
    $pathComparer = if ($IsWindows) { [StringComparer]::OrdinalIgnoreCase } else { [StringComparer]::Ordinal }
    $paths = [Collections.Generic.HashSet[string]]::new($pathComparer)
    $coverageKeys = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $logsByHash = @{}
    $logs = @(foreach ($log in $Execution.logs) {
        Assert-RequalificationField $log ([hashtable]) 'execution log reference'
        $path = Get-RequalificationEvidencePath $EvidenceRoot $log.path
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Execution log missing at '$path'." }
        if ($log.sha256 -notmatch '^[0-9a-f]{64}$' -or (Get-FileHash -LiteralPath $path -ErrorAction Stop).Hash -ne $log.sha256) {
            throw "Execution log hash mismatch at '$path'."
        }
        if (!$paths.Add($path)) { throw "Duplicate raw execution evidence at '$path'." }
        $mapping = $null
        if ($Coverage -and $Coverage.Contains($log.path)) {
            $mapping = $Coverage[$log.path]
            Assert-RequalificationField $mapping ([hashtable]) 'raw evidence log coverage'
            Assert-RequalificationIds $mapping.assertionIds 'raw evidence assertion ID'
            Assert-RequalificationText $mapping.rationale 'raw evidence coverage rationale'
            $null = $coverageKeys.Add($log.path)
        }
        foreach ($prior in $logsByHash[$log.sha256]) {
            if (!(Test-RequalificationIndependentCoverage $prior.coverage $mapping)) { throw "Duplicate raw execution evidence at '$path'." }
        }
        $verified = @{ path = $path; sha256 = $log.sha256; coverage = $mapping }
        $logsByHash[$log.sha256] = @($logsByHash[$log.sha256] ?? @()) + $verified
        $verified
    })
    if ($Coverage.Count -ne $coverageKeys.Count) { throw 'Raw evidence coverage references an unknown log.' }
    if (!@($logs | Where-Object { !$_.coverage -or $_.coverage.assertionIds.Count }).Count) { throw 'No raw assertion evidence was supplied.' }
    return @{ startedUtc = $start; endedUtc = $end; commands = $Execution.commands; logs = $logs }
}

function Add-RequalificationEvidenceCoverage([string]$Id, [hashtable]$Execution, [Collections.Generic.List[object]]$Accepted) {
    $pathComparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    foreach ($prior in $Accepted) {
        $sameInterval = $Execution.startedUtc -eq $prior.startedUtc -and $Execution.endedUtc -eq $prior.endedUtc
        $separateIntervals = !$sameInterval -and ($Execution.startedUtc -ge $prior.endedUtc -or $prior.startedUtc -ge $Execution.endedUtc)
        $reviewedSharedProof = $false
        foreach ($log in $Execution.logs) {
            foreach ($priorLog in $prior.logs) {
                if (!$log.path.Equals($priorLog.path, $pathComparison) -and ($separateIntervals -or $log.sha256 -ne $priorLog.sha256)) {
                    continue
                }
                if (!(Test-RequalificationIndependentCoverage $log.coverage $priorLog.coverage)) {
                    throw "Duplicate raw execution evidence for '$Id' and '$($prior.id)' at '$($log.path)'."
                }
                $reviewedSharedProof = $true
            }
        }
        if ($sameInterval -and (Test-RequalificationValue $Execution.commands $prior.commands) -and !$reviewedSharedProof) {
            throw "Duplicate logical execution for '$Id' and '$($prior.id)'."
        }
    }
    $Execution.id = $Id
    $Accepted.Add($Execution)
}

function Assert-RequalificationPublishManifests($Manifests, [string[]]$RequiredIds, [hashtable]$Artifacts, [array]$Logs,
    [string]$EvidenceRoot, [hashtable]$Profiles, [int]$ExecutionSchema, [string]$Repository) {
    if ($null -eq $Manifests -and !$RequiredIds.Count) { return }
    Assert-RequalificationField $Manifests ([hashtable]) 'publish manifest references'
    foreach ($id in $RequiredIds) {
        if (!$Manifests.Contains($id)) { throw "Required publish manifest for '$id' is missing." }
    }
    foreach ($id in $Manifests.Keys) {
        if (!$Artifacts.Contains($id)) { throw "Unexpected publish manifest artifact '$id'." }
        $reference = $Manifests[$id]
        $path = Get-RequalificationEvidencePath $EvidenceRoot $reference.path
        if (!@($Logs | Where-Object { $_.path -ceq $path -and $_.sha256 -eq $reference.sha256 }).Count) {
            throw "Publish manifest '$id' is not bound to the original raw evidence."
        }
        $manifest = Read-RequalificationEvidence $path $reference.sha256
        if ($manifest.schemaVersion -cnotin 1, 2, 3 -or $manifest.head -cne $Artifacts[$id] -or
            $manifest.files -isnot [array] -or !$manifest.files.Count) {
            throw "Publish manifest '$id' has incorrect artifact source or inventory."
        }
        $profileName = 'Default'
        if ($manifest.schemaVersion -ge 2) {
            . (Join-Path $PSScriptRoot 'QualificationProvenance.ps1')
            . (Join-Path $PSScriptRoot 'ToolchainPins.ps1')
            Assert-QualificationBuildContext $manifest.buildContext
            Assert-QualificationBuildObservation $manifest.buildContext
            if ($manifest.buildContext.inputs.sourceSha -cne $manifest.head -or
                ($reference.buildKey -and $manifest.buildContext.key -cne $reference.buildKey) -or
                $manifest.buildContext.schemaVersion -ne ($manifest.schemaVersion - 1)) {
                throw "Publish manifest '$id' has incorrect effective build context."
            }
            if ($manifest.schemaVersion -eq 3) {
                Assert-QualificationPublishProfile $manifest.buildContext
                $profileName = $manifest.buildContext.inputs.buildProfile.name
                $committedLock = Get-WhmsProfileLockIdentity $Repository $manifest.head (Get-WhmsBuildProfile $profileName)
                if ($committedLock.sha256 -cne $manifest.buildContext.inputs.profileLock.sha256) {
                    throw "Publish manifest '$id' does not match the committed profile lock."
                }
            }
        } elseif ($reference.buildKey) { throw "Legacy publish manifest '$id' lacks effective build context." }
        if (($ExecutionSchema -eq 2 -and $manifest.schemaVersion -ne 3) -or
            ($Profiles -and $Profiles[$id] -cne $profileName)) {
            throw "Publish manifest '$id' does not prove the required build profile."
        }
        $files = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        foreach ($file in $manifest.files) {
            if ($file.path -isnot [string] -or $file.path -match '^\s*$|^[\\/]|:|(^|[\\/])\.{1,2}([\\/]|$)' -or
                $file.sha256 -notmatch '^[0-9a-f]{64}$' -or !$files.Add($file.path.Replace('\', '/'))) {
                throw "Publish manifest '$id' has an invalid or duplicate file entry."
            }
        }
        @{ artifactId = $id; path = $reference.path; sha256 = $reference.sha256; sourceSha = $manifest.head; files = $files.Count
            schemaVersion = $manifest.schemaVersion; buildKey = $manifest.buildContext.key; buildProfile = $profileName
            manifestRehashed = $true; publishedPayloadRehashed = $false }
    }
}

function Get-RequalificationExternalCacheContext([hashtable]$Report) {
    Assert-RequalificationField $Report.externalCaches ([hashtable]) 'comparison external caches'
    $external = $Report.externalCaches.Clone()
    $scratch = @($Report.storageBeforeCleanup.categories | Where-Object name -CEQ 'scratch')
    if ($scratch.Count -eq 1 -and $scratch[0].path -is [string]) {
        $ownedNuGetTemp = $scratch[0].path.Replace('\', '/').TrimEnd('/') + '/NuGetScratch'
        $external.nuget = @(foreach ($location in $external.nuget) {
            if ($location -match '^temp: (.+)$' -and $Matches[1].Replace('\', '/').TrimEnd('/') -eq $ownedNuGetTemp) {
                'temp: <observation scratch>/NuGetScratch'
            } else { $location }
        })
    }
    return $external
}

function Assert-RequalificationWorkloadMeasurements($Workload, [hashtable]$Receipt, [string]$Comparison,
    [array]$Logs, [array]$Manifests, [string]$EvidenceRoot) {
    if (!$Comparison) { return }
    . (Join-Path $PSScriptRoot 'QualificationMetrics.ps1')
    $references = if ($Workload.baselineMeasurements) { ,$Workload.baselineMeasurements[$Receipt.testedSha] }
    Assert-RequalificationField $references ([array]) 'recorded comparison measurements'
    if ($references.Count -ne 4) { throw 'Comparison requires one Cold and three Warm measurements.' }
    $paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $hashes = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $previousEnd = $null
    $identity = $null
    $environment = $null
    $externalCaches = $null
    for ($index = 0; $index -lt $references.Count; $index++) {
        $reference = $references[$index]
        $path = Get-RequalificationEvidencePath $EvidenceRoot $reference.path
        $report = Read-RequalificationEvidence $path $reference.sha256
        if (!$paths.Add($path) -or !$hashes.Add($reference.sha256)) { throw 'Duplicate comparison measurement.' }
        $cold = $index -eq 0
        $condition = if ($cold) { 'Cold' } else { 'Warm' }
        $preparations = if ($cold) { 2 } else { 0 }
        if ($report.schemaVersion -cne 1 -or $report.condition -cne $condition -or
            $report.identity.candidateSha -cne $Receipt.testedSha -or $report.preparedArtifacts -ne $preparations) {
            throw "Incorrect comparison protocol or original source identity at '$path'."
        }
        $assessment = Get-QualificationBaselineAssessment $report
        if ($assessment.baselineStatus -cne 'ELIGIBLE') {
            throw "Mandatory comparison measurement '$path' is NOT_VERIFIED. Functional $($assessment.functionalStatus), cleanup $($assessment.cleanupStatus). $($assessment.measurementIssues -join ' ')"
        }
        $cacheContext = Get-RequalificationExternalCacheContext $report
        if ($cold) {
            $identity = $report.identity
            $environment = $report.environment
            $externalCaches = $cacheContext
            $recordedToolchain = @{
                dotnetSdk = $environment.sdk; dotnetRuntime = $environment.pins.runtime; aspNetCoreRuntime = $environment.pins.runtime
                os = $environment.os; architecture = $environment.architecture; powerShell = $environment.powerShell
                node = $environment.node; npm = $environment.npm
            }
            foreach ($key in $recordedToolchain.Keys) {
                if ($Receipt.environment.Contains($key) -and $Receipt.environment[$key] -cne $recordedToolchain[$key]) {
                    throw "Comparison environment differs from the original receipt at '$key'."
                }
            }
        } elseif (!(Test-RequalificationValue $identity $report.identity) -or
            !(Test-RequalificationValue $environment $report.environment) -or !(Test-RequalificationValue $externalCaches $cacheContext)) {
            throw "Comparison inputs or effective environment changed at '$path'."
        }
        $start = Convert-RequalificationTimestamp $report.startedUtc 'measurement start'
        $end = Convert-RequalificationTimestamp $report.endedUtc 'measurement end'
        if ($end -lt $start -or ($previousEnd -and $start -lt $previousEnd)) { throw "Comparison measurements overlap at '$path'." }
        $previousEnd = $end

        $requiredPhases = @('environment', 'runtime-candidate', 'runtime-runtime-baseline', 'release-inputs-before',
            'release-build', 'release-output-checks', 'cleanup')
        if ($report.identity.schemaVersion -ceq 2) {
            $requiredPhases += @('acquire-candidate', 'acquire-runtime-baseline')
            $decision = if ($cold) { 'MISS' } else { 'HIT' }
            foreach ($id in 'candidate', 'runtime-baseline') {
                if ($report.artifacts[$id].decision -cne $decision -or $report.artifacts[$id].key -cnotmatch '^[0-9a-f]{64}$') {
                    throw "Comparison cache decision or identity is invalid at '$path'."
                }
            }
        } elseif ($report.identity.schemaVersion -ceq 1) {
            $requiredPhases += @('verify-candidate', 'verify-runtime-baseline')
            if ($cold) { $requiredPhases += @('prepare-candidate', 'prepare-runtime-baseline') }
        } else { throw "Unknown comparison identity version at '$path'." }
        if ($cold) { $requiredPhases += @('release-source-export', 'release-locked-restore') }
        foreach ($name in $requiredPhases) {
            $phase = @($report.phases | Where-Object name -CEQ $name)
            if ($phase.Count -ne 1 -or $phase[0].status -cne 'PASS' -or
                $null -eq $phase[0].elapsedMilliseconds -or ![double]::IsFinite($phase[0].elapsedMilliseconds) -or $phase[0].elapsedMilliseconds -lt 0) {
                throw "Mandatory timing '$name' is missing or invalid in '$path'."
            }
        }
        if ($Comparison -ceq 'runtime-pair') {
            if ($report.identity.baselineSha -cne $Receipt.execution.artifacts['runtime-baseline']) { throw 'Comparison historical source differs from the runtime receipt.' }
            foreach ($manifest in $Manifests) {
                $artifact = $report.artifacts[$manifest.artifactId]
                $rawPath = Join-Path (Split-Path -Parent $path) "runtime-$($manifest.artifactId)/runtime-smoke.json"
                $rawPath = [IO.Path]::GetFullPath($rawPath)
                if ($artifact.sourceSha -cne $manifest.sourceSha -or $artifact.manifestSha256 -ne $manifest.sha256 -or
                    $artifact.files -ne $manifest.files -or !$artifact.runtimeAssertions -or
                    !@($Logs | Where-Object { $_.path -ceq $rawPath -and $_.sha256 -eq $artifact.runtimeReceiptSha256 }).Count) {
                    throw "Comparison artifact or runtime receipt fingerprints disagree at '$path'."
                }
            }
        } elseif ($Comparison -ceq 'release-noop') {
            $rawPath = Join-Path (Split-Path -Parent $path) 'release-build.log'
            if (!@($Logs | Where-Object path -CEQ $rawPath).Count) { throw "Release build log is not bound to '$path'." }
        } else { throw "Unsupported comparison workload '$Comparison'." }

        @{ path = $reference.path; originalSha256 = $reference.sha256; originalTestedSha = $Receipt.testedSha; condition = $condition
            preparedArtifacts = $report.preparedArtifacts; assessment = $assessment; storageLimitations = $report.storageLimitations }
    }
}

function Write-RequalificationReceipt {
    param(
        [hashtable]$Plan, [object[]]$Results, [string]$ReportDirectory,
        [string]$Repository = (Join-Path $PSScriptRoot '../..'),
        [string]$RegistryPath = (Join-Path $Repository 'tests/qualification/suite-registry.json'),
        [string]$EvidenceRoot = $Repository, [string]$ExecutionEvidenceRoot = $EvidenceRoot,
        [object[]]$CiResults = @(), [object[]]$OperationalFailures = @(), [switch]$ValidateOnly
    )

    if ($ValidateOnly -and ($Results.Count -or $CiResults.Count -or $OperationalFailures.Count)) { throw 'Validate-only mode cannot record execution or hosted CI results.' }
    $EvidenceRoot = [IO.Path]::GetFullPath($EvidenceRoot)
    $resolved = Assert-RequalificationPlan $Plan $Repository $RegistryPath -EvidenceRoot $EvidenceRoot -ExecutionEvidenceRoot $ExecutionEvidenceRoot
    $resultsById = @{}
    foreach ($result in $Results) {
        Assert-RequalificationText $result.evidenceId 'execution evidence ID'
        if ($resultsById.Contains($result.evidenceId) -or $result.evidenceId -cnotin @($Plan.evidence | Where-Object disposition -CEQ 'EXECUTE').id) {
            throw "Unexpected or duplicate execution result '$($result.evidenceId)'."
        }
        $resultsById[$result.evidenceId] = $result
    }
    $usedHashes = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($item in $resolved.reusedEvidence) { $null = $usedHashes.Add($item.receiptSha256) }
    $executed = [Collections.Generic.List[object]]::new()
    $executedProfiles = @{}
    $unmet = [Collections.Generic.List[object]]::new()
    foreach ($entry in $resolved.unmetRequirements) { $unmet.Add($entry) }
    foreach ($entry in $OperationalFailures) { $unmet.Add($entry) }
    foreach ($item in ($Plan.evidence | Where-Object disposition -CEQ 'EXECUTE')) {
        $result = $resultsById[$item.id]
        try {
            if (!$result) { throw 'Required execution receipt was not supplied.' }
            if (!$usedHashes.Add($result.receiptSha256)) { throw 'Duplicate execution receipt hash.' }
            $actual = Read-RequalificationEvidence (Get-RequalificationEvidencePath $ExecutionEvidenceRoot $item.receiptPath) $result.receiptSha256
            Assert-RequalificationEvidence $actual $item.id $Plan.candidateSha $Plan.environment
            if ($actual.suiteId -cne $item.suiteId -or $actual.schemaVersion -ne $Plan.schemaVersion) {
                throw 'Execution suite identity or schema mismatch.'
            }
            $suite = $resolved.suites[$item.suiteId]
            $sources = @{}
            $profiles = @{}
            foreach ($id in $suite.artifactIds) {
                $sources[$id] = $resolved.artifacts[$id].sourceSha
                $profiles[$id] = $resolved.artifacts[$id].buildProfile ?? 'Default'
            }
            Assert-RequalificationExecutionProfiles $actual.execution $actual.schemaVersion $profiles
            $verified = Assert-RequalificationExecution $actual.execution $suite.arguments $sources $ExecutionEvidenceRoot $item.rawEvidenceCoverage
            $requiredManifests = if ($actual.schemaVersion -eq 2) { $suite.artifactIds } else { $suite.publishManifestIds }
            $manifests = @(Assert-RequalificationPublishManifests $result.publishManifests $requiredManifests $sources $verified.logs $ExecutionEvidenceRoot $profiles $actual.schemaVersion $Repository)
            $observations = @(Assert-RequalificationWorkloadMeasurements $Plan.workload $actual $suite.comparisonWorkload $verified.logs $manifests $ExecutionEvidenceRoot)
            Add-RequalificationEvidenceCoverage $item.id $verified $resolved.acceptedExecutions
            $executed.Add(@{ evidenceId = $item.id; receiptPath = $item.receiptPath; receiptSha256 = $result.receiptSha256; receipt = $actual
                receiptRehashed = $true; rawEvidenceRehashed = $true; publishManifests = $manifests; publishedPayloadRehashed = $false; observationAssessments = $observations })
            foreach ($manifest in $manifests) { $executedProfiles[$manifest.artifactId] = $manifest.buildProfile }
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
        schemaVersion = $Plan.schemaVersion; increment = $Plan.increment; candidateSha = $Plan.candidateSha; git = $resolved.git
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
    if ($Plan.schemaVersion -eq 2) { $receipt.execution = @{ artifactBuildProfiles = $executedProfiles } }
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
