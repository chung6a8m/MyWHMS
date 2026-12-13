using System.Diagnostics;
using System.Data;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using FluentMigrator.Runner;
using ImageMagick;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWHMS.Administration;
using MyWHMS.AppServices;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Extensions;
using SkiaSharp;

internal sealed class RuntimeFixture(string receiptPath, string sqlTarget, bool laptop = false, bool historical = false)
{
    private static readonly long[] BaselineVersions = [20141103140000, 20141111113000, 20160515072600, 20161029130000];
    // Independent, reviewed migration oracle: update with every DefaultDB migration.
    // Do not derive expected versions from the assembly or the database under test.
    private static readonly long[] ExpectedVersions =
    [
        .. BaselineVersions, 20261105120000,
        20261207010000, 20261207020000, 20261207030000, 20261207040000,
        20261207050000, 20261207060000, 20261207070000, 20261207080000,
        20261207090000, 20261207100000, 20261207110000, 20261207120000,
        20261207130000, 20261207140000, 20261207150000, 20261207160000,
        20261207170000, 20261207180000, 20261207190000, 20261207200000,
        20261207210000, 20261207220000, 20261207230000
    ];
    private static readonly string[] FoundationalTables =
        ["Exceptions", "Languages", "RolePermissions", "Roles", "UserPermissions", "UserPreferences", "UserRoles", "Users"];
    private static readonly ColumnEntry[] NormalizedColumns =
        [new("NormalizedEmail", "nvarchar", 200, true), new("NormalizedUsername", "nvarchar", 200, false)];
    private static readonly IndexKey[] NormalizedIndexes =
        [new("IX_Users_NormalizedEmail", "NormalizedEmail", 1, false, false, false),
         new("IX_Users_NormalizedUsername", "NormalizedUsername", 1, true, false, false)];
    private const string LoginPath = "/Account/Login";
    private const string LoginModule = "/esm/Modules/Membership/Account/Login/LoginPage.js";
    private const string PreviousUser = "LegacyFixture";
    private const string PreviousEmail = "Legacy.Fixture@Example.Invalid";
    private const string PreviousDisplayName = "Smoke upgrade fixture";
    private const string FixtureDate = "2020-01-02T03:04:05";
    private readonly string runId = "MyWHMSSmoke_" + Guid.NewGuid().ToString("N")[..20];
    private readonly Receipt receipt = new();
    private readonly List<string> databases = [];
    private SqlConnectionStringBuilder master = null!;
    private string phase = "SQL connection setup";
    private bool localDbCreated;

    public static async Task<int> Main(string[] args)
    {
        if (args is [var report, "--providers"])
        {
            var fixture = new RuntimeFixture(report, "");
            try
            {
                fixture.CheckMigrationProviders();
                fixture.receipt.Status = "passed";
                return 0;
            }
            finally { fixture.SaveReceipt(); }
        }
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var options = args.Skip(2).ToArray();
        return await new RuntimeFixture(args[0], args[1], options.Contains("--laptop-win-x64"),
            options.Contains("--historical")).Run(timeout.Token);
    }

    private void CheckMigrationProviders()
    {
        using var host = MyWHMS.Program.CreateHostBuilder(["--contentRoot", Directory.GetCurrentDirectory()]).Build();
        var services = host.Services;
        var sql = new ProviderProbe();
        var migrations = new DataMigrations(services.GetRequiredService<ITypeSource>(), sql,
            services.GetRequiredService<IWebHostEnvironment>(), services.GetRequiredService<IOptions<UserEntityOptions>>());
        foreach (var (dialect, provider, runner) in new (ISqlDialect, string, string)[]
        {
            (SqlServer2000Dialect.Instance, "System.Data.SqlClient", "SqlServer"),
            (SqlServer2005Dialect.Instance, "System.Data.SqlClient", "SqlServer"),
            (SqlServer2008Dialect.Instance, "Microsoft.Data.SqlClient", "SqlServer"),
            (SqlServer2012Dialect.Instance, "Microsoft.Data.SqlClient", "SqlServer"),
            (PostgresDialect.Instance, "Npgsql", "Postgres"),
            (SqliteDialect.Instance, "Microsoft.Data.Sqlite", "SQLite"),
            (SqliteDialect.Instance, "System.Data.SQLite", "SQLite"),
        })
        {
            sql.Connection = new ConnectionStringInfo("Default", "fixture-only", provider, dialect);
            var registration = migrations.AddMigratorServices(new ServiceCollection(), "Default", sql.Connection);
            Check($"{provider} with {dialect.GetType().Name} registers the {runner} runner",
                registration.Any(item => !item.IsKeyedService &&
                    item.ImplementationType?.Assembly.GetName().Name == "FluentMigrator.Runner." + runner));
        }

        foreach (var (dialect, provider) in new (ISqlDialect, string)[]
        {
            (FirebirdDialect.Instance, "FirebirdSql.Data.FirebirdClient"),
            (MySqlDialect.Instance, "MySqlConnector"),
            (OracleDialect.Instance, "Oracle.ManagedDataAccess.Client"),
            (new UnknownDialect(), "Microsoft.Data.SqlClient"),
            (SqlServer2012Dialect.Instance, "MyWHMS.Unregistered"),
            (SqlServer2012Dialect.Instance, "MySqlConnector"),
            (SqlServer2012Dialect.Instance, "Npgsql"),
        })
        {
            sql.Connection = new ConnectionStringInfo("Default", "fixture-only", provider, dialect);
            Check($"{provider} with {dialect.ServerType} rejected before factory access",
                Rejects(() => migrations.Initialize()));
            var registration = new ServiceCollection();
            Check($"{provider} with {dialect.ServerType} rejected before registering services",
                Rejects(() => migrations.AddMigratorServices(registration, "Default", sql.Connection)) && registration.Count == 0);
        }

        static bool Rejects(Action action)
        {
            try { action(); }
            catch (NotSupportedException ex) when (ex.Message.Contains("migration provider", StringComparison.Ordinal) &&
                !ex.Message.Contains("fixture-only", StringComparison.Ordinal)) { return true; }
            catch (ArgumentException) { return false; }
            return false;
        }
    }

    private sealed class UnknownDialect : SqlServer2012Dialect
    {
        public override string ServerType => "Unknown";
    }

