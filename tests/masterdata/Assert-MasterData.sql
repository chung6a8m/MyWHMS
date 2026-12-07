SET NOCOUNT ON;

DECLARE @Tables TABLE (Name sysname PRIMARY KEY);
INSERT INTO @Tables VALUES
    (N'Warehouse'), (N'UnitMeasure'), (N'ProductGroup'), (N'CustomerGroup'),
    (N'CustomerCategory'), (N'VendorGroup'), (N'VendorCategory'), (N'Product'),
    (N'ProductUnitConversion'), (N'Customer'), (N'Vendor'), (N'CustomerContact'),
    (N'VendorContact'), (N'Tax'), (N'CompanySettings'), (N'NumberSequence');

IF EXISTS (
    SELECT 1 FROM @Tables e
    WHERE OBJECT_ID(N'dbo.' + QUOTENAME(e.Name), N'U') IS NULL
)
    THROW 51010, 'A master data table is missing.', 1;

IF EXISTS (
    SELECT 1 FROM @Tables e
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.indexes i
        JOIN sys.index_columns k ON k.object_id = i.object_id AND k.index_id = i.index_id
        JOIN sys.columns c ON c.object_id = k.object_id AND c.column_id = k.column_id
        WHERE i.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(e.Name)) AND i.is_primary_key = 1
            AND k.key_ordinal = 1 AND c.name = N'Id' AND TYPE_NAME(c.user_type_id) = N'int'
            AND c.is_identity = 1 AND c.is_nullable = 0
            AND NOT EXISTS (
                SELECT 1 FROM sys.index_columns tail
                WHERE tail.object_id = i.object_id AND tail.index_id = i.index_id AND tail.key_ordinal > 1
            )
    )
)
    THROW 51011, 'A master data table lacks its integer identity primary key.', 1;
GO

DECLARE @Columns TABLE (
    TableName sysname, ColumnName sysname, TypeName sysname,
    MaxLength smallint, ExpectedPrecision tinyint, ExpectedScale tinyint, IsNullable bit
);
INSERT INTO @Columns VALUES
    (N'Product', N'Number', N'varchar', 32, NULL, NULL, 0),
    (N'Product', N'Physical', N'bit', NULL, NULL, NULL, 0),
    (N'Product', N'UnitPrice', N'decimal', NULL, 19, 6, 0),
    (N'Product', N'BaseUnitMeasureId', N'int', NULL, NULL, NULL, 0),
    (N'Product', N'ProductGroupId', N'int', NULL, NULL, NULL, 0),
    (N'ProductUnitConversion', N'Factor', N'decimal', NULL, 19, 9, 0),
    (N'ProductUnitConversion', N'ProductId', N'int', NULL, NULL, NULL, 0),
    (N'ProductUnitConversion', N'UnitMeasureId', N'int', NULL, NULL, NULL, 0),
    (N'CustomerContact', N'CustomerId', N'int', NULL, NULL, NULL, 1),
    (N'VendorContact', N'VendorId', N'int', NULL, NULL, NULL, 1),
    (N'Tax', N'Percentage', N'decimal', NULL, 9, 6, 0),
    (N'CompanySettings', N'BaseCurrency', N'char', 3, NULL, NULL, 0),
    (N'CompanySettings', N'DisplayDecimals', N'smallint', NULL, NULL, NULL, 0),
    (N'CompanySettings', N'BusinessTimeZone', N'nvarchar', 200, NULL, NULL, 0),
    (N'NumberSequence', N'SequenceKey', N'varchar', 40, NULL, NULL, 0),
    (N'NumberSequence', N'Prefix', N'varchar', 8, NULL, NULL, 0),
    (N'NumberSequence', N'LastValue', N'int', NULL, NULL, NULL, 0);

INSERT INTO @Columns
SELECT t.name, expected.ColumnName, N'nvarchar', expected.MaxLength, NULL, NULL, expected.IsNullable
FROM sys.tables t
CROSS JOIN (VALUES (N'Name', 240, 0), (N'Description', 1000, 1)) expected(ColumnName, MaxLength, IsNullable)
WHERE SCHEMA_NAME(t.schema_id) = N'dbo'
    AND t.name IN (N'Warehouse', N'UnitMeasure', N'ProductGroup', N'CustomerGroup', N'CustomerCategory',
        N'VendorGroup', N'VendorCategory', N'Product', N'Customer', N'Vendor', N'CustomerContact',
        N'VendorContact', N'Tax', N'CompanySettings');

