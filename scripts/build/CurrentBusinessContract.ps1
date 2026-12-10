# Current WHMS-06A business scope; independent expectations, never candidate-derived.
function Get-CurrentBusinessContract {
    param([ValidateSet('inventory', 'masterdata')][string]$Kind)
    $versions = @('20141103140000', '20141111113000', '20160515072600', '20161029130000', '20261105120000') +
        @(1..23 | ForEach-Object { [string][long](20261207000000 + $_ * 10000) })
    $features = @('warehouseSecurity', 'browser', 'purchasing', 'sales', 'transfers', 'adjustments', 'counts',
        'returns', 'reports', 'attachments', 'todo', 'parityCompletion')
    $files = [Collections.Generic.List[string]]::new()
    foreach ($stage in 'fresh', 'repeat') {
        foreach ($stream in 'stdout', 'stderr') { $files.Add("$stage-migration.$stream.log") }
    }
    if ($Kind -eq 'inventory') {
        $fixtures = @('fixture', 'fixture-warehouse-hardening', 'fixture-returns', 'fixture-returns-replay', 'fixture-golden', 'fixture-golden-replay')
        $mutations = [ordered]@{
            purchasing = @{ Amount = 51909; Sequence = 51907; Source = 51905 }
            sales = @{ Source = 51925; Release = 51926; Value = 51928 }
            transfer = @{ Amount = 51942 }; adjustment = @{ Amount = 51962 }; count = @{ Amount = 51972 }
            'count-valuation' = @{ Snapshot = 51974; Coordinated = 51974; Projection = 51974; Partial = 51975; MissingCost = 51974; OddTie = 51974; EvenTie = 51974; Description = 51976; Reversal = 51977 }
            'transfer-binding' = @{ Missing = 51944; ReceiptDate = 51943; Reason = 51943; Revision = 51945; Duplicate = 51944; Audit = 51944; ExplicitDateLost = 51946; OmittedDateAdded = 51946; HistoricalState = 51945 }
            returns = @{ MissingMetadata = 51986; SourceIdentity = 51983; FrozenUom = 51983; QuantityValue = 51985; Compensation = 51984; MetadataGuard = 51820 }
        }
        $checks = @('fresh', 'fixture', 'restart', 'fixture-warehouse-hardening', 'fixture-returns', 'fixture-returns-replay',
            'fixture-golden', 'fixture-golden-replay', 'after-fixture', 'oracleMutations') +
            @($mutations.Keys | ForEach-Object { "${_}OracleMutations" }) + @('repeat')
        foreach ($stage in 'fresh', 'after-fixture', 'repeat') {
            foreach ($suffix in 'sql', 'reservation-sql', 'valuation-sql', 'document-sql', 'hardening-sql', 'purchasing-sql',
                'sales-sql', 'transfer-sql', 'adjustment-sql', 'count-sql', 'returns-sql', 'attachment-sql', 'todo-sql',
                'warehouse-hardening-sql', 'versions', 'compatibility') { $files.Add("$stage-$suffix.log") }
        }
        foreach ($stem in $fixtures) {
            foreach ($suffix in '-build.log', '.stdout.log', '.stderr.log') { $files.Add("$stem$suffix") }
        }
        foreach ($name in 'fixture-restart.stdout.log', 'fixture-restart.stderr.log', 'fresh-collaboration-history.log',
            'fresh-terminal-guard.log', 'repeat-terminal-guard.log', 'repeat-sentinel-count.log', 'repeat-valuation-sentinel-count.log',
            'repeat-document-sentinel-count.log', 'oracle-mutation-signed-movement.log', 'oracle-mutation-acquisition-cost.log') { $files.Add($name) }
        foreach ($area in $mutations.Keys) {
            foreach ($case in $mutations[$area].Keys) { $files.Add("$area-mutation-$($case.ToLowerInvariant()).log") }
        }
        $fingerprints = @('fresh')
        foreach ($stage in @('restart', 'returns-replay', 'golden-replay', 'oracle-mutations', 'repeat') +
            @($mutations.Keys | ForEach-Object { "$_-mutations" })) { $fingerprints += "before-$stage", "after-$stage" }
        foreach ($stage in $fingerprints) {
            foreach ($area in 'stock', 'reservation', 'valuation', 'document', 'purchasing', 'sales', 'warehouse') { $files.Add("$stage-$area-fingerprint.log") }
        }
        $browserFiles = @()
    } else {
        $checks = @('fresh', 'repeat', 'http', 'browser', 'contracts', 'warehouseContracts')
        foreach ($stage in 'fresh', 'repeat') {
            foreach ($suffix in 'sql', 'warehouse-sql', 'profile-sql') { $files.Add("$stage-$suffix.log") }
        }
        foreach ($stem in 'master-data-http', 'master-data-contracts', 'warehouse-security-contracts') { $files.Add("$stem.log") }
        $browserFiles = @('browser/exact-decimal-browser.json') + @(
            'purchasing', 'sales', 'transfers', 'adjustments', 'counts', 'returns', 'reports', 'attachments', 'todo', 'master-grid-excel', 'profile' |
                ForEach-Object { "browser/$_/browser.json" })
        $fixtures = @(); $mutations = @{}
    }
    @{ versions = $versions; checks = $checks; features = $features; fixtures = $fixtures; mutations = $mutations
        requiredLogs = $files.ToArray(); browserFiles = $browserFiles }
}

