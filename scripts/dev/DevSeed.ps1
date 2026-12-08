function Invoke-TrialHttp($Session, [string]$Url, [string]$Path, $Body, [string]$ExpectedError = '') {
    $target = [uri]("$Url/$Path")
    $csrf = $Session.Cookies.GetCookies($target)['CSRF-TOKEN']
    if (!$csrf) { throw 'Sign-in page did not issue a trial antiforgery cookie.' }
    $data = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 12 -Compress))
    $reply = Invoke-WebRequest -Uri $target -Method Post -WebSession $Session -NoProxy -SkipHttpErrorCheck -TimeoutSec 15 -Headers @{ 'X-CSRF-TOKEN' = [uri]::UnescapeDataString($csrf.Value) } -ContentType 'application/json; charset=utf-8' -Body $data
    if (!$reply.Content -or $reply.Headers['Content-Type'] -notmatch 'application/json') {
        throw "$Path returned HTTP $($reply.StatusCode) without a JSON service response."
    }
    $response = $reply.Content | ConvertFrom-Json -AsHashtable
    if ($ExpectedError) {
        if (!$response['Error'] -or $response['Error']['Code'] -ne $ExpectedError) { throw "$Path did not return $ExpectedError." }
    } elseif ($reply.StatusCode -ne 200 -or $response['Error']) {
        $code = if ($response['Error']) { $response['Error']['Code'] }
        throw "$Path failed with HTTP $($reply.StatusCode), code '$code'. See the private trial logs."
    }
    $response
}

function Connect-TrialUser([string]$Url, [pscredential]$Credential) {
    $session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
    $null = Invoke-WebRequest "$Url/Account/Login/" -WebSession $session -NoProxy -TimeoutSec 15
    $null = Invoke-TrialHttp $session $Url 'Account/Login' @{
        Username = $Credential.UserName; Password = $Credential.GetNetworkCredential().Password
    }
    if (!$session.Cookies.GetCookies([uri]$Url)['.AspNetAuth']) { throw 'Trial authentication cookie was not returned.' }
    # Serenity refreshes the antiforgery token when a view renders for the signed-in identity.
    $null = Invoke-WebRequest "$Url/" -WebSession $session -NoProxy -TimeoutSec 15
    $session
}

