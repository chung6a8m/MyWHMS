using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0100)]
public sealed class DefaultDB_20261207_0100_MasterData : Migration
{
    private const string SchemaName = "dbo";

    public override void Up()
    {
        foreach (var table in new[]
        {
            "Warehouse", "UnitMeasure", "ProductGroup", "CustomerGroup", "CustomerCategory",
            "VendorGroup", "VendorCategory"
        })
        {
            Create.Table(table).InSchema(SchemaName)
                .WithColumn("Id").AsInt32().IdentityKey(this)
                .WithColumn("Name").AsString(120).NotNullable()
                .WithColumn("Description").AsString(500).Nullable();
            Unique(table, "Name");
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
        Check("Product", "UnitPrice", "UnitPrice >= 0");

        Create.Table("ProductUnitConversion").InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("ProductId").AsInt32().NotNullable()
            .WithColumn("UnitMeasureId").AsInt32().NotNullable()
            .WithColumn("Factor").AsDecimal(19, 9).NotNullable();
        Reference("ProductUnitConversion", "ProductId", "Product");
        Reference("ProductUnitConversion", "UnitMeasureId", "UnitMeasure");
        Create.Index("UX_ProductUnitConversion_ProductId_UnitMeasureId")
            .OnTable("ProductUnitConversion").InSchema(SchemaName)
            .OnColumn("ProductId").Ascending()
            .OnColumn("UnitMeasureId").Ascending()
            .WithOptions().Unique();
        Check("ProductUnitConversion", "Factor", "Factor > 0");

        CreateParty("Customer");
        CreateParty("Vendor");

        Create.Table("Tax").InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("Name").AsString(120).NotNullable()
            .WithColumn("Description").AsString(500).Nullable()
            .WithColumn("Percentage").AsDecimal(9, 6).NotNullable();
        Unique("Tax", "Name");
        Check("Tax", "Percentage", "Percentage BETWEEN 0 AND 100");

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
        Check("CompanySettings", "Singleton", "Id = 1");
        Check("CompanySettings", "DisplayDecimals", "DisplayDecimals BETWEEN 0 AND 6");
        Insert.IntoTable("CompanySettings").InSchema(SchemaName).Row(new { Name = "MyWHMS" });

        Create.Table("NumberSequence").InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("SequenceKey").AsAnsiString(40).NotNullable()
            .WithColumn("Prefix").AsAnsiString(8).NotNullable()
            .WithColumn("LastValue").AsInt32().NotNullable();
        Unique("NumberSequence", "SequenceKey");
        Unique("NumberSequence", "Prefix");
        Check("NumberSequence", "Prefix", "LEN(Prefix) > 0 AND DATALENGTH(Prefix) = LEN(Prefix) AND Prefix COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^A-Z]%'");
        Check("NumberSequence", "LastValue", "LastValue >= 0");
        Insert.IntoTable("NumberSequence").InSchema(SchemaName)
            .Row(new { SequenceKey = "Product", Prefix = "PRD", LastValue = 0 })
            .Row(new { SequenceKey = "Customer", Prefix = "CST", LastValue = 0 })
            .Row(new { SequenceKey = "Vendor", Prefix = "VND", LastValue = 0 })
            .Row(new { SequenceKey = "CustomerContact", Prefix = "CC", LastValue = 0 })
            .Row(new { SequenceKey = "VendorContact", Prefix = "VC", LastValue = 0 });
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve master data.");

    private void CreateParty(string table)
    {
        string group = $"{table}Group";
        string category = $"{table}Category";
        string contact = $"{table}Contact";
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
            .WithColumn($"{group}Id").AsInt32().NotNullable()
            .WithColumn($"{category}Id").AsInt32().NotNullable();
        Unique(table, "Number");
        Reference(table, $"{group}Id", group);
        Reference(table, $"{category}Id", category);

        Create.Table(contact).InSchema(SchemaName)
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("Number").AsAnsiString(32).NotNullable()
            .WithColumn("Name").AsString(120).NotNullable()
            .WithColumn("Description").AsString(500).Nullable()
            .WithColumn("JobTitle").AsString(120).NotNullable()
            .WithColumn("PhoneNumber").AsString(40).NotNullable()
            .WithColumn("EmailAddress").AsString(254).NotNullable()
            .WithColumn($"{table}Id").AsInt32().Nullable();
        Unique(contact, "Number");
        Reference(contact, $"{table}Id", table);
    }

    private void Unique(string table, string column) => Create.Index($"UX_{table}_{column}")
        .OnTable(table).InSchema(SchemaName).OnColumn(column).Ascending().WithOptions().Unique();

    private void Reference(string table, string column, string target) => Create.ForeignKey($"FK_{table}_{column}")
        .FromTable(table).InSchema(SchemaName).ForeignColumn(column)
        .ToTable(target).InSchema(SchemaName).PrimaryColumn("Id");

    private void Check(string table, string name, string condition) => Execute.Sql(
        $"ALTER TABLE [{SchemaName}].[{table}] ADD CONSTRAINT [CK_{table}_{name}] CHECK ({condition});");
}