function Assert-CurrentBusinessOptions {
    param([ValidateSet('inventory', 'masterdata')][string]$Kind, [System.Collections.IDictionary]$Parameters)
    $forbidden = if ($Kind -eq 'inventory') {
        @('PreviousApplicationDirectory', 'PreviousHead', 'DocumentBaselineDirectory', 'DocumentBaselineHead',
            'BindingBaselineDirectory', 'BindingBaselineHead', 'PurchasingBaselineDirectory', 'PurchasingBaselineHead',
            'SalesBaselineDirectory', 'SalesBaselineHead', 'CommercialBaselineDirectory', 'TransferBaselineDirectory',
            'AdjustmentBaselineDirectory', 'CountBaselineDirectory', 'WarehouseBaselineDirectory', 'ReturnBaselineDirectory',
            'ReturnHistoryBaselineDirectory', 'CollaborationBaselineDirectory', 'BaselineOnly', 'TerminalGuardBaseline', 'UpgradeSealBaseline')
    } else { @('BaselineOnly', 'BaselineApplicationDirectory', 'ExpectedBaselineBuildContext', 'CommercialHardeningBaseline', 'CommercialReviewBaseline') }
    foreach ($name in $forbidden) {
        if ($name -in $Parameters.Keys) { throw "Current business scope does not accept historical input '$name'." }
    }
    if ($Kind -eq 'inventory') {
        if ($Parameters['Increment'] -ine 'WHMS-06A') { throw 'Current business inventory requires Increment WHMS-06A.' }
    } else {
        $contract = Get-CurrentBusinessContract masterdata
        foreach ($name in $contract.features) {
            if (!$Parameters[$name]) { throw "Current business browser requires '$name'." }
        }
        $expected = @(3..23 | ForEach-Object { [long](20261207000000 + $_ * 10000) })
        if (($Parameters['AdditionalMigration'] -join ',') -cne ($expected -join ',')) {
            throw 'Current business browser requires the complete explicit 0300–2300 migration sequence.'
        }
    }
}