    // Resolve only public current-application APIs inside the !historical branch.
    // Older publications need neither these types nor an additional fixture assembly reference.
    private async Task CheckCurrentBusinessUnitOfWork(string connectionString, CancellationToken token)
    {
        using var host = MyWHMS.Program.CreateHostBuilder([
            "--environment", "Production", "--contentRoot", Directory.GetCurrentDirectory(),
            "--Data:Default:ConnectionString", connectionString,
            "--Data:Default:ProviderName", "Microsoft.Data.SqlClient",
            "--Logging:LogLevel:Default", "None"
        ]).Build();
        var assembly = typeof(MyWHMS.Program).Assembly;
        var workType = assembly.GetType("MyWHMS.Common.BusinessUnitOfWork", throwOnError: true)!;
        var allocatorType = assembly.GetType("MyWHMS.MasterData.DocumentNumberAllocator", throwOnError: true)!;
        var begin = workType.GetMethod("Begin", [typeof(IDbConnection), typeof(IsolationLevel)]) ?? throw new MissingMethodException(workType.FullName, "Begin");
        var commitMethod = workType.GetMethod("Commit", Type.EmptyTypes) ?? throw new MissingMethodException(workType.FullName, "Commit");
        var commitAsync = workType.GetMethod("CommitAsync", [typeof(CancellationToken)]) ?? throw new MissingMethodException(workType.FullName, "CommitAsync");
        var connectionProperty = workType.GetProperty("Connection") ?? throw new MissingMemberException(workType.FullName, "Connection");
        var startedProperty = workType.GetProperty("HasStartedTransaction") ?? throw new MissingMemberException(workType.FullName, "HasStartedTransaction");
        var committedEvent = workType.GetEvent("OnCommit") ?? throw new MissingMemberException(workType.FullName, "OnCommit");
        var rollbackEvent = workType.GetEvent("OnRollback") ?? throw new MissingMemberException(workType.FullName, "OnRollback");
        var next = allocatorType.GetMethod("Next") ?? throw new MissingMethodException(allocatorType.FullName, "Next");

        static object? Invoke(MethodInfo method, object? target, params object?[] arguments)
        {
            try { return method.Invoke(target, arguments); }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw;
            }
        }
        async Task Complete(object work, bool asynchronous, bool commit)
        {
            if (commit)
            {
                if (asynchronous) await (Task)Invoke(commitAsync, work, token)!;
                else Invoke(commitMethod, work);
            }
            else if (asynchronous) await ((IAsyncDisposable)work).DisposeAsync();
            else ((IDisposable)work).Dispose();
        }
        static int Number(IDbConnection connection, string key)
        {
            using var command = connection.CreateCommand();
            command.CommandTimeout = 5;
            command.CommandText = "SELECT LastValue FROM dbo.NumberSequence WHERE SequenceKey=@key";
            var parameter = command.CreateParameter(); parameter.ParameterName = "@key"; parameter.Value = key;
            command.Parameters.Add(parameter);
            return command.ExecuteScalar() is int value ? value : throw new InvalidOperationException("Owned business UOW fixture sequence is missing.");
        }

