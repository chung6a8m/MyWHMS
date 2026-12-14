using FluentMigrator;
using MyWHMS.AppServices;
using System.Data;

namespace MyWHMS.Migrations.Postgres;

[DefaultDB, MigrationKey(20261213_0200)]
public sealed class PostgresDB_20261213_0200_WarehouseAccess : PostgresMigration
{
    public override void Up()
    {
        Execute.WithConnection((connection, _) => PostgresSchemaContract.ValidateUnicodeEnvironment(connection));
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
        Execute.Sql("""
            CREATE UNIQUE INDEX "UX_UserWarehouseGrant_UserId_WarehouseId"
                ON dbo."UserWarehouseGrant" ("UserId", "WarehouseId") NULLS NOT DISTINCT;
            ALTER TABLE dbo."UserWarehouseGrant" ADD CONSTRAINT "CK_UserWarehouseGrant_Scope" CHECK (
                ("AllWarehouses" AND "WarehouseId" IS NULL) OR
                (NOT "AllWarehouses" AND "WarehouseId" IS NOT NULL));
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve PostgreSQL warehouse grants.");
}
