using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0000)]
public sealed class DefaultDB_20261207_0000_FoundationProbe : Migration
{
    public override void Up()
    {
        Create.Table("FoundationProbe")
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("Label").AsString(80).NotNullable();
    }

    public override void Down()
    {
        Delete.Table("FoundationProbe");
    }
}
