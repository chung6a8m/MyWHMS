#Requires -Version 7.0
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$helper = Join-Path $root 'scripts/build/CurrentBusinessContract.ps1'
if (!(Test-Path -LiteralPath $helper)) { throw 'Current business scope has no independent contract or proof validator.' }
. $helper
. (Join-Path $PSScriptRoot 'fixtures/CurrentBusinessReceipt.ps1')
$head = '1' * 40
$manifest = 'A' * 64
$assembly = 'B' * 64
$passed = 0

function Assert-Test($Condition, [string]$Name) {
    if (!$Condition) { throw $Name }
    $script:passed++
}
function Assert-Rejected([scriptblock]$Action, [string]$Name) {
    $rejected = $false
    try { & $Action | Out-Null } catch { $rejected = $true }
    Assert-Test $rejected $Name
}
function Assert-Raw($Raw, [string]$Kind) {
    Assert-CurrentBusinessReceipt -Kind $Kind -Raw $Raw -Head $head -ManifestSha256 $manifest -AssemblySha256 $assembly
}

foreach ($kind in 'inventory', 'masterdata') {
    $good = New-CurrentBusinessReceiptFixture $kind $head $manifest $assembly
    $count = Assert-Raw $good $kind
    Assert-Test ($count -eq $(if ($kind -eq 'inventory') { 19 } else { 6 })) "$kind lost a current check group."
    foreach ($field in 'scope', 'historicalUpgrade', 'head', 'cleanup', 'status', 'inputsMatchHead') {
        $bad = New-CurrentBusinessReceiptFixture $kind $head $manifest $assembly
        $bad[$field] = if ($field -eq 'inputsMatchHead') { $false } else { 'invalid' }
        Assert-Rejected { Assert-Raw $bad $kind } "$kind accepted invalid $field."
    }
    foreach ($name in @($good.checks.Keys)) {
        $bad = New-CurrentBusinessReceiptFixture $kind $head $manifest $assembly
        $bad.checks.Remove($name)
        Assert-Rejected { Assert-Raw $bad $kind } "$kind accepted missing $name."
    }
    foreach ($name in 'baseline', 'upgrade', 'direct-upgrade') {
        $bad = New-CurrentBusinessReceiptFixture $kind $head $manifest $assembly
        $bad.checks[$name] = @{ status = 'passed' }
        Assert-Rejected { Assert-Raw $bad $kind } "$kind accepted historical $name in current proof."
    }
    foreach ($name in 'baseline', 'baselinePublishProvenance', 'previousHead') {
        $bad = New-CurrentBusinessReceiptFixture $kind $head $manifest $assembly
        $bad[$name] = 'unexpected historical identity'
        Assert-Rejected { Assert-Raw $bad $kind } "$kind accepted historical provenance."
    }
    foreach ($stage in $(if ($kind -eq 'inventory') { @('fresh', 'after-fixture', 'repeat') } else { @('fresh', 'repeat') })) {
        foreach ($mutation in 'missing', 'duplicate', 'extra', 'reordered') {
            $bad = New-CurrentBusinessReceiptFixture $kind $head $manifest $assembly
            $values = $bad.checks[$stage].versions
            switch ($mutation) {
                'missing' { $values = @($values | Where-Object { $_ -cne '20261207140000' }) }
                'duplicate' { $values[14] = $values[13] }
                'extra' { $values += '20261207240000' }
                'reordered' { $values[1], $values[0] = $values[0], $values[1] }
            }
            $bad.checks[$stage].versions = $values
            Assert-Rejected { Assert-Raw $bad $kind } "$kind accepted $mutation migration history in $stage."
        }
    }
    foreach ($field in 'manifestSha256', 'assemblySha256') {
        $bad = New-CurrentBusinessReceiptFixture $kind $head $manifest $assembly
        if ($kind -eq 'inventory') { $bad.candidate[$field] = '0' * 64 }
        elseif ($field -eq 'assemblySha256') { $bad.assemblySha256 = '0' * 64 }
        else { $bad.publishProvenance.manifestSha256 = '0' * 64 }
        Assert-Rejected { Assert-Raw $bad $kind } "$kind accepted wrong $field."
    }
}

foreach ($name in 'warehouseSecurity', 'browser', 'purchasing', 'sales', 'transfers', 'adjustments', 'counts', 'returns', 'reports', 'attachments', 'todo', 'parityCompletion') {
    $bad = New-CurrentBusinessReceiptFixture masterdata $head $manifest $assembly
    $bad[$name] = $false
    Assert-Rejected { Assert-Raw $bad masterdata } "Current browser accepted omitted $name coverage."
}
$bad = New-CurrentBusinessReceiptFixture inventory $head $manifest $assembly
$bad.checks.restart.stockFingerprints = 'missing'
Assert-Rejected { Assert-Raw $bad inventory } 'Current inventory accepted lost restart evidence.'
$bad = New-CurrentBusinessReceiptFixture inventory $head $manifest $assembly
$bad.checks['count-valuationOracleMutations'].cases.Remove('MissingCost')
Assert-Rejected { Assert-Raw $bad inventory } 'Current inventory accepted an omitted corruption case.'
$bad = New-CurrentBusinessReceiptFixture inventory $head $manifest $assembly
$bad.checks.salesOracleMutations.cases.Release.sqlError = 51925
Assert-Rejected { Assert-Raw $bad inventory } 'Current inventory accepted the wrong corruption failure.'

