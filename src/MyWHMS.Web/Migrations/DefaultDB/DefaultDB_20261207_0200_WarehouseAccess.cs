using FluentMigrator;
using System.Data;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0200)]
public sealed class DefaultDB_20261207_0200_WarehouseAccess : Migration
{
    public override void Up()
    {
        Create.Table("UserWarehouseGrant").InSchema("dbo")
            .WithColumn("Id").AsInt32().IdentityKey(this)
            .WithColumn("UserId").AsInt32().NotNullable()
            .WithColumn("WarehouseId").AsInt32().Nullable()
            .WithColumn("AllWarehouses").AsBoolean().NotNullable().WithDefaultValue(false);

        Create.ForeignKey("FK_UserWarehouseGrant_UserId")
            .FromTable("UserWarehouseGrant").InSchema("dbo").ForeignColumn("UserId")
            .ToTable("Users").InSchema("dbo").PrimaryColumn("UserId").OnDelete(Rule.Cascade);

        Create.ForeignKey("FK_UserWarehouseGrant_WarehouseId")
            .FromTable("UserWarehouseGrant").InSchema("dbo").ForeignColumn("WarehouseId")
            .ToTable("Warehouse").InSchema("dbo").PrimaryColumn("Id");

        Create.Index("UX_UserWarehouseGrant_UserId_WarehouseId")
            .OnTable("UserWarehouseGrant").InSchema("dbo")
            .OnColumn("UserId").Ascending().OnColumn("WarehouseId").Ascending()
            .WithOptions().Unique();

        Execute.Sql("""
            ALTER TABLE dbo.UserWarehouseGrant
            ADD CONSTRAINT CK_UserWarehouseGrant_Scope CHECK (
                (AllWarehouses = 1 AND WarehouseId IS NULL) OR
                (AllWarehouses = 0 AND WarehouseId IS NOT NULL)
            );
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve warehouse grants.");
}
