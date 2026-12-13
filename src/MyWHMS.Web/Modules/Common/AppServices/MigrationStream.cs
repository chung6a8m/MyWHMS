using FluentMigrator.Runner;
using MyWHMS.Migrations.DefaultDB;
using MyWHMS.Migrations.Postgres;

namespace MyWHMS.AppServices;

/// <summary>Explicit, provider-specific migration discovery before construction or execution.</summary>
public static class MigrationStream
{
    private static readonly HashSet<Type> sharedFoundation =
    [
        typeof(DefaultDB_20141103_1400_Initial),
        typeof(DefaultDB_20141111_1130_Permissions),
        typeof(DefaultDB_20160515_0726_UserPreferences),
        typeof(DefaultDB_20161029_1300_ExceptionLog),
        typeof(DefaultDB_20261105_1200_NormalizedUsernameAndEmail)
    ];

    public static MigrationRunnerConventions CreateConventions(ServerType provider)
    {
        var conventions = new MigrationRunnerConventions
        {
            TypeHasMatchingTags = MigrationTagUtils.CreateMatcher()
        };
        var isMigration = conventions.TypeIsMigration;
        conventions.TypeIsMigration = type => isMigration(type) &&
            (provider == ServerType.Postgres
                ? sharedFoundation.Contains(type) || typeof(PostgresMigration).IsAssignableFrom(type)
                : !typeof(PostgresMigration).IsAssignableFrom(type));
        return conventions;
    }
}
