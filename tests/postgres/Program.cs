using System.Text.Json;

namespace PostgresFixture;

internal sealed record FixtureOptions(string Report, string SourceSha, string FixtureSha, bool Disposable, bool FailureProbe,
    bool ProcessCleanupFailure, bool ReviewFixes, PostgresStage Stage, PostgresCheckSet CheckSet, string Artifacts)
{
    public static FixtureOptions Parse(string[] args)
    {
        if (args.Length < 4 || !ArtifactPreflight.Hex(args[1], 40) || !ArtifactPreflight.Hex(args[2], 40))
            throw new ArgumentException("Expected report directory, full artifact/fixture source SHAs, --disposable and --artifacts plan.json.");
        var flags = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (int i = 3; i < args.Length; i++)
        {
            var option = args[i];
            string? value = option switch
            {
                "--disposable" or "--failure-probe" or "--process-cleanup-failure" or "--review-fixes" => null,
                "--stage" or "--check-set" or "--artifacts" => ++i < args.Length ? args[i] : throw new ArgumentException("Missing value for " + option),
                _ => throw new ArgumentException("Unsupported fixture option: " + option)
            };
            if (!flags.TryAdd(option, value)) throw new ArgumentException("Duplicate fixture option: " + option);
        }
        static T Selection<T>(string? value, string fallback) where T : struct, Enum => Enum.GetNames<T>().Contains(value ?? fallback, StringComparer.Ordinal)
            ? Enum.Parse<T>(value ?? fallback) : throw new ArgumentException("Unknown closed fixture selection: " + value);
        var stage = Selection<PostgresStage>(flags.GetValueOrDefault("--stage"), "PG01");
        var set = Selection<PostgresCheckSet>(flags.GetValueOrDefault("--check-set"), "Full");
        if (!flags.ContainsKey("--disposable") || !flags.TryGetValue("--artifacts", out var artifacts) || string.IsNullOrWhiteSpace(artifacts) ||
            (stage == PostgresStage.PG01 && set != PostgresCheckSet.Full) || (flags.ContainsKey("--review-fixes") && stage != PostgresStage.PG01) ||
            (flags.ContainsKey("--process-cleanup-failure") && !flags.ContainsKey("--failure-probe")))
            throw new ArgumentException("Invalid fixture stage, baseline or disposable/failure-probe admission.");
        return new(Path.GetFullPath(args[0]), args[1], args[2], true, flags.ContainsKey("--failure-probe"), flags.ContainsKey("--process-cleanup-failure"),
            flags.ContainsKey("--review-fixes"), stage, set, Path.GetFullPath(artifacts));
    }
}

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args is ["--process-probe"]) return FixtureRegressionCases.ProcessProbe();
        if (args is ["--contract-probe"]) return FixtureRegressionCases.ContractProbe();
        FixtureOptions options;
        ArtifactPlan artifacts;
        try
        {
            options = FixtureOptions.Parse(args);
            ArtifactPreflight.PlainFile(options.Artifacts);
            artifacts = JsonSerializer.Deserialize<ArtifactPlan>(File.ReadAllText(options.Artifacts), Receipt.Json)
                ?? throw new InvalidOperationException("Artifact plan is missing.");
            artifacts.Verify(options.Stage, options.CheckSet, options.Report, options.SourceSha);
            ArtifactPreflight.PlainDirectory(options.Report);
            if (File.Exists(Path.Combine(options.Report, "fixture.json"))) throw new InvalidOperationException("A fresh fixture receipt path is required.");
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 2; }
        var report = options.Report;
        Directory.CreateDirectory(report);
        Directory.SetCurrentDirectory(artifacts.Current.Directory);
        var reviewFixesOnly = options.ReviewFixes;
        var receipt = new Receipt(Path.Combine(report, "fixture.json"), options.SourceSha, options.FixtureSha, reviewFixesOnly, options.Stage, options.CheckSet)
        {
            CurrentArtifact = artifacts.Current, BaselineArtifact = artifacts.Baseline, ArtifactPlanPath = options.Artifacts
        };
        receipt.Facts["artifactPlan"] = artifacts;
        if (options.Stage == PostgresStage.PG02) receipt.Facts["foundationMapping"] = CatalogContract.FoundationMappings;
        receipt.Save();
        PostgresDatabase? database = null;
        List<PostgresDatabase> databases = [];
        var deliberate = options.FailureProbe;
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(8));
        var token = deadline.Token;
        try
        {
            receipt.Facts["artifacts"] = new[] { "MyWHMS.Web.dll", "MyWHMS.Web.deps.json", "MyWHMS.Web.runtimeconfig.json", "PostgresFixture.dll", "Npgsql.dll" }
                .ToDictionary(x => x, Receipt.Hash);
            receipt.Facts["runtime"] = new { core = Environment.Version.ToString(), aspNetCore = typeof(Microsoft.AspNetCore.Http.HttpContext).Assembly.GetName().Version?.ToString(),
                framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(), dotnet = Environment.ProcessPath };
            if (options.Stage == PostgresStage.PG02 && !deliberate)
                await RunCatalogStage(options.CheckSet, artifacts, receipt, databases, report, token);
            else
            {
                database = new(receipt, options.Disposable, deliberate);
                databases.Add(database);
                if (deliberate)
                {
                    await database.Create(token);
                    Console.WriteLine("Deliberate fixture failure after successful owned database creation.");
                    if (options.ProcessCleanupFailure)
                        await FixtureRegressionCases.FailWithProcessCleanup(database, receipt, report, token);
                    await using var connection = await database.Open(token);
                    await PostgresDatabase.Execute(connection, "SELECT pg01_deliberate_missing_column", token);
                    throw new InvalidOperationException("The deliberate SQL failure did not occur.");
                }
                if (reviewFixesOnly)
                    await FixtureRegressionCases.Focused(database, receipt, report, token);
                else
                {
                    Environment.SetEnvironmentVariable("Data__Default__ProviderName", "Npgsql");
                    Environment.SetEnvironmentVariable("Data__Default__ConnectionString", database.ConnectionString);
                    Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
                    Environment.SetEnvironmentVariable("DataProtection__FolderPath", Path.Combine(Directory.GetCurrentDirectory(), "pg-fixture-keys"));
                    using var host = MyWHMS.Program.CreateHostBuilder(["--contentRoot", Directory.GetCurrentDirectory()]).Build();
                    await ProviderCases.BeforeDatabase(host.Services, receipt, token);
                    await database.Create(token);
                    await database.CleanupGuard(token);
                    await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-fresh", artifacts.Current, database.ConnectionString))
                    {
                        var exit = await migrate.Wait(token); var selected = migrate.SelectedVersions();
                        receipt.Check("PG01-04", "migrate-fresh", exit == 0 && selected.SequenceEqual(FoundationContract.Versions),
                            new { exit = 0, selected = FoundationContract.Versions }, new { exit, selected });
                    }
                    var versions = await database.Versions(token);
                    receipt.Check("PG01-04", "versions", versions.Select(x => long.Parse(x.Split('|')[0])).SequenceEqual(FoundationContract.Versions) &&
                        versions.All(x => !x.Contains("|NULL", StringComparison.Ordinal)), FoundationContract.Versions, versions);
                    await database.ObserveSchema(token);
                    await FixtureRegressionCases.ExpressionIndexRejected(database, receipt, token);
                    await ProviderCases.RealConnection(host.Services, receipt, token);
                    await database.Seed(token);
                    ProviderCases.NativePermissions(host.Services, database, receipt);
                    await PermissionLifecycleCases.Run(host.Services, database, receipt, token);
                    await PermissionConcurrencyCases.Run(host.Services, database, receipt, token);
                    var snapshot = await database.Snapshot(token);
                    receipt.Facts["preservationBaseline"] = JsonSerializer.Deserialize<JsonElement>(snapshot);
                    await using (var repeat = ApplicationProcess.Migration(receipt, report, "migrate-repeat", artifacts.Current, database.ConnectionString))
                        receipt.Check("PG01-05", "repeat-migrate", await repeat.Wait(token) == 0 && repeat.SelectedVersions().SequenceEqual(FoundationContract.Versions), FoundationContract.Versions, repeat.SelectedVersions());
                    receipt.Check("PG01-05", "repeat-preservation", snapshot == await database.Snapshot(token), snapshot, await database.Snapshot(token));
                    await using (var mismatch = ApplicationProcess.Migration(receipt, report, "migrate-rejected", artifacts.Current, database.ConnectionString, "SqlServer2012"))
                    {
                        var exit = await mismatch.Wait(token);
                        var stderr = File.ReadAllText(mismatch.Fact.Stderr);
                        var stdout = File.ReadAllText(mismatch.Fact.Stdout);
                        receipt.Check("PG01-09", "command-failure", exit == 1 &&
                            stderr.Contains("Migration failed: Unsupported migration provider or dialect", StringComparison.Ordinal) &&
                            mismatch.SelectedVersions().Length == 0 && snapshot == await database.Snapshot(token),
                            "Nonzero real migrate, original provider error, zero selected migrations and preserved database", new { exit, original = stderr, stdout });
                    }
                    await using (var server = ApplicationProcess.Serve(receipt, report, "application-first", artifacts.Current, database.ConnectionString))
                    {
                        await server.Ready(token);
                        receipt.Check("PG01-05", "startup-preservation", snapshot == await database.Snapshot(token), snapshot, await database.Snapshot(token));
                        await HttpCases.Run(server.Address!, database, receipt, report, token);
                    }
                    // HTTP mutation cases restore their permission sets; capture their committed current state before the second startup.
                    var afterHttp = await database.Snapshot(token);
                    receipt.Facts["restartBaseline"] = JsonSerializer.Deserialize<JsonElement>(afterHttp);
                    await using (var restart = ApplicationProcess.Serve(receipt, report, "application-restart", artifacts.Current, database.ConnectionString))
                    {
                        await restart.Ready(token);
                        var restartSnapshot = await database.Snapshot(token);
                        var restartVersions = await database.Versions(token);
                        receipt.Check("PG01-05", "restart-preservation", afterHttp == restartSnapshot && versions.SequenceEqual(restartVersions),
                            new { snapshot = afterHttp, versions }, new { snapshot = restartSnapshot, versions = restartVersions });
                        await HttpCases.Restart(restart.Address!, database, receipt, token);
                    }
                    await database.TypedValues(token);
                    var childReport = Path.Combine(report, "deliberate-failure");
                    Directory.CreateDirectory(childReport);
                    await using (var child = ApplicationProcess.FailureChild(receipt, report, childReport))
                    {
                        var exit = await child.Wait(token);
                        var childReceipt = JsonDocument.Parse(File.ReadAllText(Path.Combine(childReport, "fixture.json"))).RootElement;
                        var childDatabase = childReceipt.GetProperty("databases").EnumerateArray().Single();
                        var name = childDatabase.GetProperty("name").GetString()!;
                        receipt.Check("PG01-09", "deliberate-failure", exit != 0 && childReceipt.GetProperty("status").GetString() == "FAIL" &&
                            receipt.HasSameExecutionIdentity(childReceipt) && child.Fact.ExecutionIdentity == receipt.ExecutionIdentity &&
                            childReceipt.GetProperty("primaryFailure").GetProperty("sqlState").GetString() == "42703" &&
                            childDatabase.GetProperty("created").GetBoolean() && childDatabase.GetProperty("cleanupAttempted").GetBoolean() && childDatabase.GetProperty("removed").GetBoolean() &&
                            !await database.Exists(name, token) && File.ReadAllText(child.Fact.Stderr).Contains("42703", StringComparison.Ordinal),
                            "Nonzero fixture, retained parent run identity and 42703/streams, cleanup attempted and removed owned child DB", new { exit, childReceipt });
                    }
                    var small = new Dictionary<string, string[]> { ["CASE"] = ["one", "two"] };
                    var complete = new[] { new Receipt.Assertion("CASE", "one", true), new Receipt.Assertion("CASE", "two", true) };
                    receipt.Check("PG01-09", "receipt-completeness", Receipt.Validate(complete, small).Count == 0 &&
                        Receipt.Validate(complete[..1], small).Any(x => x.StartsWith("missing:")) &&
                        Receipt.Validate([.. complete, complete[0]], small).Any(x => x.StartsWith("duplicate:")) &&
                        Receipt.Validate([.. complete, new("EXTRA", "case", true)], small).Any(x => x.StartsWith("unexpected:")) &&
                        Receipt.Validate([complete[0], new("CASE", "two", false)], small).Any(x => x.StartsWith("failed:")),
                        "Missing, duplicate, unexpected and failed required entries all reject; exact complete vector admits");
                }
                await FixtureRegressionCases.ProcessCleanup(database, receipt, report, token);
            }
        }
        catch (Exception ex)
        {
            receipt.PrimaryFailure = Receipt.Failure.From(ex);
            Console.Error.WriteLine(ex);
        }
        finally
        {
            foreach (var ownedDatabase in databases) await ownedDatabase.Cleanup();
            if (!deliberate)
            {
                try
                {
                    var purposes = receipt.Stage == PostgresStage.PG01 ? new[] { "fresh" } : CatalogContract.DatabasePurposes(receipt.CheckSet);
                    // Nested schema/upgrade work keeps its original owner in a local
                    // try/finally. Reconcile facts for every actual owner, not list scope.
                    var allOwned = receipt.Databases.Count == purposes.Length &&
                        databases.All(owned => receipt.Databases.Count(fact => fact.Name == owned.Name && fact.Purpose == owned.Purpose) == 1) &&
                        receipt.Databases.Select(x => x.Purpose).Order(StringComparer.Ordinal).SequenceEqual(purposes.Order(StringComparer.Ordinal)) &&
                        receipt.Databases.All(x => x.Created && x.CleanupAttempted && x.Removed);
                    var cleanupCase = receipt.Stage == PostgresStage.PG02 && receipt.Focused ? "PG02-14" : "PG01-09";
                    receipt.Check(cleanupCase, cleanupCase == "PG01-09" ? "cleanup-main" : "all-owned-databases", allOwned,
                        new { purposes, successfulCreationAndRemoval = true }, receipt.Databases);
                    receipt.Check(cleanupCase, cleanupCase == "PG01-09" ? "processes-stopped" : "all-owned-processes", receipt.Processes.All(x => x.ExitCode.HasValue && x.StreamsDrained),
                        "Every created process has a retained artifact identity, exit code and drained logs", receipt.Processes);
                    if (receipt.Stage == PostgresStage.PG02 && (receipt.CheckSet is PostgresCheckSet.Schema or PostgresCheckSet.Scope or PostgresCheckSet.Names or PostgresCheckSet.Uom or PostgresCheckSet.Catalog or PostgresCheckSet.Http or PostgresCheckSet.Browser) &&
                        receipt.PrimaryFailure == null && receipt.CleanupFailures.Count == 0)
                        FocusedHarnessCases.Complete(receipt);
                }
                catch (Exception ex) { receipt.CleanupFailures.Add(Receipt.Failure.From(ex)); }
                receipt.CompletenessErrors = Receipt.Validate(receipt.Assertions, receipt.Required);
            }
            receipt.Complete(deliberate);
            foreach (var process in receipt.Processes)
            {
                if (!process.StdoutDrained) receipt.UndrainedLogs.Add(Path.GetRelativePath(report, process.Stdout));
                if (!process.StderrDrained) receipt.UndrainedLogs.Add(Path.GetRelativePath(report, process.Stderr));
            }
            var undrained = receipt.UndrainedLogs.ToHashSet(StringComparer.Ordinal);
            // The adapter owns our still-open stdout/stderr streams and hashes them after this process exits.
            foreach (var log in Directory.EnumerateFiles(report, "*.log", SearchOption.AllDirectories)
                .Where(log => Path.GetFileName(log) is not ("fixture.stdout.log" or "fixture.stderr.log") &&
                    !undrained.Contains(Path.GetRelativePath(report, log))))
                receipt.LogHashes[Path.GetRelativePath(report, log)] = Receipt.Hash(log);
            receipt.Save();
        }
        return receipt.Status is "PASS" or "FOCUSED_PASS" ? 0 : 1;
    }

    // Each owner replaces only its named dispatcher branch. A declared vector is never an implemented test.
    private static async Task RunCatalogStage(PostgresCheckSet checkSet, ArtifactPlan artifacts, Receipt receipt,
        List<PostgresDatabase> databases, string report, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (checkSet is PostgresCheckSet.Schema or PostgresCheckSet.Scope or PostgresCheckSet.Names or PostgresCheckSet.Uom or PostgresCheckSet.Catalog or PostgresCheckSet.Http or PostgresCheckSet.Browser)
        {
            var database = new PostgresDatabase(receipt, disposable: true, failureProbe: false);
            databases.Add(database);
            Environment.SetEnvironmentVariable("Data__Default__ProviderName", "Npgsql");
            Environment.SetEnvironmentVariable("Data__Default__ConnectionString", database.ConnectionString);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
            Environment.SetEnvironmentVariable("DataProtection__FolderPath", Path.Combine(Directory.GetCurrentDirectory(), "pg-fixture-keys"));
            using var host = MyWHMS.Program.CreateHostBuilder(["--contentRoot", Directory.GetCurrentDirectory()]).Build();
            await database.Create(token);
            if (checkSet == PostgresCheckSet.Schema)
                await CatalogSchemaCases.Run(host.Services, database, receipt, artifacts.Current,
                    artifacts.Baseline ?? throw new InvalidOperationException("Schema requires its separately verified baseline."), report, token);
            else if (checkSet == PostgresCheckSet.Names)
            {
                await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-names", artifacts.Current, database.ConnectionString))
                {
                    var exit = await migrate.Wait(token);
                    var selected = migrate.SelectedVersions();
                    receipt.Facts["namesMigration"] = new { exit, selected, expected = CatalogContract.Versions, process = migrate.Fact };
                    receipt.Save();
                    if (exit != 0 || !selected.SequenceEqual(CatalogContract.Versions) ||
                        migrate.Fact.Artifact != artifacts.Current || !migrate.Fact.StreamsDrained)
                        throw new InvalidOperationException("The verified current application did not establish the exact Names schema.");
                }
                await CatalogNameCases.Run(host.Services, database, receipt, token);
            }
            else if (checkSet == PostgresCheckSet.Uom)
            {
                await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-uom", artifacts.Current, database.ConnectionString))
                {
                    var exit = await migrate.Wait(token);
                    var selected = migrate.SelectedVersions();
                    receipt.Facts["uomMigration"] = new { exit, selected, expected = CatalogContract.Versions, process = migrate.Fact };
                    receipt.Save();
                    if (exit != 0 || !selected.SequenceEqual(CatalogContract.Versions) ||
                        migrate.Fact.Artifact != artifacts.Current || !migrate.Fact.StreamsDrained)
                        throw new InvalidOperationException("The verified current application did not establish the exact Uom schema.");
                }
                await CatalogUnitCases.Run(host.Services, database, receipt, token);
            }
            else if (checkSet == PostgresCheckSet.Catalog)
            {
                await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-catalog", artifacts.Current, database.ConnectionString))
                {
                    var exit = await migrate.Wait(token);
                    var selected = migrate.SelectedVersions();
                    receipt.Facts["catalogMigration"] = new { exit, selected, expected = CatalogContract.Versions, process = migrate.Fact };
                    receipt.Save();
                    if (exit != 0 || !selected.SequenceEqual(CatalogContract.Versions) ||
                        migrate.Fact.Artifact != artifacts.Current || !migrate.Fact.StreamsDrained)
                        throw new InvalidOperationException("The verified current application did not establish the exact Catalog schema.");
                }
                await CatalogCrudCases.Run(host.Services, database, receipt, token);
                await CatalogNumberCases.Run(host.Services, database, receipt, token);
            }
            else if (checkSet == PostgresCheckSet.Http)
            {
                await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-http", artifacts.Current, database.ConnectionString))
                {
                    var exit = await migrate.Wait(token); var selected = migrate.SelectedVersions();
                    receipt.Facts["httpMigration"] = new { exit, selected, expected = CatalogContract.Versions, process = migrate.Fact };
                    receipt.Save();
                    if (exit != 0 || !selected.SequenceEqual(CatalogContract.Versions) || migrate.Fact.Artifact != artifacts.Current || !migrate.Fact.StreamsDrained)
                        throw new InvalidOperationException("The verified current application did not establish the exact HTTP schema.");
                }
                await CatalogHttpCases.Run(host.Services, database, receipt, artifacts.Current, report, token);
            }
            else if (checkSet == PostgresCheckSet.Browser)
            {
                await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-browser", artifacts.Current, database.ConnectionString))
                {
                    var exit = await migrate.Wait(token);
                    var selected = migrate.SelectedVersions();
                    receipt.Facts["browserMigration"] = new { exit, selected, expected = CatalogContract.Versions, process = migrate.Fact };
                    receipt.Save();
                    if (exit != 0 || !selected.SequenceEqual(CatalogContract.Versions) ||
                        migrate.Fact.Artifact != artifacts.Current || !migrate.Fact.StreamsDrained)
                        throw new InvalidOperationException("The verified current application did not establish the exact Browser schema.");
                }
                await CatalogBrowserCases.Run(database, receipt, artifacts.Current, report, token);
            }
            else
            {
                await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-scope", artifacts.Current, database.ConnectionString))
                {
                    var exit = await migrate.Wait(token);
                    var selected = migrate.SelectedVersions();
                    receipt.Facts["scopeMigration"] = new { exit, selected, expected = CatalogContract.Versions, process = migrate.Fact };
                    receipt.Save();
                    if (exit != 0 || !selected.SequenceEqual(CatalogContract.Versions) ||
                        migrate.Fact.Artifact != artifacts.Current || !migrate.Fact.StreamsDrained)
                        throw new InvalidOperationException("The verified current application did not establish the exact Scope schema.");
                }
                await WarehouseScopeCases.Run(host.Services, database, receipt, token);
            }
            return;
        }
        receipt.Facts["unimplementedCheckSet"] = checkSet.ToString();
        throw new NotSupportedException($"PG02/{checkSet} is incomplete: runtime cases have not been implemented. " +
            "The committed required vector and its outstanding Full obligations remain required.");
    }
}