        using var observer = Open(connectionString);
        var index = 0;
        foreach (var asynchronous in new[] { false, true })
            foreach (var commit in new[] { true, false })
            {
                var mode = (asynchronous ? "async-" : "sync-") + (commit ? "commit" : "dispose");
                var key = "PG01FinalFix_" + mode;
                var prefix = "PGLC" + (char)('A' + index++);
                using (var seed = new SqlCommand("INSERT dbo.NumberSequence (SequenceKey,Prefix,LastValue) VALUES (@key,@prefix,0)", observer))
                {
                    seed.Parameters.AddWithValue("@key", key); seed.Parameters.AddWithValue("@prefix", prefix);
                    seed.ExecuteNonQuery();
                }
                using var connection = host.Services.GetRequiredService<ISqlConnections>().NewByKey("Default");
                var predecessor = Invoke(begin, null, connection, IsolationLevel.ReadCommitted)!;
                using var predecessorLifetime = (IDisposable)predecessor;
                var predecessorCommits = 0; var predecessorRollbacks = 0;
                committedEvent.AddEventHandler(predecessor, (Action)(() => predecessorCommits++));
                rollbackEvent.AddEventHandler(predecessor, (Action)(() => predecessorRollbacks++));
                await Complete(predecessor, asynchronous, commit);
                var successor = Invoke(begin, null, connection, IsolationLevel.ReadCommitted)!;
                using var successorLifetime = (IDisposable)successor;
                var successorCommits = 0; var successorRollbacks = 0;
                committedEvent.AddEventHandler(successor, (Action)(() => successorCommits++));
                rollbackEvent.AddEventHandler(successor, (Action)(() => successorRollbacks++));
                var before = Number(connection, key);
                string? rejection = null;
                try { Invoke(next, null, predecessor, key, null); }
                catch (InvalidOperationException ex) when (ex.Message == "This operation requires the active transaction of a business unit of work.") { rejection = ex.Message; }
                var afterRejected = Number(connection, key);
                var number = (string?)Invoke(next, null, successor, key, null);
                var pending = Number(connection, key);
                var noEarlyCompletion = successorCommits == 0 && successorRollbacks == 0;
                var sameConnection = ReferenceEquals(connectionProperty.GetValue(predecessor), connection) &&
                    ReferenceEquals(connectionProperty.GetValue(successor), connection);
                var predecessorStarted = startedProperty.GetValue(predecessor) is true;
                await Complete(successor, asynchronous, commit);
                var persisted = Number(observer, key);
                var expectedNumber = prefix + "-000001";
                var observation = new UnitOfWorkObservation(mode, expectedNumber, number, commit ? 1 : 0, before, afterRejected, pending, persisted,
                    sameConnection, predecessorStarted, rejection, noEarlyCompletion, predecessorCommits, predecessorRollbacks, successorCommits, successorRollbacks);
                receipt.Sql.UnitOfWorkLifecycle.Add(observation);
                Check("current SQLServer business UOW " + mode + " rejects completed owner and preserves successor lifetime",
                    rejection != null && sameConnection && predecessorStarted && before == 0 && afterRejected == 0 && pending == 1 &&
                    number == expectedNumber && persisted == (commit ? 1 : 0) && noEarlyCompletion &&
                    predecessorCommits == (commit ? 1 : 0) && predecessorRollbacks == (commit ? 0 : 1) &&
                    successorCommits == (commit ? 1 : 0) && successorRollbacks == (commit ? 0 : 1));
                using var remove = new SqlCommand("DELETE dbo.NumberSequence WHERE SequenceKey=@key", observer);
                remove.Parameters.AddWithValue("@key", key);
                if (remove.ExecuteNonQuery() != 1) throw new InvalidOperationException("Owned business UOW fixture sequence cleanup failed.");
            }
        Check("current SQLServer business UOW lifecycle matrix is complete", receipt.Sql.UnitOfWorkLifecycle.Count == 4);
    }

    private sealed class ProviderProbe : ISqlConnections
    {
        public IConnectionString Connection { get; set; } = null!;
        public IConnectionString? TryGetConnectionString(string connectionKey) => Connection;
        public IEnumerable<IConnectionString> ListConnectionStrings() => [Connection];
        public System.Data.IDbConnection New(string connectionString, string providerName, ISqlDialect dialect) =>
            throw new InvalidOperationException("Unexpected database work.");
        public System.Data.IDbConnection NewByKey(string connectionKey) =>
            throw new InvalidOperationException("Unexpected database work.");
    }

    private async Task<int> Run(CancellationToken token)
    {
        bool useLocalDb = !sqlTarget.StartsWith("127.0.0.1,", StringComparison.Ordinal);
        master = new SqlConnectionStringBuilder
        {
            DataSource = useLocalDb ? $"(localdb)\\{runId}" : "tcp:" + sqlTarget,
            InitialCatalog = "master",
            IntegratedSecurity = useLocalDb,
            TrustServerCertificate = true,
            ConnectTimeout = 15,
            Pooling = false,
            ApplicationName = "MyWHMS runtime smoke"
        };
        if (!useLocalDb)
        {
            master.UserID = "sa";
            master.Password = Environment.GetEnvironmentVariable("MYWHMS_SMOKE_SQL_PASSWORD");
        }

        try
        {
            phase = "configuration precedence";
            CheckConfigurationPrecedence();

            if (!historical)
            {
                phase = "migration provider selection";
                CheckMigrationProviders();
            }

            if (useLocalDb)
            {
                phase = "create isolated LocalDB instance";
                await RunCommand(sqlTarget, ["create", runId], token);
                localDbCreated = true;
                await RunCommand(sqlTarget, ["start", runId], token);
            }

            phase = "read SQL Server version";
            using (var connection = Open(master.ConnectionString))
                receipt.SqlVersion = Convert.ToString(Scalar(connection, "SELECT SERVERPROPERTY('ProductVersion')"), CultureInfo.InvariantCulture);
            SaveReceipt();

            phase = "fresh database";
            var fresh = CreateDatabase(runId + "_fresh");
            using (var connection = Open(fresh))
            {
                int actualCount = Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0"));
                receipt.Sql.EmptyDatabaseTableCount = new(0, actualCount);
                Check("fresh database is empty", actualCount == 0);
            }
            await Migrate(fresh, token);
            var freshVersions = CheckDatabase(fresh, "fresh");
            if (!historical)
            {
                phase = "current business unit-of-work lifecycle";
                await CheckCurrentBusinessUnitOfWork(fresh, token);
            }

            phase = "repeat migration";
            await Migrate(fresh, token);
            var repeatVersions = CheckDatabase(fresh, "repeat", "fresh");
            Check("repeat preserves applied migration timestamps and descriptions", freshVersions.SequenceEqual(repeatVersions));

            phase = "upgrade fixture baseline";
            var upgrade = CreateDatabase(runId + "_upgrade");
            using (var host = MyWHMS.Program.CreateHostBuilder([
                "--environment", "Production",
                "--contentRoot", Directory.GetCurrentDirectory(),
                "--Data:Default:ConnectionString", upgrade,
                "--Data:Default:ProviderName", "Microsoft.Data.SqlClient",
                "--Logging:LogLevel:Default", "None"
            ]).Build())
            {
                var migrations = (MyWHMS.AppServices.DataMigrations)host.Services.GetRequiredService<IDataMigrations>();
                var connection = host.Services.GetRequiredService<ISqlConnections>().TryGetConnectionString("Default")
                    ?? throw new InvalidOperationException();
                using var migrationServices = migrations.AddMigratorServices(new ServiceCollection(), "Default", connection)
                    .BuildServiceProvider();
                using var scope = migrationServices.CreateScope();
                scope.ServiceProvider.GetRequiredService<IMigrationRunner>().MigrateUp(BaselineVersions[^1]);
            }

            int fixtureUserId;
            VersionEntry[] priorVersions;
            using (var connection = Open(upgrade))
            {
                priorVersions = ReadVersions(connection, "baseline", BaselineVersions);
                CheckSchema(connection, "baseline", normalized: false);
                using var insert = new SqlCommand("""
                    INSERT dbo.Users (Username, Email, DisplayName, Source, PasswordHash, PasswordSalt, InsertDate, InsertUserId, IsActive)
                    OUTPUT INSERTED.UserId
                    VALUES (@username, @email, @displayName, N'site', N'Disabled fixture', N'Disabled', @date, 1, 0)
                    """, connection);
                insert.Parameters.AddWithValue("@username", PreviousUser);
                insert.Parameters.AddWithValue("@email", PreviousEmail);
                insert.Parameters.AddWithValue("@displayName", PreviousDisplayName);
                insert.Parameters.AddWithValue("@date", DateTime.ParseExact(FixtureDate, "s", CultureInfo.InvariantCulture));
                fixtureUserId = (int)insert.ExecuteScalar()!;
                DateTime insertedOn = DateTime.ParseExact(FixtureDate, "s", CultureInfo.InvariantCulture);
                var expected = new FixtureUser(fixtureUserId, PreviousUser, PreviousEmail, PreviousDisplayName,
                    0, SqlTimestamp(insertedOn), null, null);
                var actual = ReadFixtureUser(connection, fixtureUserId, normalized: false);
                receipt.Sql.UpgradeFixture["before"] = new(expected, actual);
                Check("baseline fixture matches its synthetic seed", expected == actual);
            }

            phase = "upgrade with published CLI";
            await Migrate(upgrade, token);
            var upgradedVersions = CheckDatabase(upgrade, "upgrade", "baseline");
            Check("upgrade preserves earlier applied migration records",
                priorVersions.SequenceEqual(upgradedVersions.Take(priorVersions.Length)));
            using (var connection = Open(upgrade))
            {
                var expected = receipt.Sql.UpgradeFixture["before"].Expected with
                {
                    NormalizedUsername = PreviousUser.ToUpperInvariant(),
                    NormalizedEmail = PreviousEmail.ToUpperInvariant()
                };
                var actual = ReadFixtureUser(connection, fixtureUserId, normalized: true);
                receipt.Sql.UpgradeFixture["after"] = new(expected, actual);
                Check("upgraded fixture retains original identity and fields", actual is not null &&
                    actual with { NormalizedUsername = null, NormalizedEmail = null } ==
                    receipt.Sql.UpgradeFixture["before"].Actual);
                Check("upgraded fixture has both normalized values backfilled",
                    actual?.NormalizedUsername == expected.NormalizedUsername &&
                    actual?.NormalizedEmail == expected.NormalizedEmail);
            }

            phase = "login and dashboard";
            await CheckHttp(fresh, token);

            if (OperatingSystem.IsLinux())
            {
                phase = "Linux SkiaSharp native load";
                using var image = new SKBitmap(2, 2);
                image.SetPixel(0, 0, SKColors.Red);
                Check("Linux published SkiaSharp creates bitmap and reads pixel", image.GetPixel(0, 0) == SKColors.Red);
            }
            if (laptop)
            {
                phase = "Windows x64 native operations";
                CheckLaptopNativeDependencies();
            }

            receipt.Status = "passed";
        }
        catch (Exception error)
        {
            RecordFailure(phase, error);
        }
        finally
        {
            using var cleanupTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            foreach (var database in databases)
            {
                try
                {
                    using var connection = Open(master.ConnectionString);
                    // Only identifiers generated below and whose CREATE succeeded are eligible for cleanup.
                    Scalar(connection, $"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];");
                    Check("remove disposable " + (database.EndsWith("_fresh", StringComparison.Ordinal) ? "fresh" : "upgrade") + " database", true);
                }
                catch (Exception error)
                {
                    RecordFailure("drop disposable database", error);
                }
            }

            if (localDbCreated)
            {
                try
                {
                    await RunCommand(sqlTarget, ["stop", runId], cleanupTimeout.Token);
                    await RunCommand(sqlTarget, ["delete", runId], cleanupTimeout.Token);
                    RemoveLocalDbLogs();
                    Check("remove disposable LocalDB instance and its logs", true);
                }
                catch (Exception error)
                {
                    RecordFailure("remove disposable LocalDB instance", error);
                }
            }

            SaveReceipt();
        }

        return receipt.Status == "passed" ? 0 : 1;
    }

    private void CheckLaptopNativeDependencies()
    {
        Check("published artifact runs under Windows x64 dotnet",
            OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64);
        using var bitmap = new SKBitmap(2, 1);
        bitmap.SetPixel(0, 0, SKColors.Red);
        bitmap.SetPixel(1, 0, SKColors.Blue);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var decoded = SKBitmap.Decode(png);
        Check("Windows SkiaSharp encodes and decodes two distinct PNG pixels",
            decoded.Width == 2 && decoded.Height == 1 &&
            decoded.GetPixel(0, 0) == SKColors.Red && decoded.GetPixel(1, 0) == SKColors.Blue);

        using var magick = new MagickImage(png.ToArray());
        magick.Flop();
        using var flipped = SKBitmap.Decode(magick.ToByteArray(MagickFormat.Png));
        Check("Windows Magick.NET flips the PNG and preserves both colors",
            flipped.GetPixel(0, 0) == SKColors.Blue && flipped.GetPixel(1, 0) == SKColors.Red);

        using var sqlite = new SqliteConnection("Data Source=:memory:");
        sqlite.Open();
        using var command = sqlite.CreateCommand();
        command.CommandText = "CREATE TABLE fixture (value integer); INSERT INTO fixture VALUES (37), (5); SELECT SUM(value) FROM fixture;";
        Check("Windows SQLite native engine executes a disposable in-memory query", command.ExecuteScalar() is 42L);
    }

    private void CheckConfigurationPrecedence()
    {
        const string cliKey = "MyWHMSRuntimeSmoke__Cli";
        const string envKey = "MyWHMSRuntimeSmoke__Environment";
        const string fallbackKey = "MyWHMSRuntimeSmoke__Fallback";
        string? priorCli = Environment.GetEnvironmentVariable(cliKey);
        string? priorEnv = Environment.GetEnvironmentVariable(envKey);
        string? priorFallback = Environment.GetEnvironmentVariable(fallbackKey);
        const string fixture = "appsettings.machine.json";
        using (var file = new FileStream(fixture, FileMode.CreateNew))
            JsonSerializer.Serialize(file, new
            {
                MyWHMSRuntimeSmoke = new { Cli = "machine", Environment = "machine", Fallback = "machine" }
            });

        try
        {
            Environment.SetEnvironmentVariable(cliKey, "environment");
            Environment.SetEnvironmentVariable(envKey, "environment");
            Environment.SetEnvironmentVariable(fallbackKey, null);
            using var host = MyWHMS.Program.CreateHostBuilder([
                "--environment", "Production",
                "--contentRoot", Directory.GetCurrentDirectory(),
                "--MyWHMSRuntimeSmoke:Cli", "cli"
            ]).Build();
            var settings = host.Services.GetRequiredService<IConfiguration>();
            Check("command line overrides environment and machine JSON", settings["MyWHMSRuntimeSmoke:Cli"] == "cli");
            Check("environment overrides machine JSON", settings["MyWHMSRuntimeSmoke:Environment"] == "environment");
            Check("machine JSON supplies a setting without an override", settings["MyWHMSRuntimeSmoke:Fallback"] == "machine");
        }
        finally
        {
            Environment.SetEnvironmentVariable(cliKey, priorCli);
            Environment.SetEnvironmentVariable(envKey, priorEnv);
            Environment.SetEnvironmentVariable(fallbackKey, priorFallback);
            File.Delete(fixture);
        }
    }

    private void RemoveLocalDbLogs()
    {
        // SqlLocalDB delete unregisters the test instance and can leave its diagnostic files behind.
        string root = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "Microsoft SQL Server Local DB", "Instances"));
        string instance = Path.GetFullPath(Path.Combine(root, runId));
        if (!string.Equals(Path.GetDirectoryName(instance), root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException();
        if (Directory.Exists(instance))
        {
            if ((File.GetAttributes(instance) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException();
            Directory.Delete(instance, recursive: true);
        }
    }

    private string CreateDatabase(string name)
    {
        using var connection = Open(master.ConnectionString);
        Scalar(connection, $"CREATE DATABASE [{name}];");
        databases.Add(name);
        return new SqlConnectionStringBuilder(master.ConnectionString) { InitialCatalog = name }.ConnectionString;
    }

    private static SqlConnection Open(string connectionString)
    {
        var connection = new SqlConnection(connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static object? Scalar(SqlConnection connection, string sql)
    {
        using var command = new SqlCommand(sql, connection);
        return command.ExecuteScalar();
    }

    private static FixtureUser? ReadFixtureUser(SqlConnection connection, int id, bool normalized)
    {
        using var query = new SqlCommand(normalized ? """
            SELECT UserId, Username, Email, DisplayName, IsActive, InsertDate, NormalizedUsername, NormalizedEmail
            FROM dbo.Users WHERE UserId = @id
            """ : """
            SELECT UserId, Username, Email, DisplayName, IsActive, InsertDate
            FROM dbo.Users WHERE UserId = @id
            """, connection);
        query.Parameters.AddWithValue("@id", id);
        using var user = query.ExecuteReader();
        if (!user.Read())
            return null;
        string? ReadString(int ordinal) => user.IsDBNull(ordinal) ? null : user.GetString(ordinal);
        return new(user.GetInt32(0), ReadString(1), ReadString(2), ReadString(3),
            user.GetInt16(4), SqlTimestamp(user.GetDateTime(5)),
            normalized ? ReadString(6) : null, normalized ? ReadString(7) : null);
    }

    private static string SqlTimestamp(DateTime value) =>
        value.ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture);

    private VersionEntry[] ReadVersions(SqlConnection connection, string label, long[] expected, string? preservedFrom = null)
    {
        var observation = new VersionObservation(expected, preservedFrom);
        receipt.Sql.VersionInfo[label] = observation;
        using var command = new SqlCommand("""
            SELECT TOP (@rowLimit) Version, AppliedOn, Description, COUNT(*) OVER ()
            FROM dbo.VersionInfo ORDER BY Version
            """, connection);
        // Retain every expected row plus one unexpected row, while COUNT(*) reports the full set.
        // Missing, extra or duplicate versions still fail the exact-count and sequence checks.
        command.Parameters.AddWithValue("@rowLimit", checked(expected.Length + 1));
        using var reader = command.ExecuteReader();
        var entries = new List<VersionEntry>();
        observation.ActualCount = 0;
        while (reader.Read())
        {
            var entry = new VersionEntry(reader.GetInt64(0), reader.GetDateTime(1),
                reader.IsDBNull(2) ? null : reader.GetString(2));
            entries.Add(entry);
            observation.ActualCount = reader.GetInt32(3);
            bool truncated = entry.Description?.Length > 256;
            observation.ActualRows.Add(new(entry.Version, SqlTimestamp(entry.AppliedOn),
                truncated ? entry.Description![..256] : entry.Description, truncated));
        }

        long[] versions = entries.Select(entry => entry.Version).ToArray();
        receipt.Versions[label] = versions;
        Check(label + " exact FluentMigrator version set",
            observation.ActualCount == expected.Length && versions.SequenceEqual(expected));
        return entries.ToArray();
    }

    private VersionEntry[] CheckDatabase(string connectionString, string label, string? preservedFrom = null)
    {
        using var connection = Open(connectionString);
        var versions = ReadVersions(connection, label, ExpectedVersions, preservedFrom);
        CheckSchema(connection, label, normalized: true);
        return versions;
    }

    private void CheckSchema(SqlConnection connection, string label, bool normalized)
    {
        var observation = new SchemaObservation(FoundationalTables,
            normalized ? NormalizedColumns : [], normalized ? NormalizedIndexes : []);
        receipt.Sql.Schema[label] = observation;
        using (var command = new SqlCommand("""
            SELECT name FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo')
              AND name IN (N'Users', N'Languages', N'Roles', N'UserPermissions', N'RolePermissions',
                           N'UserRoles', N'UserPreferences', N'Exceptions')
            ORDER BY name
            """, connection))
        using (var reader = command.ExecuteReader())
            while (reader.Read())
                observation.ActualTables.Add(reader.GetString(0));

        observation.ActualTableCount = observation.ActualTables.Count;
        Check(label + " contains all eight foundational tables",
            observation.ActualTables.SequenceEqual(observation.ExpectedTables));

        using (var command = new SqlCommand("""
            SELECT name, TYPE_NAME(user_type_id), max_length, is_nullable FROM sys.columns
            WHERE object_id = OBJECT_ID(N'dbo.Users') AND name IN (N'NormalizedUsername', N'NormalizedEmail')
            ORDER BY name
            """, connection))
        using (var reader = command.ExecuteReader())
            while (reader.Read())
                observation.ActualColumns.Add(new(reader.GetString(0), reader.GetString(1),
                    reader.GetInt16(2), reader.GetBoolean(3)));

        Check(normalized ? label + " has required normalized column types and nullability" :
            "baseline has neither normalized identity column",
            observation.ActualColumns.SequenceEqual(observation.ExpectedColumns));

        using (var command = new SqlCommand("""
            SELECT TOP (16) i.name, c.name, ic.key_ordinal, i.is_unique, i.is_disabled, i.has_filter
            FROM sys.indexes i
            JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0
            JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
            WHERE i.object_id = OBJECT_ID(N'dbo.Users')
              AND i.name IN (N'IX_Users_NormalizedEmail', N'IX_Users_NormalizedUsername')
            ORDER BY i.name, ic.key_ordinal
            """, connection))
        using (var reader = command.ExecuteReader())
            while (reader.Read())
                observation.ActualIndexKeys.Add(new(reader.GetString(0), reader.GetString(1),
                    reader.GetByte(2), reader.GetBoolean(3), reader.GetBoolean(4), reader.GetBoolean(5)));

        Check(normalized ? label + " has correctly keyed normalized identity indexes" :
            "baseline has neither normalized identity index",
            observation.ActualIndexKeys.SequenceEqual(observation.ExpectedIndexKeys));
    }

    private static Task Migrate(string connectionString, CancellationToken token) =>
        RunCommand(Environment.ProcessPath!, ["MyWHMS.Web.dll", "migrate"], token, connectionString);

    private async Task CheckHttp(string connectionString, CancellationToken token)
    {
        string password = Guid.NewGuid().ToString("N");
        string? salt = null;
        string hash = UserHelper.GenerateHash(password, ref salt);
        using (var connection = Open(connectionString))
        using (var command = new SqlCommand("UPDATE dbo.Users SET PasswordHash = @hash, PasswordSalt = @salt WHERE Username = N'admin'", connection))
        {
            command.Parameters.AddWithValue("@hash", hash);
            command.Parameters.AddWithValue("@salt", salt);
            Check("disposable administrator password initialized", command.ExecuteNonQuery() == 1);
        }

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var process = Start(Environment.ProcessPath!, ["MyWHMS.Web.dll", "--urls", $"http://127.0.0.1:{port}"], connectionString);
        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false };
            using var client = new HttpClient(handler)
            {
                BaseAddress = new Uri($"http://127.0.0.1:{port}"),
                Timeout = TimeSpan.FromSeconds(15),
                MaxResponseContentBufferSize = 1024 * 1024
            };

            using var anonymous = await WaitForDashboard(client, process, token);
            if (laptop)
            {
                receipt.ApplicationExecutable = process.MainModule?.FileName;
                receipt.ApplicationCoreClr = process.Modules.Cast<ProcessModule>()
                    .FirstOrDefault(module => module.ModuleName.Equals("coreclr.dll", StringComparison.OrdinalIgnoreCase))?.FileName;
                using var fixtureProcess = Process.GetCurrentProcess();
                var fixtureCoreClr = fixtureProcess.Modules.Cast<ProcessModule>()
                    .First(module => module.ModuleName.Equals("coreclr.dll", StringComparison.OrdinalIgnoreCase)).FileName;
                Check("HTTP application uses the same x64 dotnet host and exact CLR as the published runtime fixture",
                    string.Equals(receipt.ApplicationExecutable, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(receipt.ApplicationCoreClr, fixtureCoreClr, StringComparison.OrdinalIgnoreCase));
            }
            Check("anonymous dashboard redirects to sign-in", IsLoginRedirect(anonymous, client.BaseAddress), (int)anonymous.StatusCode);
            using var login = await client.GetAsync(LoginPath, token);
            Check("public sign-in page", login.StatusCode == HttpStatusCode.OK, (int)login.StatusCode);
            using var module = await client.GetAsync(LoginModule, token);
            Check("published sign-in ES module responds with JavaScript", module.StatusCode == HttpStatusCode.OK &&
                module.Content.Headers.ContentType?.MediaType is "text/javascript" or "application/javascript", (int)module.StatusCode);

            var cookies = handler.CookieContainer;
            var csrf = cookies.GetCookies(client.BaseAddress)["CSRF-TOKEN"]?.Value;
            Check("sign-in issues an antiforgery token", !string.IsNullOrEmpty(csrf));

            async Task<HttpResponseMessage> Login(string candidate)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, LoginPath);
                request.Headers.Add("X-CSRF-TOKEN", Uri.UnescapeDataString(csrf!));
                request.Content = JsonContent.Create(new { Username = "admin", Password = candidate });
                return await client.SendAsync(request, token);
            }

            using var rejected = await Login(password + "-invalid");
            var rejection = await rejected.Content.ReadFromJsonAsync<JsonElement>(token);
            Check("incorrect password gives an authentication error and no authentication cookie",
                rejected.StatusCode == HttpStatusCode.BadRequest &&
                rejection.TryGetProperty("Error", out var error) && error.TryGetProperty("Code", out var code) &&
                code.GetString() == "AuthenticationError" && cookies.GetCookies(client.BaseAddress)[".AspNetAuth"] == null,
                (int)rejected.StatusCode);
            using var stillAnonymous = await client.GetAsync("/", token);
            Check("dashboard remains protected after rejected login",
                IsLoginRedirect(stillAnonymous, client.BaseAddress), (int)stillAnonymous.StatusCode);

            using var signedIn = await Login(password);
            var success = await signedIn.Content.ReadFromJsonAsync<JsonElement>(token);
            Check("correct password issues an authentication cookie",
                signedIn.StatusCode == HttpStatusCode.OK && !success.TryGetProperty("Error", out _) &&
                cookies.GetCookies(client.BaseAddress)[".AspNetAuth"] != null, (int)signedIn.StatusCode);
            using var dashboard = await client.GetAsync("/", token);
            Check("authenticated dashboard returns HTML", dashboard.StatusCode == HttpStatusCode.OK &&
                dashboard.Content.Headers.ContentType?.MediaType == "text/html", (int)dashboard.StatusCode);
            if (!historical)
                await CheckCurrentProviderRoutes(client, cookies, token);
        }
        finally
        {
            await Stop(process);
        }
    }

    // Current shared-provider contract only. Historical binaries retain their original expectations.
    private async Task CheckCurrentProviderRoutes(HttpClient client, CookieContainer cookies, CancellationToken token)
    {
        using var directResponse = await client.GetAsync("/DynamicData/RemoteData.UserData", token);
        var direct = await directResponse.Content.ReadFromJsonAsync<JsonElement>(token);
        var userId = direct.GetProperty("UserId").GetInt32();
        bool Envelope(JsonElement data) => data.GetProperty("UserId").GetInt32() == userId &&
            data.GetProperty("Username").GetString() == "admin" && data.GetProperty("IsAdmin").GetBoolean() &&
            new[] { "Administration:Security", "Warehouse:View", "MasterData:Read" }
                .All(key => data.GetProperty("Permissions").TryGetProperty(key, out var allowed) && allowed.GetBoolean());
        Check("current SQLServer UserData preserves admin, foundation, warehouse and master-data grants",
            directResponse.StatusCode == HttpStatusCode.OK && Envelope(direct));
        async Task<(HttpStatusCode Status, JsonElement Json)> Send(string path, object? body = null,
            Dictionary<string, string>? form = null)
        {
            using var request = new HttpRequestMessage(body != null ? HttpMethod.Post : HttpMethod.Get, path);
            request.Headers.Add("X-MyWHMS-Account", userId.ToString(CultureInfo.InvariantCulture));
            if (cookies.GetCookies(client.BaseAddress!)["CSRF-TOKEN"]?.Value is { } csrf)
                request.Headers.Add("X-CSRF-TOKEN", Uri.UnescapeDataString(csrf));
            if (body != null) request.Content = JsonContent.Create(body);
            if (form != null) request.Content = new FormUrlEncodedContent(form);
            using var response = await client.SendAsync(request, token);
            return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>(token));
        }
        static bool Success((HttpStatusCode Status, JsonElement Json) response) =>
            response.Status == HttpStatusCode.OK && !response.Json.TryGetProperty("Error", out _);
        var status = await Send("/Account/SessionStatus?refreshToken=true&refreshAuthorization=true");
        Check("current SQLServer matching-account query refresh preserves permission envelope",
            Success(status) && status.Json.GetProperty("UserId").GetString() == userId.ToString(CultureInfo.InvariantCulture) &&
            !status.Json.GetProperty("AccountInactive").GetBoolean() && Envelope(status.Json.GetProperty("UserData")));
        var alternate = await Send("/Account/SessionStatus", form: new() { ["refreshAuthorization"] = "true", ["refreshWarehouseScope"] = "true" });
        Check("current SQLServer SessionStatus form cannot select query-only refresh flags", Success(alternate) &&
            (!alternate.Json.TryGetProperty("UserData", out var userData) || userData.ValueKind == JsonValueKind.Null) &&
            (!alternate.Json.TryGetProperty("Warehouses", out var warehouses) || warehouses.ValueKind == JsonValueKind.Null));
        var query = await Send("/Account/SessionStatus?refreshAuthorization=true&refreshWarehouseScope=false", form: new() { ["refreshAuthorization"] = "false", ["refreshWarehouseScope"] = "true" });
        Check("current SQLServer SessionStatus explicit query overrides alternate form values", Success(query) &&
            Envelope(query.Json.GetProperty("UserData")) && (!query.Json.TryGetProperty("Warehouses", out var queryWarehouses) || queryWarehouses.ValueKind == JsonValueKind.Null));
        var master = await Send("/Services/MasterData/UnitMeasure/List", new { Take = 1 });
        Check("current SQLServer actual master-data List remains available", Success(master) && master.Json.GetProperty("Entities").ValueKind == JsonValueKind.Array);

        async Task<JsonElement[]> Permissions()
        {
            var response = await Send("/Services/Administration/UserPermission/List", new { UserID = userId });
            Check("current SQLServer permission List succeeds", Success(response));
            return response.Json.GetProperty("Entities").EnumerateArray().Select(x => x.Clone()).ToArray();
        }
        var initial = await Permissions();
        Check("current SQLServer disposable admin starts without explicit permission rows", initial.Length == 0);
        var seed = await Send("/Services/Administration/UserPermission/Update", new { UserID = userId,
            Permissions = new[] { new { PermissionKey = "Administration:Translation", Granted = true } } });
        Check("current SQLServer permission mutation seed succeeds", Success(seed));
        var stored = (await Permissions()).Single();
        var rowId = stored.GetProperty("UserPermissionId").GetInt64();
        foreach (var (key, granted, label) in new[] { ("administration:translation", false, "true-to-false"),
            ("ADMINISTRATION:TRANSLATION", true, "false-to-true"), ("administration:TRANSLATION", true, "case-only no-op") })
        {
            var update = await Send("/Services/Administration/UserPermission/Update", new { UserID = userId,
                Permissions = new[] { new { PermissionKey = key, Granted = granted } } });
            var rows = await Permissions();
            Check("current SQLServer permission " + label + " preserves stored row ID and spelling", Success(update) && rows.Length == 1 &&
                rows[0].GetProperty("UserPermissionId").GetInt64() == rowId && rows[0].GetProperty("PermissionKey").GetString() == "Administration:Translation" &&
                rows[0].GetProperty("Granted").GetBoolean() == granted);
        }
        var removed = await Send("/Services/Administration/UserPermission/Update", new { UserID = userId, Permissions = Array.Empty<object>() });
        Check("current SQLServer permission removal clears stored row", Success(removed) && (await Permissions()).Length == 0);
        var role = await Send("/Services/Administration/Role/Create", new { Entity = new { RoleName = "PG foundation compatibility fixture" } });
        Check("current SQLServer permission set fixture role created", Success(role));
        var roleId = role.Json.GetProperty("EntityId").GetInt32();
        var roleSeed = await Send("/Services/Administration/RolePermission/Update", new { RoleID = roleId, Permissions = new[] { "Administration:Translation" } });
        var roleNoop = await Send("/Services/Administration/RolePermission/Update", new { RoleID = roleId, Permissions = new[] { "administration:translation" } });
        var roleAdded = await Send("/Services/Administration/RolePermission/Update", new { RoleID = roleId, Permissions = new[] { "ADMINISTRATION:TRANSLATION", "Administration:Security" } });
        var roleList = await Send("/Services/Administration/RolePermission/List", new { RoleID = roleId });
        Check("current SQLServer role permission case-only retention and add keep stored spelling", Success(roleSeed) && Success(roleNoop) && Success(roleAdded) && Success(roleList) &&
            roleList.Json.GetProperty("Entities").EnumerateArray().Select(x => x.GetString()).Order().SequenceEqual(new[] { "Administration:Security", "Administration:Translation" }));
        var roleRemoved = await Send("/Services/Administration/RolePermission/Update", new { RoleID = roleId, Permissions = new[] { "administration:security" } });
        var roleRemaining = await Send("/Services/Administration/RolePermission/List", new { RoleID = roleId });
        Check("current SQLServer role permission removal retains the matched stored key", Success(roleRemoved) && Success(roleRemaining) &&
            roleRemaining.Json.GetProperty("Entities").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { "Administration:Security" }));
        var roleClear = await Send("/Services/Administration/RolePermission/Update", new { RoleID = roleId, Permissions = Array.Empty<string>() });
        var roleDelete = await Send("/Services/Administration/Role/Delete", new { EntityId = roleId });
        Check("current SQLServer permission fixture role cleaned", Success(roleClear) && Success(roleDelete));
    }

    private static bool IsLoginRedirect(HttpResponseMessage response, Uri baseAddress) =>
        response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location is { } location &&
        new Uri(baseAddress, location) is { } target && target.Authority == baseAddress.Authority &&
        target.AbsolutePath.TrimEnd('/').Equals(LoginPath, StringComparison.OrdinalIgnoreCase);

    private static async Task<HttpResponseMessage> WaitForDashboard(HttpClient client, Process process, CancellationToken token)
    {
        using var readiness = CancellationTokenSource.CreateLinkedTokenSource(token);
        readiness.CancelAfter(TimeSpan.FromSeconds(60));
        while (true)
        {
            if (process.HasExited)
                throw new CommandFailed(process.ExitCode);
            try
            {
                return await client.GetAsync("/", readiness.Token);
            }
            catch (HttpRequestException error) when (error.HttpRequestError == HttpRequestError.ConnectionError)
            {
                await Task.Delay(250, readiness.Token);
            }
        }
    }

    private static Process Start(string executable, string[] arguments, string? connectionString = null)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        // Keep inherited ASP.NET settings, database connections and unrelated CI secrets out of child apps.
        start.Environment.Clear();
        foreach (string name in new[] { "PATH", "HOME", "TEMP", "TMP", "TMPDIR", "SYSTEMROOT", "WINDIR",
            "USERPROFILE", "LOCALAPPDATA", "APPDATA", "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_ROOT_ARM64" })
        {
            if (Environment.GetEnvironmentVariable(name) is { } value)
                start.Environment[name] = value;
        }

        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);
        if (connectionString != null)
        {
            start.Environment["Data__Default__ConnectionString"] = connectionString;
            start.Environment["Data__Default__ProviderName"] = "Microsoft.Data.SqlClient";
            start.Environment["DOTNET_ENVIRONMENT"] = "Production";
            start.Environment["DataProtection__FolderPath"] = "smoke-keys";
            start.Environment["Logging__LogLevel__Default"] = "None";
            start.Environment["BackgroundJobs__Enabled"] = "false";
        }

        var process = Process.Start(start) ?? throw new InvalidOperationException();
        // App/FluentMigrator output can contain seed data or configuration. Drain it without retaining it.
        _ = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
        _ = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        return process;
    }

    private static async Task RunCommand(string executable, string[] arguments, CancellationToken token, string? connectionString = null)
    {
        using var process = Start(executable, arguments, connectionString);
        try
        {
            await process.WaitForExitAsync(token);
            if (process.ExitCode != 0)
                throw new CommandFailed(process.ExitCode);
        }
        finally
        {
            await Stop(process);
        }
    }

    private static async Task Stop(Process process)
    {
        if (process.HasExited)
            return;
        process.Kill(entireProcessTree: true);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await process.WaitForExitAsync(timeout.Token);
    }

    private void Check(string name, bool passed, int? httpStatus = null)
    {
        receipt.Assertions.Add(new(name, passed, httpStatus));
        SaveReceipt();
        if (!passed)
            throw new AssertionFailed();
    }

    private void RecordFailure(string stage, Exception error)
    {
        receipt.Status = "failed";
        receipt.Errors.Add(error switch
        {
            SqlException sql => $"{stage}: SqlException {sql.Number} (class {sql.Class}, state {sql.State})",
            CommandFailed command => $"{stage}: Child process exit {command.ExitCode}",
            _ => $"{stage}: {error.GetType().Name}"
        });
        SaveReceipt();
    }

    private void SaveReceipt()
    {
        File.WriteAllText(receiptPath + ".tmp", JsonSerializer.Serialize(receipt,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        File.Move(receiptPath + ".tmp", receiptPath, overwrite: true);
    }

    private sealed class Receipt
    {
        public string Status { get; set; } = "failed";
        public string Framework { get; } = RuntimeInformation.FrameworkDescription;
        public string CoreRuntime { get; } = Environment.Version.ToString();
        public string ProcessArchitecture { get; } = RuntimeInformation.ProcessArchitecture.ToString();
        public string? ApplicationExecutable { get; set; }
        public string? ApplicationCoreClr { get; set; }
        public string? AspNetCoreRuntime { get; } = Path.GetFileName(Path.GetDirectoryName(
            typeof(Microsoft.AspNetCore.Builder.WebApplication).Assembly.Location));
        public string? SqlVersion { get; set; }
        public Dictionary<string, long[]> Versions { get; } = [];
        public SqlObservations Sql { get; } = new();
        public List<Assertion> Assertions { get; } = [];
        public List<string> Errors { get; } = [];
    }

    private sealed class SqlObservations
    {
        public CountObservation? EmptyDatabaseTableCount { get; set; }
        public Dictionary<string, VersionObservation> VersionInfo { get; } = [];
        public Dictionary<string, SchemaObservation> Schema { get; } = [];
        public Dictionary<string, FixtureObservation> UpgradeFixture { get; } = [];
        public List<UnitOfWorkObservation> UnitOfWorkLifecycle { get; } = [];
    }

    private sealed record UnitOfWorkObservation(string Completion, string ExpectedNumber, string? ActualNumber, int ExpectedPersisted,
        int Before, int AfterRejected, int Pending, int Persisted, bool SameConnection, bool PredecessorStarted, string? OwnershipRejection,
        bool NoEarlyCompletion, int PredecessorCommits, int PredecessorRollbacks, int SuccessorCommits, int SuccessorRollbacks);

    private sealed class VersionObservation(long[] expected, string? preservedFrom)
    {
        public long[] ExpectedVersions { get; } = expected;
        public string? PreservedRowsFrom { get; } = preservedFrom;
        public int? ActualCount { get; set; }
        public List<VersionRow> ActualRows { get; } = [];
    }

    private sealed class SchemaObservation(string[] tables, ColumnEntry[] columns, IndexKey[] indexKeys)
    {
        public string[] ExpectedTables { get; } = tables;
        public int ExpectedTableCount => ExpectedTables.Length;
        public List<string> ActualTables { get; } = [];
        public int? ActualTableCount { get; set; }
        public ColumnEntry[] ExpectedColumns { get; } = columns;
        public List<ColumnEntry> ActualColumns { get; } = [];
        public IndexKey[] ExpectedIndexKeys { get; } = indexKeys;
        public List<IndexKey> ActualIndexKeys { get; } = [];
    }

    private sealed record CountObservation(int Expected, int Actual);
    private sealed record ColumnEntry(string Name, string Type, short MaxLengthBytes, bool IsNullable);
    private sealed record IndexKey(string IndexName, string ColumnName, byte KeyOrdinal, bool IsUnique, bool IsDisabled, bool HasFilter);
    private sealed record VersionRow(long Version, string AppliedOn, string? Description, bool DescriptionTruncated);
    private sealed record FixtureUser(int UserId, string? Username, string? Email, string? DisplayName, short IsActive,
        string InsertDate, string? NormalizedUsername, string? NormalizedEmail);
    private sealed record FixtureObservation(FixtureUser Expected, FixtureUser? Actual);
    private sealed record VersionEntry(long Version, DateTime AppliedOn, string? Description);
    private sealed record Assertion(string Name, bool Passed, int? HttpStatus);
    private sealed class AssertionFailed : Exception;
    private sealed class CommandFailed(int exitCode) : Exception
    {
        public int ExitCode { get; } = exitCode;
    }
}