function Assert-CurrentBusinessReceipt {
    param([ValidateSet('inventory', 'masterdata')][string]$Kind, [System.Collections.IDictionary]$Raw,
        [string]$Head, [string]$ManifestSha256, [string]$AssemblySha256)
    $contract = Get-CurrentBusinessContract $Kind
    if ($Raw.scope -cne 'current-business' -or $Raw.historicalUpgrade -cne 'NOT_EXECUTED' -or
        $Raw.status -cne 'passed' -or $Raw.cleanup -cne 'passed' -or $Raw.head -cne $Head -or $Raw.inputsMatchHead -ne $true) {
        throw 'Incomplete current business scope, execution identity or cleanup.'
    }
    foreach ($name in 'baseline', 'baselinePublishProvenance', 'baselineAssemblySha256', 'baselineCacheDisposition',
        'previousHead', 'documentBaseline', 'bindingBaseline', 'purchasingBaseline', 'salesBaseline', 'commercialBaseline',
        'transferBaseline', 'adjustmentBaseline', 'countBaseline', 'warehouseBaseline', 'returnBaseline', 'returnHistoryBaseline', 'collaborationBaseline') {
        if ($Raw.Contains($name)) { throw "Current business proof contains historical provenance '$name'." }
    }
    if ($Raw.checks -isnot [System.Collections.IDictionary] -or $Raw.checks.Count -ne $contract.checks.Count -or
        @($Raw.checks.Keys | Where-Object { $_ -cnotin $contract.checks }).Count) { throw 'Incomplete current business check set.' }
    foreach ($name in $contract.checks) {
        $check = $Raw.checks[$name]
        if ($check -cne 'passed' -and $check.status -cne 'passed') { throw "Current business check '$name' did not pass." }
    }
    $schemaStages = if ($Kind -eq 'inventory') { @('fresh', 'after-fixture', 'repeat') } else { @('fresh', 'repeat') }
    foreach ($stage in $schemaStages) {
        if (($Raw.checks[$stage].versions -join ',') -cne ($contract.versions -join ',')) { throw "Current business migration sequence is incomplete in '$stage'." }
    }
    if ($Kind -eq 'inventory') {
        if ($Raw.increment -cne 'WHMS-06A' -or $Raw.candidate.manifestSha256 -cne $ManifestSha256 -or
            $Raw.candidate.assemblySha256 -cne $AssemblySha256) { throw 'Current inventory publish provenance differs from the candidate.' }
        foreach ($name in $contract.fixtures) {
            if ($Raw.checks[$name].outputLog -cne "$name.stdout.log" -or $Raw.checks[$name].assemblySha256 -cnotmatch '^[0-9A-Fa-f]{64}$') {
                throw "Current inventory fixture proof is incomplete for '$name'."
            }
        }
        foreach ($name in 'restart', 'fixture-returns-replay', 'fixture-golden-replay', 'repeat') {
            if ($Raw.checks[$name].stockFingerprints -cne 'preserved') { throw "Current inventory fingerprints are incomplete for '$name'." }
        }
        if ($Raw.checks.fresh.stockFingerprints -cne 'captured with empty fact groups' -or
            $Raw.checks.restart.outputLog -cne 'fixture-restart.stdout.log' -or
            $Raw.checks['after-fixture'].terminalGuard -cne 'fresh-terminal-guard.log' -or
            $Raw.checks.repeat.terminalGuard -cne 'repeat-terminal-guard.log' -or
            ($Raw.checks.oracleMutations.cases -join ',') -cne 'signed-movement,acquisition-cost' -or
            $Raw.checks.oracleMutations.fingerprints -cne 'preserved') { throw 'Current inventory fresh, restart, terminal or mutation evidence is incomplete.' }
        foreach ($area in $contract.mutations.Keys) {
            $group = $Raw.checks["${area}OracleMutations"]
            $expected = $contract.mutations[$area]
            if ($group.fingerprints -cne 'preserved' -or $group.cases -isnot [System.Collections.IDictionary] -or
                $group.cases.Count -ne $expected.Count) { throw "Current inventory '$area' mutation scope is incomplete." }
            foreach ($name in $expected.Keys) {
                $case = $group.cases[$name]
                if ($case.sqlError -ne $expected[$name] -or $case.log -cne "$area-mutation-$($name.ToLowerInvariant()).log" -or
                    $case.sourceSha256 -cnotmatch '^[0-9A-Fa-f]{64}$') { throw "Current inventory '$area/$name' mutation proof is incomplete." }
            }
        }
    } else {
        if ($Raw.mode -cne 'CurrentBusiness' -or $Raw.publishProvenance.manifestSha256 -cne $ManifestSha256 -or
            $Raw.assemblySha256 -cne $AssemblySha256) { throw 'Current master-data publish provenance differs from the candidate.' }
        foreach ($name in $contract.features) {
            if ($Raw[$name] -ne $true) { throw "Current master-data feature '$name' is missing." }
        }
        if ($Raw.checks.repeat.sentinel -cne 'preserved' -or $Raw.checks.repeat.profileSentinel -cne 'preserved') {
            throw 'Current master-data repeat sentinels are incomplete.'
        }
    }
    $contract.checks.Count
}

function Assert-CurrentBusinessBrowserReceipt {
    param([System.Collections.IDictionary]$Raw, [string]$File)
    if ($Raw.status -cne 'passed' -or !$Raw.chrome -or !$Raw.checks.Count -or !$Raw.Contains('pageErrors') -or $Raw.pageErrors.Count) {
        throw "Incomplete current browser receipt '$File'."
    }
    $names = foreach ($check in $Raw.checks) {
        if ($File -ceq 'browser/exact-decimal-browser.json') {
            if ($check.status -cne 'passed' -or !$check.check) { throw 'Current exact-decimal assertion did not pass.' }
            $check.check
        } elseif ($File -ceq 'browser/master-grid-excel/browser.json') {
            if ($check -isnot [string] -or [string]::IsNullOrWhiteSpace($check)) { throw 'Current master-grid assertion name is missing.' }
            $check
        } else {
            if (!$check.name) { throw "Current browser assertion name is missing in '$File'." }
            $check.name
        }
    }
    if (@($names | Sort-Object -Unique).Count -ne $Raw.checks.Count) { throw "Duplicate current browser assertion in '$File'." }
    $Raw.checks.Count
}
