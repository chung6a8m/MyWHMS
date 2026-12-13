using Npgsql;

namespace MyWHMS.AppServices;

/// <summary>Retained provider/dialect pairs and actual PostgreSQL schema settings.</summary>
public static class DatabaseProviderPolicy
{
    private static readonly Dictionary<string, ServerType> providers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["System.Data.SqlClient"] = ServerType.SqlServer,
        ["Microsoft.Data.SqlClient"] = ServerType.SqlServer,
        ["Npgsql"] = ServerType.Postgres,
        ["System.Data.SQLite"] = ServerType.Sqlite,
        ["Microsoft.Data.Sqlite"] = ServerType.Sqlite
    };

    public static ServerType ValidateProvider(IConnectionString connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (!providers.TryGetValue(connection.ProviderName ?? "", out var provider) ||
            connection.Dialect.ServerType != provider.ToString())
            throw new NotSupportedException(
                "Unsupported migration provider or dialect. Configure a matching SQL Server, PostgreSQL, or SQLite provider and dialect.");
        return provider;
    }

    // Registration-only probes do not call this: their connection strings need not be usable.
    // Actual initialization must validate before EnsureDatabase accesses a provider factory.
    public static void ValidateConnectionSettings(IConnectionString connection)
    {
        if (ValidateProvider(connection) != ServerType.Postgres)
            return;

        var settings = new NpgsqlConnectionStringBuilder(connection.ConnectionString);
        if (!string.Equals(settings.SearchPath?.Trim(), "dbo", StringComparison.Ordinal) ||
            settings.Options?.Contains("search_path", StringComparison.OrdinalIgnoreCase) == true)
            throw new NotSupportedException(
                "PostgreSQL requires Search Path=dbo with no search_path override so migrations and application tables use the same schema.");
    }
}