INSERT INTO @Columns
SELECT t.TableName, N'Number', N'varchar', 32, NULL, NULL, 0
FROM (VALUES (N'Customer'), (N'Vendor'), (N'CustomerContact'), (N'VendorContact')) t(TableName);

IF EXISTS (
    SELECT 1 FROM @Columns e
    LEFT JOIN sys.columns c ON c.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(e.TableName))
        AND c.name = e.ColumnName
    WHERE c.column_id IS NULL OR TYPE_NAME(c.user_type_id) <> e.TypeName
        OR (e.MaxLength IS NOT NULL AND c.max_length <> e.MaxLength)
        OR (e.ExpectedPrecision IS NOT NULL AND c.precision <> e.ExpectedPrecision)
        OR (e.ExpectedScale IS NOT NULL AND c.scale <> e.ExpectedScale)
        OR c.is_nullable <> e.IsNullable
)
    THROW 51012, 'Master data column types, precision or nullability differ from expectations.', 1;

DECLARE @Keys TABLE (TableName sysname, KeyColumns nvarchar(250));
INSERT INTO @Keys VALUES
    (N'Warehouse', N'Name'), (N'UnitMeasure', N'Name'), (N'ProductGroup', N'Name'),
    (N'CustomerGroup', N'Name'), (N'CustomerCategory', N'Name'), (N'VendorGroup', N'Name'),
    (N'VendorCategory', N'Name'), (N'Tax', N'Name'), (N'Product', N'Number'),
    (N'Customer', N'Number'), (N'Vendor', N'Number'), (N'CustomerContact', N'Number'),
    (N'VendorContact', N'Number'), (N'NumberSequence', N'SequenceKey'), (N'NumberSequence', N'Prefix'),
    (N'ProductUnitConversion', N'ProductId,UnitMeasureId');

IF EXISTS (
    SELECT 1 FROM @Keys e
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.indexes i
        JOIN sys.index_columns k ON k.object_id = i.object_id AND k.index_id = i.index_id
        JOIN sys.columns c ON c.object_id = k.object_id AND c.column_id = k.column_id
        WHERE i.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(e.TableName))
            AND i.is_unique = 1 AND i.has_filter = 0 AND i.is_disabled = 0 AND k.key_ordinal > 0
        GROUP BY i.object_id, i.index_id
        HAVING STRING_AGG(c.name, N',') WITHIN GROUP (ORDER BY k.key_ordinal) = e.KeyColumns
    )
)
    THROW 51013, 'A master data key lacks an unfiltered unique index.', 1;

DECLARE @Links TABLE (TableName sysname, ColumnName sysname, ReferencesTable sysname);
INSERT INTO @Links VALUES
    (N'Product', N'BaseUnitMeasureId', N'UnitMeasure'), (N'Product', N'ProductGroupId', N'ProductGroup'),
    (N'ProductUnitConversion', N'ProductId', N'Product'), (N'ProductUnitConversion', N'UnitMeasureId', N'UnitMeasure'),
    (N'Customer', N'CustomerGroupId', N'CustomerGroup'), (N'Customer', N'CustomerCategoryId', N'CustomerCategory'),
    (N'Vendor', N'VendorGroupId', N'VendorGroup'), (N'Vendor', N'VendorCategoryId', N'VendorCategory'),
    (N'CustomerContact', N'CustomerId', N'Customer'), (N'VendorContact', N'VendorId', N'Vendor');

IF EXISTS (
    SELECT 1 FROM @Links e
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys f
        JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
        JOIN sys.columns pc ON pc.object_id = k.parent_object_id AND pc.column_id = k.parent_column_id
        JOIN sys.columns rc ON rc.object_id = k.referenced_object_id AND rc.column_id = k.referenced_column_id
        WHERE f.parent_object_id = OBJECT_ID(N'dbo.' + QUOTENAME(e.TableName))
            AND f.referenced_object_id = OBJECT_ID(N'dbo.' + QUOTENAME(e.ReferencesTable))
            AND pc.name = e.ColumnName AND rc.name = N'Id' AND f.delete_referential_action = 0
            AND f.is_disabled = 0 AND f.is_not_trusted = 0
    )
)
    THROW 51014, 'A referenced master data key lacks a trusted delete-restrict foreign key.', 1;