function Invoke-WorkspaceSeed($Dev, $Options) {
    Assert-NoPending $Dev
    Assert-Initialized $Dev
    if ($Options.Profile -eq 'GoldenScenario' -and ($Dev.Root -eq $script:DefaultWorkspace -or
        $Dev.State.Instance -eq 'MyWHMS_Trial')) { throw 'GoldenScenario requires a separate workspace and LocalDB instance.' }
    if (Get-ManagedProcess $Dev) { throw 'Run Stop-Dev.ps1 before seeding an isolated demo database.' }
    $release = Get-Release $Dev $Dev.State.Release -Verify
    $database = $Dev.State.Database
    Start-LocalOwner $Dev
    try {
        Assert-Database $Dev $database
        Assert-Schema $Dev $database $release
        $existing = Invoke-DevSql $Dev $database.Name @'
IF OBJECT_ID('dbo.MyWhmsTrialSeed', 'U') IS NOT NULL
    EXEC(N'SELECT CONCAT(Profile, ''|'', SeedVersion, ''|'', Completed) FROM dbo.MyWhmsTrialSeed');
'@
        if ($existing -ceq "$($Options.Profile)|1|1") {
            return [pscustomobject]@{ Profile = $Options.Profile; Version = 1; Status = 'ALREADY_SEEDED'; Database = $database.Name }
        }
        if ($existing) { throw 'Use a fresh database for a different profile or recover an interrupted seed explicitly.' }
        $empty = Invoke-DevSql $Dev $database.Name @'
SELECT (SELECT COUNT(*) FROM dbo.Warehouse) + (SELECT COUNT(*) FROM dbo.Product) +
    (SELECT COUNT(*) FROM dbo.UnitMeasure) + (SELECT COUNT(*) FROM dbo.ProductGroup) +
    (SELECT COUNT(*) FROM dbo.Customer) + (SELECT COUNT(*) FROM dbo.CustomerGroup) +
    (SELECT COUNT(*) FROM dbo.CustomerCategory) + (SELECT COUNT(*) FROM dbo.Vendor) +
    (SELECT COUNT(*) FROM dbo.VendorGroup) + (SELECT COUNT(*) FROM dbo.VendorCategory) +
    (SELECT COUNT(*) FROM dbo.PurchaseOrder) + (SELECT COUNT(*) FROM dbo.SalesOrder) +
    (SELECT COUNT(*) FROM dbo.WarehouseTransfer) + (SELECT COUNT(*) FROM dbo.StockCount) +
    (SELECT COUNT(*) FROM dbo.InventoryDocument) + (SELECT COUNT(*) FROM dbo.InventoryOperation) +
    (SELECT COUNT(*) FROM dbo.Roles);
'@
        if ($empty -ne '0') { throw 'Demo seed requires empty business tables. Initialize a separate workspace or use controlled reset.' }
        $credentials = $Options.Credential
        if (!$credentials) { $credentials = Get-Credential -UserName 'admin' -Message 'Enter the current trial administrator password' }
        if (!$credentials) { throw 'Seed cancelled.' }
        $scopedCredentials = @()
        if ($Options.CreateScopedUsers) {
            foreach ($name in 'demo-kho-tong','demo-kho-ban') {
                $password = Read-Host "New password for $name" -AsSecureString
                if ($password.Length -lt 12) { throw 'Use at least 12 characters for demo user passwords.' }
                $scopedCredentials += [pscredential]::new($name, $password)
            }
        }
        $safety = New-DevBackup $Dev 'BeforeSeed'
        $port = Get-ProbePort
        $url = Get-TrialUrl $Dev $port
        Start-TrialProcess $Dev $database $release $port
        $session = Connect-TrialUser $url $credentials
        Set-DevPending $Dev 'Seed' $database $release $safety.Id
        $null = Invoke-DevSql $Dev $database.Name @"
CREATE TABLE dbo.MyWhmsTrialSeed (Profile varchar(24) PRIMARY KEY, SeedVersion int NOT NULL,
    Completed bit NOT NULL, Manifest nvarchar(max) NULL);
INSERT dbo.MyWhmsTrialSeed (Profile, SeedVersion, Completed) VALUES ($(Quote-Sql $Options.Profile), 1, 0);
"@
        $operator = Invoke-DevSql $Dev $database.Name @"
SELECT CONCAT(u.UserId, '|', CONVERT(int, CASE WHEN EXISTS (
    SELECT 1 FROM dbo.UserWarehouseGrant g WHERE g.UserId = u.UserId AND g.AllWarehouses = 1
) THEN 1 ELSE 0 END))
FROM dbo.Users u WHERE u.Username = $(Quote-Sql $credentials.UserName.Trim()) AND u.IsActive = 1;
"@
        if ($operator -cnotmatch '^\d+\|[01]$') { throw 'Could not identify the authenticated trial administrator.' }
        $actorId, $hasAll = $operator.Split('|')
        if ($hasAll -eq '0') {
            $null = Invoke-TrialHttp $session $url 'Services/WarehouseSecurity/UserWarehouseGrant/Create' @{
                Entity = @{ UserId = [int]$actorId; AllWarehouses = $true }
            }
        }
        $manifest = Add-DemoData $Options.Profile $session $url $scopedCredentials
        Stop-TrialProcess $Dev
        $manifest.Facts = Get-DevBusinessFacts $Dev $database
        $manifest.Version = 1
        $manifest.Profile = $Options.Profile
        $manifestJson = $manifest | ConvertTo-Json -Depth 12 -Compress
        $null = Invoke-DevSql $Dev $database.Name @"
UPDATE dbo.MyWhmsTrialSeed SET Completed = 1, Manifest = $(Quote-Sql $manifestJson)
    WHERE Profile = $(Quote-Sql $Options.Profile) AND SeedVersion = 1 AND Completed = 0;
IF @@ROWCOUNT <> 1 THROW 51006, 'Seed marker changed.', 1;
"@
        Complete-DevTransition $Dev $database $release
        $manifest
    } finally {
        Stop-TrialProcess $Dev
        Stop-LocalOwner $Dev
    }
}

. (Join-Path $PSScriptRoot 'DemoData.ps1')
