using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_2300)]
public sealed class DefaultDB_20261207_2300_PersonalProfiles : Migration
{
    public override void Up() => Execute.Sql("""
        CREATE TABLE dbo.PersonalProfile (
            UserId int NOT NULL CONSTRAINT PK_PersonalProfile PRIMARY KEY
                CONSTRAINT FK_PersonalProfile_User REFERENCES dbo.Users(UserId) ON DELETE CASCADE,
            FirstName nvarchar(100) NULL,
            LastName nvarchar(100) NULL,
            CompanyLabel nvarchar(200) NULL,
            Avatar varbinary(max) NULL,
            AvatarMediaType varchar(10) NULL,
            CONSTRAINT CK_PersonalProfile_Name CHECK (
                (FirstName IS NULL AND LastName IS NULL AND CompanyLabel IS NULL)
                OR (FirstName IS NOT NULL AND LastName IS NOT NULL AND LEN(FirstName) > 0 AND LEN(LastName) > 0)
            ),
            CONSTRAINT CK_PersonalProfile_Avatar CHECK (
                (Avatar IS NULL AND AvatarMediaType IS NULL)
                OR (Avatar IS NOT NULL AND AvatarMediaType IS NOT NULL
                    AND AvatarMediaType IN ('image/png', 'image/jpeg') AND DATALENGTH(Avatar) BETWEEN 1 AND 2097152)
            )
        );
        """);

    public override void Down() => throw new NotSupportedException("Personal profile migrations are forward only.");
}
