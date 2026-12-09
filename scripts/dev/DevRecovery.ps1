function Get-BackupFolder($Dev, [string]$BackupId) {
    Assert-Id $BackupId
    Get-DevFolder $Dev "backups/$BackupId"
}

function Get-DevBackups($Dev, [switch]$Strict) {
    $root = Get-DevFolder $Dev 'backups'
    if (!(Test-Path -LiteralPath $root)) { return }
    foreach ($folder in Get-ChildItem -LiteralPath $root -Directory -Force) {
        if ($folder.Name -cmatch '^[0-9a-f]{32}$') {
            try {
                $file = Join-Path (Get-BackupFolder $Dev $folder.Name) 'backup.json'
                if (Test-Path -LiteralPath $file) { Get-BackupMetadata $Dev $folder.Name }
            } catch {
                if ($Strict) { throw }
                Write-Warning "Backup $($folder.Name) has unreadable or invalid metadata."
            }
        }
    }
}

function Get-DatabaseBytes($Dev, $Database) {
    [long](Invoke-DevSql $Dev $Database.Name 'SELECT SUM(CONVERT(bigint, size)) * 8192 FROM sys.database_files;')
}

function Get-RegisteredRecoveryGeneration($Dev, $Database) {
    # Recovery can read master even when the generation itself cannot be opened.
    Assert-LocalOwner $Dev
    $registered = @($Dev.State.Databases | Where-Object { $_.Id -ceq $Database.Id -and $_.Name -ceq $Database.Name })
    if ($registered.Count -ne 1) { throw 'The active database is not a registered trial generation.' }
    $paths = Get-DatabasePaths $Dev $Database
    $files = @(Invoke-DevSql $Dev master @"
SELECT d.state_desc, f.type_desc, f.physical_name
FROM sys.databases d JOIN sys.master_files f ON f.database_id = d.database_id
WHERE d.name = $(Quote-Sql $Database.Name) AND d.database_id > 4
ORDER BY f.file_id;
"@)
    if ($files.Count -ne 2) { throw 'LocalDB did not find exactly two files for the registered recovery generation.' }
    $state = $files[0].Split('|')[0]
    if ($files[0] -ne "$state|ROWS|$($paths.Mdf)" -or $files[1] -ne "$state|LOG|$($paths.Ldf)") {
        throw 'LocalDB physical files do not match the registered recovery generation.'
    }

    $missing = @()
    $retained = @()
    foreach ($kind in 'Mdf','Ldf','Upload') {
        $path = $paths.$kind
        Assert-PlainPath $path
        $attributes = Get-TrialPathAttributes $path
        if ($null -eq $attributes) {
            $missing += $path
            continue
        }
        if ([bool]($attributes -band [IO.FileAttributes]::Directory) -ne ($kind -eq 'Upload')) {
            throw "Unexpected filesystem object at the registered $kind path: $path."
        }
        $retained += $path
    }
    if ($state -eq 'ONLINE' -and ($paths.Mdf -in $missing -or $paths.Ldf -in $missing)) {
        throw 'LocalDB reports ONLINE but a registered database file is missing. Inspect the generation before recovery.'
    }
    [ordered]@{ Database = $Database; SqlState = $state; MissingPaths = $missing; RetainedPaths = $retained }
}

function Get-DevBusinessFacts($Dev, $Database) {
    $facts = Invoke-DevSql $Dev $Database.Name @'
WITH ledger AS (
    SELECT ProductId, WarehouseId, SUM(QuantityDelta) AS Quantity, SUM(ValueDelta) AS Value
    FROM dbo.InventoryLedger GROUP BY ProductId, WarehouseId
), reserved AS (
    SELECT ProductId, WarehouseId, SUM(RemainingQuantity) AS Quantity
    FROM dbo.InventoryReservation GROUP BY ProductId, WarehouseId
)
SELECT CASE WHEN EXISTS (
    SELECT 1 FROM dbo.InventoryBalance AS b
    FULL JOIN ledger AS l ON b.ProductId = l.ProductId AND b.WarehouseId = l.WarehouseId
    LEFT JOIN reserved AS r ON r.ProductId = b.ProductId AND r.WarehouseId = b.WarehouseId
    WHERE b.ProductId IS NULL OR b.OnHandQuantity <> COALESCE(l.Quantity, 0)
       OR b.InventoryValue <> COALESCE(l.Value, 0) OR b.ReservedQuantity <> COALESCE(r.Quantity, 0)
) THEN 1 ELSE 0 END,
(SELECT COUNT_BIG(*) FROM dbo.InventoryLedger),
(SELECT COUNT_BIG(*) FROM dbo.InventoryOperation),
(SELECT COUNT_BIG(*) FROM dbo.InventoryReservation WHERE RemainingQuantity > 0),
(SELECT COUNT_BIG(*) FROM dbo.InventoryDocument WHERE State = 1),
(SELECT COUNT_BIG(*) FROM dbo.InventoryDocument WHERE State = 2),
(SELECT COUNT_BIG(*) FROM dbo.InventoryDocument WHERE State = 3),
(SELECT COUNT_BIG(*) FROM dbo.InventoryDocument WHERE State = 5),
(SELECT COUNT_BIG(*) FROM dbo.PurchaseOrder),
(SELECT COUNT_BIG(*) FROM dbo.SalesOrder),
(SELECT COUNT_BIG(*) FROM dbo.WarehouseTransfer);
'@
    if (@($facts).Count -ne 1 -or $facts -cnotmatch '^0(\|\d+){10}$') {
        throw 'SQL ledger, stock balance or reservation reconciliation failed.'
    }
    $facts
}

function Assert-BackupSql($Dev, $Manifest, [string]$File) {
    $header = @(Invoke-DevSql $Dev master "RESTORE HEADERONLY FROM DISK = $(Quote-Sql $File);")
    if ($header.Count -ne 1) { throw 'Expected exactly one SQL backup set.' }
    $fields = $header[0].Split('|')
    if ($fields.Count -lt 10 -or $fields[0] -cne $Manifest.Id -or $fields[2] -ne '1' -or
        $fields[5] -ne '1' -or $fields[9] -cne $Manifest.Database.Name) {
        throw 'SQL backup header does not match the registered FULL backup.'
    }
    $null = Invoke-DevSql $Dev master "RESTORE VERIFYONLY FROM DISK = $(Quote-Sql $File) WITH FILE = 1, CHECKSUM;" 180
}

function Copy-DevFiles([string]$Source, [string]$Target, $Files) {
    [void][IO.Directory]::CreateDirectory($Target)
    foreach ($file in $Files) {
        $sourcePath = [IO.Path]::GetFullPath((Join-Path $Source $file.Path))
        $destination = [IO.Path]::GetFullPath((Join-Path $Target $file.Path))
        if (!$sourcePath.StartsWith("$Source\", [StringComparison]::OrdinalIgnoreCase) -or
            !$destination.StartsWith("$Target\", [StringComparison]::OrdinalIgnoreCase)) {
            throw 'File inventory escaped the registered directory.'
        }
        Assert-PlainPath $sourcePath
        Assert-PlainPath $destination
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
        [IO.File]::Copy($sourcePath, $destination)
    }
}

function New-DevBackup($Dev, [string]$Reason) {
    $database = $Dev.State.Database
    $release = Get-Release $Dev $Dev.State.Release
    if (Get-ManagedProcess $Dev) { throw 'Stop the trial application before taking a consistent backup.' }
    Assert-Database $Dev $database
    $upload = (Get-DatabasePaths $Dev $database).Upload
    $files = @(Get-DevInventory $upload)
    $databaseBytes = Get-DatabaseBytes $Dev $database
    Assert-FreeSpace $Dev ($databaseBytes + (Get-DevDiskBytes $upload) + 128MB)
    $id = [guid]::NewGuid().ToString('N')
    $folder = Get-DevFolder $Dev "backups/$id" -Create
    $file = Join-Path $folder 'database.bak'
    $uploads = Join-Path $folder 'upload'
    $manifest = [ordered]@{
        Version = 1; Id = $id; WorkspaceId = $Dev.State.Id; Database = $database
        Utc = [DateTime]::UtcNow.ToString('o'); Reason = $Reason; Commit = $release.Commit; Release = $release.Id
        SqlVersion = (Invoke-DevSql $Dev master "SELECT CONVERT(varchar(30), SERVERPROPERTY('ProductVersion'));")
        Schema = @(Get-DevSchema $Dev $database); DatabaseBytes = $databaseBytes
        Facts = Get-DevBusinessFacts $Dev $database; Uploads = $files
    }
    $null = Invoke-DevSql $Dev $database.Name @"
IF EXISTS (SELECT 1 FROM sys.dm_exec_sessions
    WHERE database_id = DB_ID() AND is_user_process = 1 AND session_id <> @@SPID)
    THROW 51003, 'Close other clients of the trial database first.', 1;
BACKUP DATABASE [$($database.Name)] TO DISK = $(Quote-Sql $file)
    WITH COPY_ONLY, CHECKSUM, STOP_ON_ERROR, NAME = $(Quote-Sql $id);
"@ 180
    Assert-BackupSql $Dev $manifest $file
    Copy-DevFiles $upload $uploads $files
    Assert-Inventory $uploads $files
    $manifest.BackupSha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    $manifest.BackupBytes = (Get-Item -LiteralPath $file).Length
    Write-DevJson (Join-Path $folder 'backup.json') $manifest
    $manifest
}

function Get-BackupMetadata($Dev, [string]$BackupId) {
    $folder = Get-BackupFolder $Dev $BackupId
    $path = Join-Path $folder 'backup.json'
    if (!(Test-Path -LiteralPath $path)) { throw "No complete registered backup '$BackupId'." }
    $manifest = Read-DevJson $path
    if ($manifest.Version -ne 1 -or $manifest.Id -cne $BackupId -or $manifest.WorkspaceId -cne $Dev.State.Id) {
        throw 'Backup belongs to another workspace or its identity is invalid.'
    }
    Assert-Name $manifest.Database.Name
    Assert-Id $manifest.Database.Id
    $manifest
}

function Assert-DevBackupFileInventory($Dev, $Manifest) {
    $folder = Get-BackupFolder $Dev $Manifest.Id
    $file = Join-Path $folder 'database.bak'
    Assert-PlainPath $file
    if (!(Test-Path -LiteralPath $file -PathType Leaf) -or
        (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -cne $Manifest.BackupSha256) {
        throw 'SQL backup is missing or its SHA-256 does not match.'
    }
    Assert-Inventory (Join-Path $folder 'upload') $Manifest.Uploads
    $file
}

function Read-VerifiedBackup($Dev, [string]$BackupId, $Release, $SqlWorkspace = $Dev) {
    $manifest = Get-BackupMetadata $Dev $BackupId
    if (($manifest.Schema -join ',') -cne ($Release.Migrations -join ',')) {
        throw 'Backup migration set is incompatible with this release.'
    }
    $file = Assert-DevBackupFileInventory $Dev $manifest
    Assert-BackupSql $SqlWorkspace $manifest $file
    $manifest
}

function Restore-DevCandidate($Dev, $Manifest, $Database, $Release, $BackupWorkspace = $Dev) {
    if ($BackupWorkspace.State.Id -cne $Manifest.WorkspaceId) { throw 'Backup workspace identity mismatch.' }
    $folder = Get-BackupFolder $BackupWorkspace $Manifest.Id
    $paths = Get-DatabasePaths $Dev $Database -Create
    $file = Join-Path $folder 'database.bak'
    Assert-FreeSpace $Dev ([long]$Manifest.DatabaseBytes + (Get-DevDiskBytes (Join-Path $folder 'upload')) + 128MB)
    Assert-LocalOwner $Dev
    $null = Invoke-DevSql $Dev master @"
IF DB_ID($(Quote-Sql $Database.Name)) IS NOT NULL THROW 51004, 'Restore target already exists.', 1;
RESTORE DATABASE [$($Database.Name)] FROM DISK = $(Quote-Sql $file)
    WITH FILE = 1, RECOVERY, CHECKSUM, STOP_ON_ERROR,
    MOVE 'TrialData' TO $(Quote-Sql $paths.Mdf),
    MOVE 'TrialLog' TO $(Quote-Sql $paths.Ldf);
DBCC CHECKDB ([$($Database.Name)]) WITH NO_INFOMSGS, ALL_ERRORMSGS;
"@ 180
    $null = Invoke-DevSql $Dev $Database.Name @"
UPDATE dbo.MyWhmsTrialDatabase SET DatabaseIdentity = $(Quote-Sql $Database.Id), WorkspaceId = $(Quote-Sql $Dev.State.Id)
    WHERE WorkspaceId = $(Quote-Sql $Manifest.WorkspaceId) AND DatabaseIdentity = $(Quote-Sql $Manifest.Database.Id);
IF @@ROWCOUNT <> 1 THROW 51005, 'Restored database ownership does not match the backup.', 1;
"@
    Assert-Database $Dev $Database
    Assert-Schema $Dev $Database $Release
    if ((Get-DevBusinessFacts $Dev $Database) -cne $Manifest.Facts) { throw 'Restored business facts do not match the backup checkpoint.' }
    Copy-DevFiles (Join-Path $folder 'upload') $paths.Upload $Manifest.Uploads
    Assert-Inventory $paths.Upload $Manifest.Uploads
}
