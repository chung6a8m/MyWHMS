#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Plan,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [switch]$ValidateOnly
)

$ErrorActionPreference = 'Stop'
if (!$ValidateOnly) { throw 'Selected execution is deferred to DEV-02B. Use -ValidateOnly to validate the plan without running suites.' }
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/RequalificationPlan.ps1')

$planPath = (Resolve-Path -LiteralPath $Plan).Path
$document = Read-RequalificationPlan $planPath
$receipt = Write-RequalificationReceipt $document @() $ReportDirectory -Repository $repository -EvidenceRoot (Split-Path -Parent $planPath) -ValidateOnly
if (!$receipt.executionEligible) { throw "Plan has unmet requirements. See '$ReportDirectory/requalification.json'." }
Write-Host "Plan validated for $($receipt.candidateSha). No suites executed."
