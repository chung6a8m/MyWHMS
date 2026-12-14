using FluentMigrator;
using MyWHMS.AppServices;

namespace MyWHMS.Migrations.Postgres;

[DefaultDB, MigrationKey(20261213_0100)]
public sealed class PostgresDB_20261213_0100_MasterData : PostgresMigration
{
    private const string SchemaName = "dbo";

    public override void Up()
    {
        Execute.WithConnection((connection, _) => PostgresSchemaContract.ValidateUnicodeEnvironment(connection));
        Execute.Sql("""
            CREATE FUNCTION dbo."CatalogNameKey"(input_name text) RETURNS text
            LANGUAGE sql IMMUTABLE STRICT PARALLEL SAFE
            RETURN pg_catalog.normalize(
                pg_catalog.casefold(
                    pg_catalog.normalize(
                        pg_catalog.btrim(input_name,
                            U&'\0009\000A\000B\000C\000D\0020\0085\00A0\1680\2000\2001\2002\2003\2004\2005\2006\2007\2008\2009\200A\2028\2029\202F\205F\3000'),
                        'NFD') COLLATE pg_catalog.pg_unicode_fast),
                'NFC');
            """);
        foreach (var table in new[]
        {
            "Warehouse", "UnitMeasure", "ProductGroup", "CustomerGroup",
            "CustomerCategory", "VendorGroup", "VendorCategory"
        })
        {
            Create.Table(table).InSchema(SchemaName)
                .WithColumn("Id").AsInt32().IdentityKey(this)
                .WithColumn("Name").AsString(120).NotNullable()
                .WithColumn("Description").AsString(500).Nullable();
            UniqueName(table);
        }
        Create.Table("Product").InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("Number").AsAnsiString(32).NotNullable()
            .WithColumn("Name").AsString(120).NotNullable()
            .WithColumn("Description").AsString(500).Nullable()
            .WithColumn("Physical").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("UnitPrice").AsDecimal(19, 6).NotNullable().WithDefaultValue(0)
            .WithColumn("BaseUnitMeasureId").AsInt32().NotNullable()
            .WithColumn("ProductGroupId").AsInt32().NotNullable();
        Unique("Product", "Number");
        Reference("Product", "BaseUnitMeasureId", "UnitMeasure");
        Reference("Product", "ProductGroupId", "ProductGroup");
        Check("Product", "UnitPrice", "\"UnitPrice\" >= 0 AND \"UnitPrice\" <> 'NaN'::numeric");

        Create.Table("ProductUnitConversion").InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("ProductId").AsInt32().NotNullable()
            .WithColumn("UnitMeasureId").AsInt32().NotNullable()
            .WithColumn("Factor").AsDecimal(19, 9).NotNullable();
        Reference("ProductUnitConversion", "ProductId", "Product");
        Reference("ProductUnitConversion", "UnitMeasureId", "UnitMeasure");
        Create.Index("UX_ProductUnitConversion_ProductId_UnitMeasureId")
            .OnTable("ProductUnitConversion").InSchema(SchemaName)
            .OnColumn("ProductId").Ascending().OnColumn("UnitMeasureId").Ascending()
            .WithOptions().Unique();
        Check("ProductUnitConversion", "Factor", "\"Factor\" > 0 AND \"Factor\" <> 'NaN'::numeric");
        CreateParty("Customer");
        CreateParty("Vendor");

        Create.Table("Tax").InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("Name").AsString(120).NotNullable()
            .WithColumn("Description").AsString(500).Nullable()
            .WithColumn("Percentage").AsDecimal(9, 6).NotNullable();
        UniqueName("Tax");
        Check("Tax", "Percentage", "\"Percentage\" >= 0 AND \"Percentage\" <= 100");

        Create.Table("CompanySettings").InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("Name").AsString(120).NotNullable()
            .WithColumn("Description").AsString(500).Nullable()
            .WithColumn("BaseCurrency").AsFixedLengthAnsiString(3).NotNullable().WithDefaultValue("VND")
            .WithColumn("DisplayDecimals").AsInt16().NotNullable().WithDefaultValue(0)
            .WithColumn("BusinessTimeZone").AsString(100).NotNullable().WithDefaultValue("Asia/Ho_Chi_Minh")
            .WithColumn("Street").AsString(250).Nullable()
            .WithColumn("City").AsString(100).Nullable()
            .WithColumn("State").AsString(100).Nullable()
            .WithColumn("ZipCode").AsString(30).Nullable()
            .WithColumn("Country").AsString(100).Nullable()
            .WithColumn("PhoneNumber").AsString(40).Nullable()
            .WithColumn("FaxNumber").AsString(40).Nullable()
            .WithColumn("EmailAddress").AsString(254).Nullable()
            .WithColumn("Website").AsString(254).Nullable();
        Check("CompanySettings", "Singleton", "\"Id\" = 1");
        Check("CompanySettings", "DisplayDecimals", "\"DisplayDecimals\" >= 0 AND \"DisplayDecimals\" <= 6");
        Insert.IntoTable("CompanySettings").InSchema(SchemaName).Row(new { Name = "MyWHMS" });

        Create.Table("NumberSequence").InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("SequenceKey").AsAnsiString(40).NotNullable()
            .WithColumn("Prefix").AsAnsiString(8).NotNullable()
            .WithColumn("LastValue").AsInt32().NotNullable();
        Unique("NumberSequence", "SequenceKey");
        Unique("NumberSequence", "Prefix");
        Check("NumberSequence", "Prefix", "\"Prefix\" COLLATE pg_catalog.\"C\" ~ '^[A-Z]+$'::text");
        Check("NumberSequence", "LastValue", "\"LastValue\" >= 0");
        Insert.IntoTable("NumberSequence").InSchema(SchemaName)
            .Row(new { SequenceKey = "Product", Prefix = "PRD", LastValue = 0 })
            .Row(new { SequenceKey = "Customer", Prefix = "CST", LastValue = 0 })
            .Row(new { SequenceKey = "Vendor", Prefix = "VND", LastValue = 0 })
            .Row(new { SequenceKey = "CustomerContact", Prefix = "CC", LastValue = 0 })
            .Row(new { SequenceKey = "VendorContact", Prefix = "VC", LastValue = 0 });
    }

