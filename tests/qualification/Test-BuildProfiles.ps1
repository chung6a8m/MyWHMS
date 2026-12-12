param(
    [Parameter(Mandatory)][ValidateSet('Profile', 'Pipeline', 'Cache', 'Plan', 'Trial')][string]$Area,
    [Parameter(Mandatory)][string]$ReportDirectory
)

$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $ReportDirectory) { throw 'Choose a fresh report directory.' }
$null = New-Item -ItemType Directory -Path $ReportDirectory
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$scripts = Join-Path $repository 'scripts/build'
$results = [Collections.Generic.List[string]]::new()

function Assert-Check([bool]$Condition, [string]$Name) {
    if (!$Condition) { throw "Assertion failed: $Name" }
    $results.Add($Name)
}

function Assert-Rejected([scriptblock]$Action, [string]$Pattern, [string]$Name) {
    try { $null = & $Action }
    catch {
        Assert-Check ($_.Exception.Message -match $Pattern) "$Name ($($_.Exception.Message))"
        return
    }
    throw "Expected rejection: $Name"
}

$status = 'FAIL'
try {
    . (Join-Path $scripts 'BuildProfiles.ps1')
    switch ($Area) {
        Profile {
            $default = Get-WhmsBuildProfile
            $explicit = Get-WhmsBuildProfile Default
            Assert-Check (($default | ConvertTo-Json -Compress) -ceq ($explicit | ConvertTo-Json -Compress)) 'Omission selects Default'
            Assert-Check (!$default.targetRuntimeIdentifier -and $default.lockFilePath -ceq 'src/MyWHMS.Web/packages.lock.json') 'Default keeps the original lock and no target RID'
            $laptop = Get-WhmsBuildProfile LaptopWinX64
            Assert-Check ($laptop.configuration -ceq 'Release' -and $laptop.targetFramework -ceq 'net10.0' -and
                $laptop.targetRuntimeIdentifier -ceq 'win-x64' -and $laptop.selfContained -ceq $false -and
                $laptop.lockFilePath -ceq 'src/MyWHMS.Web/packages.laptop-win-x64.lock.json') 'Laptop resolves exact Release target and separate lock'
            Assert-Rejected { Get-WhmsBuildProfile laptopwinx64 } 'Unknown build profile' 'Case-mistyped profile'
            Assert-Rejected { Get-WhmsBuildProfile win-x64 } 'Unknown build profile' 'Unknown profile'
            $base = 'acaed2dd4bbeb8b6230efeb66b47de4aafb3470b'
            $lock = Get-WhmsProfileLockIdentity $repository $base $default
            Assert-Check ($lock.sourceSha -ceq $base -and $lock.sha256 -cmatch '^[0-9a-f]{64}$') 'Historical Default uses its committed lock'
            Assert-Rejected { Get-WhmsProfileLockIdentity $repository $base $laptop } 'no committed.*lock' 'Historical Laptop fails without borrowing a lock'
        }
        default { throw "Test area '$Area' is pending implementation." }
    }
    $status = 'PASS'
} finally {
    [ordered]@{ area = $Area; status = $status; assertions = $results.ToArray() } |
        ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'build-profile-checks.json')
}
