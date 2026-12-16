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
            !PostgresSelections.Admitted(stage, set) || (flags.ContainsKey("--review-fixes") && stage != PostgresStage.PG01) ||
            (flags.ContainsKey("--process-cleanup-failure") && !flags.ContainsKey("--failure-probe")) ||
            (stage == PostgresStage.PG03A && (!flags.ContainsKey("--stage") || !flags.ContainsKey("--check-set") ||
                flags.ContainsKey("--failure-probe") || flags.ContainsKey("--process-cleanup-failure") ||
                args[1] != args[2])))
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
        if (args.Length > 0 && args[0] == "--pg03a-key-probe") return PG03ALockProbe.KeyProcess(args[1..]);
        if (args.Length > 0 && args[0] == "--pg03a-initial-red") return await PG03AInitialRed.Run(args[1..]);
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
        if (options.Stage == PostgresStage.PG03A)
            return await PG03ALockProbe.Run(options, artifacts);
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
        var minutes = options.Stage == PostgresStage.PG02 && !receipt.Focused && !deliberate ? 15 : 8;
        receipt.Facts["deadlineMinutes"] = minutes;
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(minutes));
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
                    await CheckCommandFailure(database, artifacts, receipt, report, snapshot, token);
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
                    await CheckFailureProbes(database, receipt, report, token);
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
                        receipt.Databases.Select(x => x.Name).Distinct(StringComparer.Ordinal).Count() == purposes.Length &&
                        receipt.Databases.Select(x => x.Purpose).SequenceEqual(purposes, StringComparer.Ordinal) &&
                        receipt.Databases.All(x => x.Created && x.CleanupAttempted && x.Removed && x.CleanupFailure == null);
                    var stopped = receipt.Processes.All(x => x.Id.HasValue && x.ExitCode.HasValue && x.CleanupAttempted &&
                        x.StreamsDrained && x.CleanupFailures.Count == 0);
                    void Owners(string group, string db, string processes)
                    {
                        receipt.Check(group, db, allOwned, new { purposes, successfulCreationAndRemoval = true }, receipt.Databases);
                        receipt.Check(group, processes, stopped, "Every owned process exited and both streams drained", receipt.Processes);
                    }
                    if (receipt.Stage == PostgresStage.PG01 || !receipt.Focused)
                        Owners("PG01-09", "cleanup-main", "processes-stopped");
                    if (receipt.Stage == PostgresStage.PG02)
                    {
                        Owners("PG02-14", "all-owned-databases", "all-owned-processes");
                        // A failed terminal browser observation must remain visible. Still reconcile
                        // independent source, ownership and ledger facts when all business rows exist.
                        var pending = receipt.Required.Where(x => x.Key != "PG02-14")
                            .SelectMany(x => x.Value.Select(id => x.Key + "/" + id)).Except(receipt.CheckedVector, StringComparer.Ordinal);
                        if (!pending.Any() && receipt.CleanupFailures.Count == 0)
                        {
                            if (receipt.Focused) FocusedHarnessCases.Complete(receipt);
                            else FocusedHarnessCases.CompleteFull(receipt);
                        }
                    }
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

    private static async Task CheckCommandFailure(PostgresDatabase database, ArtifactPlan artifacts, Receipt receipt,
        string report, string snapshot, CancellationToken token)
    {
        await using (var mismatch = ApplicationProcess.Migration(receipt, report, "migrate-rejected", artifacts.Current, database.ConnectionString, "SqlServer2012"))
        {
            var exit = await mismatch.Wait(token);
            var stderr = File.ReadAllText(mismatch.Fact.Stderr);
            var stdout = File.ReadAllText(mismatch.Fact.Stdout);
            receipt.Check("PG01-09", "command-failure", exit == 1 && mismatch.Fact.Artifact == artifacts.Current && mismatch.Fact.StreamsDrained &&
                stderr.Contains("Migration failed: Unsupported migration provider or dialect", StringComparison.Ordinal) &&
                mismatch.SelectedVersions().Length == 0 && snapshot == await database.Snapshot(token),
                "Nonzero real migrate, original provider error, zero selected migrations and preserved database", new { exit, original = stderr, stdout });
        }
    }

    private static async Task CheckFailureProbes(PostgresDatabase database, Receipt receipt, string report, CancellationToken token)
    {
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

    private static async Task RunCatalogStage(PostgresCheckSet checkSet, ArtifactPlan artifacts, Receipt receipt,
        List<PostgresDatabase> databases, string report, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (checkSet != PostgresCheckSet.Full)
        {
            var database = new PostgresDatabase(receipt, disposable: true, failureProbe: false);
            databases.Add(database);
            await RunGroup(checkSet, database, artifacts, receipt, report, token);
            return;
        }

        if (!CatalogFullPlan.Closed()) throw new InvalidOperationException("The Full plan must partition exactly 591 required checks.");
        List<CatalogFullPlan.Phase> phases = [];
        receipt.Facts["fullPhases"] = phases;
        foreach (var group in CatalogFullPlan.Groups)
        {
            token.ThrowIfCancellationRequested();
            var phase = new CatalogFullPlan.Phase(group, receipt);
            phases.Add(phase);
            receipt.Save();
            PostgresDatabase? database = null;
            bool returned = false;
            try
            {
                database = new(receipt, disposable: true, failureProbe: false, purpose: group.Purpose);
                databases.Add(database);
                await RunGroup(group.Selector, database, artifacts, receipt, report, token);
                token.ThrowIfCancellationRequested();
                returned = true;
            }
            finally
            {
                // The group host has been disposed. Schema also owns a nested upgrade database.
                if (database != null) await database.Cleanup();
                phase.Finish(returned);
            }
            if (phase.Status != "PASS")
                throw new InvalidOperationException($"Incomplete {group.Selector} ledger or unreleased resources: {string.Join(", ", phase.Errors)}");
        }
    }

    private static async Task RunGroup(PostgresCheckSet selector, PostgresDatabase database, ArtifactPlan artifacts,
        Receipt receipt, string report, CancellationToken token)
    {
        Environment.SetEnvironmentVariable("Data__Default__ProviderName", "Npgsql");
        Environment.SetEnvironmentVariable("Data__Default__ConnectionString", database.ConnectionString);
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
        Environment.SetEnvironmentVariable("DataProtection__FolderPath", Path.Combine(Directory.GetCurrentDirectory(), "pg-fixture-keys"));
        using var host = MyWHMS.Program.CreateHostBuilder(["--contentRoot", Directory.GetCurrentDirectory()]).Build();
        await database.Create(token);
        if (selector == PostgresCheckSet.Schema)
        {
            if (!receipt.Focused) await database.CleanupGuard(token);
            await CatalogSchemaCases.Run(host.Services, database, receipt, artifacts.Current,
                artifacts.Baseline ?? throw new InvalidOperationException("Schema requires its separately verified baseline."), report, token);
            if (!receipt.Focused)
            {
                await CheckCommandFailure(database, artifacts, receipt, report, await database.Snapshot(token), token);
                await CheckFailureProbes(database, receipt, report, token);
                await FixtureRegressionCases.ProcessCleanup(database, receipt, report, token);
            }
            return;
        }

        var name = selector.ToString().ToLowerInvariant();
        await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-" + name, artifacts.Current, database.ConnectionString))
        {
            var exit = await migrate.Wait(token);
            var selected = migrate.SelectedVersions();
            receipt.Facts[name + "Migration"] = new { exit, selected, expected = CatalogContract.Versions, process = migrate.Fact };
            receipt.Save();
            if (exit != 0 || !selected.SequenceEqual(CatalogContract.Versions) || migrate.Fact.Artifact != artifacts.Current || !migrate.Fact.StreamsDrained)
                throw new InvalidOperationException($"The verified current application did not establish the exact {selector} schema.");
        }
        switch (selector)
        {
            case PostgresCheckSet.Scope:
                if (!receipt.Focused) await database.TypedValues(token);
                await WarehouseScopeCases.Run(host.Services, database, receipt, token);
                break;
            case PostgresCheckSet.Names:
                await CatalogNameCases.Run(host.Services, database, receipt, token);
                break;
            case PostgresCheckSet.Uom:
                await CatalogUnitCases.Run(host.Services, database, receipt, token);
                break;
            case PostgresCheckSet.Catalog:
                await CatalogCrudCases.Run(host.Services, database, receipt, token);
                await CatalogNumberCases.Run(host.Services, database, receipt, token);
                break;
            case PostgresCheckSet.Http:
                await CatalogHttpCases.Run(host.Services, database, receipt, artifacts.Current, report, token);
                break;
            case PostgresCheckSet.Browser:
                await CatalogBrowserCases.Run(database, receipt, artifacts.Current, report, token);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(selector));
        }
    }
}