    private void CreateParty(string table)
    {
        Create.Table(table).InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("Number").AsAnsiString(32).NotNullable()
            .WithColumn("Name").AsString(120).NotNullable()
            .WithColumn("Description").AsString(500).Nullable()
            .WithColumn("Street").AsString(250).NotNullable()
            .WithColumn("City").AsString(100).NotNullable()
            .WithColumn("State").AsString(100).NotNullable()
            .WithColumn("ZipCode").AsString(30).NotNullable()
            .WithColumn("Country").AsString(100).Nullable()
            .WithColumn("PhoneNumber").AsString(40).NotNullable()
            .WithColumn("FaxNumber").AsString(40).Nullable()
            .WithColumn("EmailAddress").AsString(254).NotNullable()
            .WithColumn("Website").AsString(254).Nullable()
            .WithColumn("WhatsApp").AsString(254).Nullable()
            .WithColumn("LinkedIn").AsString(254).Nullable()
            .WithColumn("Facebook").AsString(254).Nullable()
            .WithColumn("Instagram").AsString(254).Nullable()
            .WithColumn("TwitterX").AsString(254).Nullable()
            .WithColumn("TikTok").AsString(254).Nullable()
            .WithColumn(table + "GroupId").AsInt32().NotNullable()
            .WithColumn(table + "CategoryId").AsInt32().NotNullable();
        Unique(table, "Number");
        Reference(table, table + "GroupId", table + "Group");
        Reference(table, table + "CategoryId", table + "Category");

        var contact = table + "Contact";
        Create.Table(contact).InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("Number").AsAnsiString(32).NotNullable()
            .WithColumn("Name").AsString(120).NotNullable()
            .WithColumn("Description").AsString(500).Nullable()
            .WithColumn("JobTitle").AsString(120).NotNullable()
            .WithColumn("PhoneNumber").AsString(40).NotNullable()
            .WithColumn("EmailAddress").AsString(254).NotNullable()
            .WithColumn(table + "Id").AsInt32().Nullable();
        Unique(contact, "Number");
        Reference(contact, table + "Id", table);
    }

    private void UniqueName(string table) => Execute.Sql(
        $"CREATE UNIQUE INDEX \"UX_{table}_Name\" ON dbo.\"{table}\" ((dbo.\"CatalogNameKey\"(\"Name\") COLLATE pg_catalog.\"C\"));");

    private void Unique(string table, string column) => Create.Index($"UX_{table}_{column}")
        .OnTable(table).InSchema(SchemaName).OnColumn(column).Ascending().WithOptions().Unique();

    private void Reference(string table, string column, string target) => Create.ForeignKey($"FK_{table}_{column}")
        .FromTable(table).InSchema(SchemaName).ForeignColumn(column)
        .ToTable(target).InSchema(SchemaName).PrimaryColumn("Id");

    private void Check(string table, string name, string predicate) => Execute.Sql(
        $"ALTER TABLE dbo.\"{table}\" ADD CONSTRAINT \"CK_{table}_{name}\" CHECK ({predicate});");

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve PostgreSQL master data.");
}