foreach ($shape in 'exact', 'named', 'string') {
    $check = switch ($shape) { exact { @{ check = 'decimal'; status = 'passed' } } named { @{ name = 'posting' } } string { 'grid' } }
    $file = if ($shape -eq 'exact') { 'browser/exact-decimal-browser.json' } elseif ($shape -eq 'string') { 'browser/master-grid-excel/browser.json' } else { 'browser/purchasing/browser.json' }
    $raw = @{ status = 'passed'; chrome = 'fixture'; checks = @($check); pageErrors = @(); consoleErrors = @('Expected rejection') }
    Assert-Test ((Assert-CurrentBusinessBrowserReceipt $raw $file) -eq 1) "Rejected valid $shape browser checks."
    $raw.checks += $check
    Assert-Rejected { Assert-CurrentBusinessBrowserReceipt $raw $file } "Accepted duplicate $shape browser checks."
    $raw.checks = @($check); $raw.pageErrors = @('Unexpected browser error')
    Assert-Rejected { Assert-CurrentBusinessBrowserReceipt $raw $file } 'Accepted browser page errors.'
}
Assert-Rejected { Assert-CurrentBusinessBrowserReceipt @{ status = 'passed'; chrome = 'fixture'; checks = @(); pageErrors = @() } 'browser/profile/browser.json' } 'Accepted empty browser checks.'
Assert-Rejected { Assert-CurrentBusinessBrowserReceipt @{ status = 'passed'; chrome = 'fixture'; checks = @(@{ check = 'decimal'; status = 'failed' }); pageErrors = @() } 'browser/exact-decimal-browser.json' } 'Accepted failed decimal assertion.'

# Exercise real runner preflight: contradictory requests must fail before creating reports.
$report = Join-Path ([IO.Path]::GetTempPath()) "whms-current-preflight-$([guid]::NewGuid().ToString('N'))"
$inventory = @{ Scope = 'current-business'; Increment = 'WHMS-06A'; ApplicationDirectory = 'unused'; ReportDirectory = $report }
$master = @{ Scope = 'current-business'; ApplicationDirectory = 'unused'; ReportDirectory = $report
    WarehouseSecurity = $true; Browser = $true; Purchasing = $true; Sales = $true; Transfers = $true; Adjustments = $true
    Counts = $true; Returns = $true; Reports = $true; Attachments = $true; Todo = $true; ParityCompletion = $true
    AdditionalMigration = @(3..23 | ForEach-Object { [long](20261207000000 + $_ * 10000) }) }
# A platform stop after real preflight proves valid PSBoundParameters are accepted,
# without starting SQL or relying on the host being Windows.
foreach ($case in @(@{ runner = 'tests/inventory-core/Invoke-InventoryAcceptance.ps1'; input = $inventory },
    @{ runner = 'tests/masterdata/Invoke-MasterDataAcceptance.ps1'; input = $master })) {
    $platformBeforePreflight = $IsWindows
    $errorSeen = & {
        # IsWindows is AllScope: a child scriptblock alone does not isolate it.
        try {
            Set-Variable IsWindows $false -Force
            $arguments = $case.input
            try { & (Join-Path $root $case.runner) @arguments } catch { $_.Exception.Message }
        } finally { Set-Variable IsWindows $platformBeforePreflight -Force }
    }
    Assert-Test ($IsWindows -eq $platformBeforePreflight) 'Preflight simulation leaked the caller Windows platform state.'
    Assert-Test ($errorSeen -like '*require*Windows SQL Server*') "Valid current preflight failed before platform boundary: $errorSeen"
    Assert-Test (!(Test-Path -LiteralPath $report)) 'Current preflight created artifacts before platform validation.'
}
foreach ($case in @(
    @{ kind = 'inventory'; input = $inventory; key = 'PreviousHead'; value = 'HEAD^' },
    @{ kind = 'inventory'; input = $inventory; key = 'BaselineOnly'; value = $true },
    @{ kind = 'inventory'; input = $inventory; key = 'TerminalGuardBaseline'; value = $true },
    @{ kind = 'inventory'; input = $inventory; key = 'UpgradeSealBaseline'; value = $true },
    @{ kind = 'inventory'; input = $inventory; key = 'Increment'; value = 'WHMS-05R' },
    @{ kind = 'masterdata'; input = $master; key = 'BaselineApplicationDirectory'; value = 'unused' },
    @{ kind = 'masterdata'; input = $master; key = 'CommercialReviewBaseline'; value = $true },
    @{ kind = 'masterdata'; input = $master; key = 'Counts'; value = $false },
    @{ kind = 'masterdata'; input = $master; key = 'AdditionalMigration'; value = @(20261207230000) }
)) {
    $args = $case.input.Clone(); $args[$case.key] = $case.value
    $runner = if ($case.kind -eq 'inventory') { 'tests/inventory-core/Invoke-InventoryAcceptance.ps1' } else { 'tests/masterdata/Invoke-MasterDataAcceptance.ps1' }
    $errorSeen = ''
    try { & (Join-Path $root $runner) @args } catch { $errorSeen = $_.Exception.Message }
    Assert-Test ($errorSeen -like '*Current business*') "Preflight did not reject $($case.key) by scope: $errorSeen"
    Assert-Test (!(Test-Path -LiteralPath $report)) 'Rejected request created a report.'
}
Write-Host "Current business contract/preflight regression passed ($passed assertions; no SQL/browser execution)."
