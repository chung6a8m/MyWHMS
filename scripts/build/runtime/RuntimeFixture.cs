using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using FluentMigrator.Runner;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Administration;
using Serenity.Data;
using Serenity.Extensions;
using SkiaSharp;

internal sealed class RuntimeFixture(string receiptPath, string sqlTarget)
{
    private static readonly long[] BaselineVersions = [20141103140000, 20141111113000, 20160515072600, 20161029130000];
    private static readonly long[] ExpectedVersions = [.. BaselineVersions, 20261105120000];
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
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        return await new RuntimeFixture(args[0], args[1]).Run(timeout.Token);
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
                Check("fresh database is empty", Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0")) == 0);
            await Migrate(fresh, token);
            var freshVersions = CheckDatabase(fresh, "fresh");

            phase = "repeat migration";
            await Migrate(fresh, token);
            var repeatVersions = CheckDatabase(fresh, "repeat");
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
                Check("baseline has neither normalized identity column",
                    Convert.ToInt32(Scalar(connection, """
                        SELECT COUNT(*) FROM sys.columns
                        WHERE object_id = OBJECT_ID(N'dbo.Users') AND name IN (N'NormalizedUsername', N'NormalizedEmail')
                        """)) == 0);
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
            }

            phase = "upgrade with published CLI";
            await Migrate(upgrade, token);
            var upgradedVersions = CheckDatabase(upgrade, "upgrade");
            Check("upgrade preserves earlier applied migration records", priorVersions.SequenceEqual(upgradedVersions[..^1]));
            using (var connection = Open(upgrade))
            using (var query = new SqlCommand("""
                SELECT Username, Email, DisplayName, IsActive, InsertDate, NormalizedUsername, NormalizedEmail
                FROM dbo.Users WHERE UserId = @id
                """, connection))
            {
                query.Parameters.AddWithValue("@id", fixtureUserId);
                using var user = query.ExecuteReader();
                Check("upgraded fixture retains original identity and fields", user.Read() &&
                    user.GetString(0) == PreviousUser && user.GetString(1) == PreviousEmail &&
                    user.GetString(2) == PreviousDisplayName && user.GetInt16(3) == 0 &&
                    user.GetDateTime(4).ToString("s", CultureInfo.InvariantCulture) == FixtureDate);
                Check("upgraded fixture has both normalized values backfilled",
                    user.GetString(5) == PreviousUser.ToUpperInvariant() &&
                    user.GetString(6) == PreviousEmail.ToUpperInvariant());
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

    private VersionEntry[] ReadVersions(SqlConnection connection, string label, long[] expected)
    {
        using var command = new SqlCommand("SELECT TOP (32) Version, AppliedOn, Description FROM dbo.VersionInfo ORDER BY Version", connection);
        using var reader = command.ExecuteReader();
        var entries = new List<VersionEntry>();
        while (reader.Read())
            entries.Add(new(reader.GetInt64(0), reader.GetDateTime(1), reader.IsDBNull(2) ? null : reader.GetString(2)));

        long[] versions = entries.Select(entry => entry.Version).ToArray();
        receipt.Versions[label] = versions;
        Check(label + " exact FluentMigrator version set", versions.SequenceEqual(expected));
        return entries.ToArray();
    }

    private VersionEntry[] CheckDatabase(string connectionString, string label)
    {
        using var connection = Open(connectionString);
        var versions = ReadVersions(connection, label, ExpectedVersions);
        Check(label + " contains all eight foundational tables", Convert.ToInt32(Scalar(connection, """
            SELECT COUNT(*) FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo')
                AND name IN (N'Users', N'Languages', N'Roles', N'UserPermissions', N'RolePermissions',
                             N'UserRoles', N'UserPreferences', N'Exceptions')
            """)) == 8);
        Check(label + " has required normalized column types and nullability", Convert.ToInt32(Scalar(connection, """
            SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Users')
                AND TYPE_NAME(user_type_id) = N'nvarchar' AND max_length = 200
                AND ((name = N'NormalizedUsername' AND is_nullable = 0) OR (name = N'NormalizedEmail' AND is_nullable = 1))
            """)) == 2);
        Check(label + " has correctly keyed normalized identity indexes", Convert.ToInt32(Scalar(connection, """
            SELECT COUNT(*) FROM sys.indexes i
            JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal = 1
            JOIN sys.columns c ON c.object_id = i.object_id AND c.column_id = ic.column_id
            WHERE i.object_id = OBJECT_ID(N'dbo.Users') AND i.is_disabled = 0 AND i.has_filter = 0
                AND NOT EXISTS (SELECT 1 FROM sys.index_columns k WHERE k.object_id = i.object_id
                                AND k.index_id = i.index_id AND k.key_ordinal > 1)
                AND ((i.name = N'IX_Users_NormalizedUsername' AND i.is_unique = 1 AND c.name = N'NormalizedUsername')
                  OR (i.name = N'IX_Users_NormalizedEmail' AND i.is_unique = 0 AND c.name = N'NormalizedEmail'))
            """)) == 2);
        return versions;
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
        }
        finally
        {
            await Stop(process);
        }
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
        public string? SqlVersion { get; set; }
        public Dictionary<string, long[]> Versions { get; } = [];
        public List<Assertion> Assertions { get; } = [];
        public List<string> Errors { get; } = [];
    }

    private sealed record VersionEntry(long Version, DateTime AppliedOn, string? Description);
    private sealed record Assertion(string Name, bool Passed, int? HttpStatus);
    private sealed class AssertionFailed : Exception;
    private sealed class CommandFailed(int exitCode) : Exception
    {
        public int ExitCode { get; } = exitCode;
    }
}
