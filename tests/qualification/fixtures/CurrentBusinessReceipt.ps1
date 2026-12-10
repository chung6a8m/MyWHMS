# Synthetic receipts for orchestration/validation tests only. No SQL/browser claim.
function New-CurrentBusinessReceiptFixture([string]$Kind, [string]$Head, [string]$Manifest, [string]$Assembly) {
    $versions = @('20141103140000', '20141111113000', '20160515072600', '20161029130000', '20261105120000',
        '20261207010000', '20261207020000', '20261207030000', '20261207040000', '20261207050000',
        '20261207060000', '20261207070000', '20261207080000', '20261207090000', '20261207100000',
        '20261207110000', '20261207120000', '20261207130000', '20261207140000', '20261207150000',
        '20261207160000', '20261207170000', '20261207180000', '20261207190000', '20261207200000',
        '20261207210000', '20261207220000', '20261207230000')
    $raw = @{ status = 'passed'; scope = 'current-business'; historicalUpgrade = 'NOT_EXECUTED'
        head = $Head; inputsMatchHead = $true; cleanup = 'passed'; sqlVersion = 'fixture'; checks = @{} }
    foreach ($name in 'fresh', 'repeat') { $raw.checks[$name] = @{ status = 'passed'; versions = @($versions) } }
    if ($Kind -ceq 'inventory') {
        $raw.increment = 'WHMS-06A'
        $raw.candidate = @{ manifestSha256 = $Manifest; assemblySha256 = $Assembly; head = $Head }
        $raw.checks['after-fixture'] = @{ status = 'passed'; versions = @($versions); terminalGuard = 'fresh-terminal-guard.log' }
        foreach ($name in 'fixture', 'fixture-warehouse-hardening', 'fixture-returns', 'fixture-returns-replay', 'fixture-golden', 'fixture-golden-replay') {
            $raw.checks[$name] = @{ status = 'passed'; outputLog = "$name.stdout.log"; assemblySha256 = 'A' * 64 }
        }
        $raw.checks.restart = @{ status = 'passed'; outputLog = 'fixture-restart.stdout.log'; stockFingerprints = 'preserved' }
        $raw.checks.fresh.stockFingerprints = 'captured with empty fact groups'
        foreach ($name in 'fixture-returns-replay', 'fixture-golden-replay', 'repeat') { $raw.checks[$name].stockFingerprints = 'preserved' }
        $raw.checks.repeat.terminalGuard = 'repeat-terminal-guard.log'
        $raw.checks.oracleMutations = @{ status = 'passed'; cases = @('signed-movement', 'acquisition-cost'); fingerprints = 'preserved' }
        $mutations = @{
            purchasing = @{ Amount = 51909; Sequence = 51907; Source = 51905 }
            sales = @{ Source = 51925; Release = 51926; Value = 51928 }
            transfer = @{ Amount = 51942 }; adjustment = @{ Amount = 51962 }; count = @{ Amount = 51972 }
            'count-valuation' = @{ Snapshot = 51974; Coordinated = 51974; Projection = 51974; Partial = 51975; MissingCost = 51974; OddTie = 51974; EvenTie = 51974; Description = 51976; Reversal = 51977 }
            'transfer-binding' = @{ Missing = 51944; ReceiptDate = 51943; Reason = 51943; Revision = 51945; Duplicate = 51944; Audit = 51944; ExplicitDateLost = 51946; OmittedDateAdded = 51946; HistoricalState = 51945 }
            returns = @{ MissingMetadata = 51986; SourceIdentity = 51983; FrozenUom = 51983; QuantityValue = 51985; Compensation = 51984; MetadataGuard = 51820 }
        }
        foreach ($area in $mutations.Keys) {
            $cases = @{}
            foreach ($name in $mutations[$area].Keys) { $cases[$name] = @{ sqlError = $mutations[$area][$name]; log = "$area-mutation-$($name.ToLowerInvariant()).log"; sourceSha256 = 'B' * 64 } }
            $raw.checks["${area}OracleMutations"] = @{ status = 'passed'; cases = $cases; fingerprints = 'preserved' }
        }
    } else {
        $raw.mode = 'CurrentBusiness'
        $raw.publishProvenance = @{ manifestSha256 = $Manifest; head = $Head }
        $raw.assemblySha256 = $Assembly
        foreach ($name in 'warehouseSecurity', 'browser', 'purchasing', 'sales', 'transfers', 'adjustments', 'counts', 'returns', 'reports', 'attachments', 'todo', 'parityCompletion') { $raw[$name] = $true }
        foreach ($name in 'http', 'browser', 'contracts', 'warehouseContracts') { $raw.checks[$name] = 'passed' }
        $raw.checks.repeat.sentinel = 'preserved'
        $raw.checks.repeat.profileSentinel = 'preserved'
    }
    $raw
}
