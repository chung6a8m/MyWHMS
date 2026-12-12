using FluentMigrator.Runner;
using FluentMigrator.Runner.Conventions;
using FluentMigrator.Runner.Infrastructure;
using FluentMigrator.Runner.Initialization;
using FluentMigrator.Runner.Processors;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using System.IO;

namespace MyWHMS.AppServices;

public class DataMigrations(ITypeSource typeSource,
    ISqlConnections sqlConnections,
    IWebHostEnvironment hostEnvironment,
    IOptions<UserEntityOptions> userEntityOptions) : IDataMigrations
{
    private static readonly string[] databaseKeys = [
        DefaultConnectionAttribute.Key,
    ];
    private static readonly Dictionary<string, ServerType> migrationProviders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["System.Data.SqlClient"] = ServerType.SqlServer,
        ["Microsoft.Data.SqlClient"] = ServerType.SqlServer,
        ["Npgsql"] = ServerType.Postgres,
        ["System.Data.SQLite"] = ServerType.Sqlite,
        ["Microsoft.Data.Sqlite"] = ServerType.Sqlite
    };

    private readonly ITypeSource typeSource = typeSource ?? throw new ArgumentNullException(nameof(typeSource));
    private readonly ISqlConnections sqlConnections = sqlConnections ?? throw new ArgumentNullException(nameof(sqlConnections));
    private readonly IWebHostEnvironment hostEnvironment = hostEnvironment ?? throw new ArgumentNullException(nameof(hostEnvironment));

    public void Initialize()
    {
        foreach (var databaseKey in databaseKeys)
        {
            var connection = sqlConnections.TryGetConnectionString(databaseKey) ??
                throw new ArgumentOutOfRangeException(nameof(databaseKey));
            ValidateProvider(connection);
            EnsureDatabase(databaseKey);
            RunMigrations(databaseKey, connection);
        }
    }

    /// <summary>
    /// Automatically creates a database for the template if it doesn't already exists.
    /// You might delete this method to disable auto create functionality.
    /// </summary>
    private void EnsureDatabase(string databaseKey)
    {
        MigrationUtils.EnsureDatabase(databaseKey,
            hostEnvironment.ContentRootPath, sqlConnections);
        MigrationUtils.ClearAllPools(databaseKey, sqlConnections);
    }

    /// <summary>
    /// Adds FluentMigrator services to the service collection for the specified database key and connection string.
    /// </summary>
    /// <param name="collection">Service collection</param>
    /// <param name="databaseKey">Database key</param>
    /// <param name="cs">Connection string</param>
    public IServiceCollection AddMigratorServices(IServiceCollection collection, string databaseKey, IConnectionString cs)
    {
        var provider = ValidateProvider(cs);

        var conventionSet = new DefaultConventionSet(defaultSchemaName: null,
            Path.GetDirectoryName(typeof(DataMigrations).Assembly.Location));

        return collection.AddLogging(lb => lb.AddFluentMigratorConsole())
            .AddFluentMigratorCore()
            .AddSingleton<IConventionSet>(conventionSet)
            .Configure<ProcessorOptions>(options =>
            {
                options.Timeout = TimeSpan.FromSeconds(90);
            })
            .Configure<RunnerOptions>(options =>
            {
                options.Tags = ((sqlConnections as IConnectionKeyFallbacks)?
                    .GetConnectionKeysResolvingTo(databaseKey)?
                    .Select(TargetDBAttribute.GetTag).ToArray()) ?? [TargetDBAttribute.GetTag(databaseKey)];
                // the shared table of the translations of the rows with [SharedLocalization], in each database that has such rows
                if (DataTranslationsMigration.IsNeededIn(databaseKey, typeSource, sqlConnections))
                    options.Tags = [.. options.Tags, DataTranslationsMigration.Tag];
                options.IncludeUntaggedMigrations = databaseKey == DefaultConnectionAttribute.Key;
            })
            .ConfigureRunner(builder =>
            {
                if (provider == ServerType.Sqlite)
                    builder.AddSQLite();
                else if (provider == ServerType.Postgres)
                    builder.AddPostgres();
                else
                    builder.AddSqlServer();

                builder.WithGlobalConnectionString(cs.ConnectionString);
                builder.ScanIn([.. ((IGetAssemblies)typeSource).GetAssemblies()]).For.Migrations();

                // match migrations by dimensioned tags, e.g. db:Default, instead of the flat tag set
                builder.WithRunnerConventions(new MigrationRunnerConventions()
                {
                    TypeHasMatchingTags = MigrationTagUtils.CreateMatcher()
                });
            })
            .Configure<UserEntityOptions>(options => options.AssignFrom(userEntityOptions));
    }

    private static ServerType ValidateProvider(IConnectionString connection)
    {
        if (!migrationProviders.TryGetValue(connection.ProviderName ?? "", out var provider) ||
            connection.Dialect.ServerType != provider.ToString())
            throw new NotSupportedException(
                "Unsupported migration provider or dialect. Configure a matching SQL Server, PostgreSQL, or SQLite provider and dialect.");
        return provider;
    }

    private void RunMigrations(string databaseKey, IConnectionString connection)
    {
        using var serviceProvider = AddMigratorServices(new ServiceCollection(), databaseKey, connection)
            .BuildServiceProvider();
        try
        {
            using var scope = serviceProvider.CreateScope();
            var runner = scope.ServiceProvider.GetRequiredService<IMigrationRunner>();
            runner.MigrateUp();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Error executing migration!", ex);
        }
    }
}