IF (SELECT COUNT(*) FROM dbo.VersionInfo WHERE [Version] = 20261207010000) <> 1
    THROW 51015, 'The master data migration must occur once in the migration history.', 1;

IF (SELECT COUNT(*) FROM dbo.CompanySettings) <> 1 OR NOT EXISTS (
    SELECT 1 FROM dbo.CompanySettings
    WHERE Id = 1 AND Name = N'MyWHMS' AND BaseCurrency = 'VND'
        AND DisplayDecimals = 0 AND BusinessTimeZone = N'Asia/Ho_Chi_Minh'
)
    THROW 51016, 'Company settings defaults differ from expectations.', 1;

DECLARE @Sequences TABLE (SequenceKey varchar(40), Prefix varchar(8), LastValue int);
INSERT INTO @Sequences VALUES
    ('Product', 'PRD', 0), ('Customer', 'CST', 0), ('Vendor', 'VND', 0),
    ('CustomerContact', 'CC', 0), ('VendorContact', 'VC', 0);
IF EXISTS (SELECT 1 FROM dbo.VersionInfo WHERE [Version] = 20261207100000)
    INSERT INTO @Sequences VALUES ('PurchaseOrder', 'PO', 0), ('PurchaseReceipt', 'GR', 0);
IF EXISTS (SELECT 1 FROM dbo.VersionInfo WHERE [Version] = 20261207110000)
    INSERT INTO @Sequences VALUES ('SalesOrder', 'SO', 0), ('SalesDelivery', 'DO', 0);
IF EXISTS (SELECT 1 FROM dbo.VersionInfo WHERE [Version] = 20261207140000)
    INSERT INTO @Sequences VALUES ('WarehouseTransfer', 'TR', 0);
IF EXISTS (SELECT 1 FROM dbo.VersionInfo WHERE [Version] = 20261207160000)
    INSERT INTO @Sequences VALUES ('PositiveAdjustment', 'PADJ', 0), ('NegativeAdjustment', 'NADJ', 0), ('Scrapping', 'SCR', 0);
IF EXISTS (SELECT 1 FROM dbo.VersionInfo WHERE [Version] = 20261207180000)
    INSERT INTO @Sequences VALUES ('StockCount', 'CNT', 0);
IF EXISTS (SELECT 1 FROM dbo.VersionInfo WHERE [Version] = 20261207200000)
    INSERT INTO @Sequences VALUES ('CommercialReturn', 'RET', 0);

IF EXISTS (SELECT SequenceKey, Prefix, LastValue FROM @Sequences EXCEPT SELECT SequenceKey, Prefix, LastValue FROM dbo.NumberSequence)
OR EXISTS (SELECT SequenceKey, Prefix, LastValue FROM dbo.NumberSequence EXCEPT SELECT SequenceKey, Prefix, LastValue FROM @Sequences)
    THROW 51017, 'Number sequence defaults differ from expectations.', 1;

DECLARE @Checks TABLE (TableName sysname, ConstraintName sysname);
INSERT INTO @Checks VALUES
    (N'Product', N'CK_Product_UnitPrice'), (N'ProductUnitConversion', N'CK_ProductUnitConversion_Factor'),
    (N'Tax', N'CK_Tax_Percentage'), (N'CompanySettings', N'CK_CompanySettings_Singleton'),
    (N'CompanySettings', N'CK_CompanySettings_DisplayDecimals'), (N'NumberSequence', N'CK_NumberSequence_Prefix'),
    (N'NumberSequence', N'CK_NumberSequence_LastValue');

IF EXISTS (
    SELECT 1 FROM @Checks e
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.check_constraints c
        WHERE c.parent_object_id = OBJECT_ID(N'dbo.' + QUOTENAME(e.TableName)) AND c.name = e.ConstraintName
            AND c.is_disabled = 0 AND c.is_not_trusted = 0
    )
)
    THROW 51018, 'A master data validation check is missing or disabled.', 1;

PRINT 'Master data tables, identity keys, SQL types, uniqueness, references, checks, version and seed rows match expectations.';
