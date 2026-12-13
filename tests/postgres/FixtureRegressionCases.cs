using System.Text.Json;

namespace PostgresFixture;

internal static class FixtureRegressionCases
{
    private const string ExpressionIndex = "IX_Pg01_UnexpectedExpression";
    private const string FirstOutput = "process probe stdout first";
    private const string SecondOutput = "process probe stdout second";
    private const string ErrorOutput = "process probe stderr";
    private const string DrainFailure = "Induced fixture drain failure after partial stdout capture.";
    private static readonly TimeSpan CleanupBound = TimeSpan.FromMilliseconds(500);
    private const int ControlledStallMilliseconds = 5000;
    private const int SchedulingToleranceMilliseconds = 1500;

    public static int ContractProbe()
    {
        // Pure in-memory contract/admission tests. No receipt is saved and no database/host/process is constructed.
        List<object> checks = [];
        try
        {
            void Assert(string id, bool passed)
            {
                checks.Add(new { id, passed });
                if (!passed) throw new InvalidOperationException("Contract probe failed: " + id);
            }
            static bool Reject(Action action)
            {
                try { action(); return false; }
                catch (ArgumentException) { return true; }
                catch (InvalidOperationException) { return true; }
                catch (NotSupportedException) { return true; }
            }
            var small = new Dictionary<string, string[]> { ["CASE"] = ["one", "two"] };
            Receipt.Assertion[] complete = [new("CASE", "one", true), new("CASE", "two", true)];
            Assert("ledger-exact", Receipt.Validate(complete, small).Count == 0);
            Assert("ledger-missing", Receipt.Validate(complete[..1], small).SequenceEqual(new[] { "missing:CASE/two" }));
            Assert("ledger-duplicate", Receipt.Validate([.. complete, complete[0]], small).Contains("duplicate:CASE/one"));
            Assert("ledger-failed", Receipt.Validate([complete[0], new("CASE", "two", false)], small).Contains("failed:CASE/two"));
            Assert("ledger-unexpected", Receipt.Validate([.. complete, new("EXTRA", "case", true)], small).Contains("unexpected:EXTRA/case"));
            Assert("ledger-empty-required", Receipt.Validate([], []).Contains("invalid:empty-required-contract"));
            Assert("ledger-duplicate-required", Receipt.Validate(complete, new() { ["CASE"] = ["one", "one", "two"] }).Contains("duplicate-required:CASE/one"));
            var full = CatalogContract.Required(PostgresCheckSet.Full);
            var fullVector = Receipt.Vector(full);
            Assert("full-contract-closed", fullVector.Length == fullVector.Distinct(StringComparer.Ordinal).Count() &&
                Receipt.Validate(full.SelectMany(x => x.Value.Select(id => new Receipt.Assertion(x.Key, id, true))), full).Count == 0);
            Assert("hosted-ledger-separate", CatalogContract.HostedRequired.Keys.SequenceEqual(new[] { "PG02-12", "PG02-13", "PG02-14" }) &&
                !full.ContainsKey("PG02-12") && !full.ContainsKey("PG02-13") &&
                !CatalogContract.HostedRequired["PG02-14"].Intersect(full["PG02-14"], StringComparer.Ordinal).Any());
            foreach (var set in Enum.GetValues<PostgresCheckSet>().Where(x => x != PostgresCheckSet.Full))
            {
                var receipt = new Receipt("contract-probe-never-written.json", new('a', 40), new('b', 40), stage: PostgresStage.PG02, checkSet: set);
                var required = receipt.Required;
                receipt.Assertions.AddRange(required.SelectMany(x => x.Value.Select(id => new Receipt.Assertion(x.Key, id, true))));
                Assert(set + "/closed-subset", receipt.RequiredVector.Length > 0 && !receipt.RequiredVector.Except(fullVector, StringComparer.Ordinal).Any());
                Assert(set + "/focused-ineligible", receipt.Complete() == "FOCUSED_PASS" && !receipt.QualificationEligible && !receipt.CompositeQualificationEligible);
                Assert(set + "/outstanding-full", receipt.OutstandingFull.SequenceEqual(fullVector.Except(receipt.CheckedVector, StringComparer.Ordinal)) && receipt.OutstandingFull.Length > 0);
                required.Clear();
                Assert(set + "/immutable-receipt-ledger", receipt.RequiredVector.Length > 0);
                receipt.Assertions.RemoveAt(0);
                Assert(set + "/missing-cannot-pass", receipt.Complete() == "FAIL" && !receipt.QualificationEligible);
                var incomplete = new Receipt("contract-probe-never-written.json", new('a', 40), new('b', 40), stage: PostgresStage.PG02, checkSet: set);
                Assert(set + "/unimplemented-incomplete", incomplete.Complete() == "FAIL" && incomplete.CompletenessErrors.Count == incomplete.RequiredVector.Length);
            }
            var changed = CatalogContract.Required(PostgresCheckSet.Full);
            changed["PG02-01"][0] = "tampered";
            Assert("immutable-source-ledger", CatalogContract.Required(PostgresCheckSet.Full)["PG02-01"][0] == "selected-types");
            var diagnosticUnion = Enum.GetValues<PostgresCheckSet>().Where(x => x != PostgresCheckSet.Full)
                .SelectMany(x => Receipt.Vector(CatalogContract.Required(x))).ToHashSet(StringComparer.Ordinal);
            Assert("diagnostic-business-union-complete", fullVector.Where(x => x.StartsWith("PG02-", StringComparison.Ordinal) && !x.StartsWith("PG02-14/", StringComparison.Ordinal)).All(diagnosticUnion.Contains));
            Assert("pg01-original-count", FoundationContract.Required.Sum(x => x.Value.Length) == 140);
            Assert("pg01-five-pg02-seven", FoundationContract.Versions.Length == 5 && CatalogContract.Versions.SequenceEqual(new long[] {
                20141103140000, 20141111113000, 20160515072600, 20161029130000, 20261105120000, 20261213010000, 20261213020000 }));
            Assert("sqlserver-historical-vector", FoundationContract.SqlVersions.Length == 28 && FoundationContract.SqlVersions.Take(4).SequenceEqual(new long[] { 20141103140000, 20141111113000, 20160515072600, 20161029130000 }));
            var lifecycle = FoundationContract.Required["PG01-07"].Where(x => x.StartsWith("permission-lifecycle/", StringComparison.Ordinal)).ToArray();
            Assert("all-44-foundation-lifecycle-checks-retained", lifecycle.Length == 44 && !lifecycle.Except(full["PG01-07"], StringComparer.Ordinal).Any());
            Assert("explicit-current-foundation-mapping", CatalogContract.FoundationMappings.Length == 10 && CatalogContract.FoundationMappings.All(x => x.PG01 != x.PG02));
            Assert("foundation-observation-defaults", FoundationContract.Tables.All(table => table.Checks == null && table.Indexes.All(index => index.Expression == null && index.Collation == null && !index.NullsNotDistinct) &&
                table.ForeignKeys.All(key => key.UpdateAction == "a" && key.DeleteAction == "a" && !key.Deferrable && !key.InitiallyDeferred && key.Validated)));
            var userTable = FoundationContract.Tables.Single(x => x.Name == "Users");
            var grantTable = CatalogContract.AddedTables.Single(x => x.Name == "UserWarehouseGrant");
            var unitTable = CatalogContract.AddedTables.Single(x => x.Name == "UnitMeasure");
            Assert("index-collation-defaults-and-explicit-key", PostgresDatabase.ExpectedIndexCollation(userTable, userTable.Indexes[0]) == "pg_catalog.default" &&
                PostgresDatabase.ExpectedIndexCollation(grantTable, grantTable.Indexes[0]) == "" &&
                PostgresDatabase.ExpectedIndexCollation(unitTable, unitTable.Indexes[0]) == "pg_catalog.C");
            Assert("source-prefix-table-shapes", CatalogContract.SourceStages.Select(x => x.Tables.Length).SequenceEqual(new[] { 0, 3, 7, 8, 9, 9, 25, 26 }));
            Assert("source-prefix-normalization-boundary", CatalogContract.SourceStages.Where(x => x.PrefixLength > 0).All(stage =>
                stage.Tables.Single(x => x.Name == "Users").Columns.Any(x => x.Name == "NormalizedUsername") == (stage.PrefixLength >= 5)));
            Assert("source-prefix-function-boundary", CatalogContract.SourceStages.All(stage => stage.Versions.SequenceEqual(CatalogContract.Versions.Take(stage.PrefixLength)) && stage.NameFunction == (stage.PrefixLength >= 6)));
            Assert("26-current-tables", CatalogContract.Tables.Length == 26 && CatalogContract.AddedTables.Length == 17 && CatalogContract.CatalogTableNames.ToHashSet().SetEquals(CatalogContract.AddedTables.Select(x => x.Name)));
            Assert("17-unique-definitions-eight-expressions", CatalogContract.AddedTables.Sum(x => x.Indexes.Length) == 17 &&
                CatalogContract.AddedTables.SelectMany(x => x.Indexes).Count(x => x.Expression == CatalogContract.NameIndexExpression && x.Collation == CatalogContract.NameComparisonCollation) == 8);
            Assert("12-fks-one-cascade", CatalogContract.AddedTables.Sum(x => x.ForeignKeys.Length) == 12 &&
                CatalogContract.AddedTables.SelectMany(x => x.ForeignKeys).Single(x => x.DeleteAction == "c").Name == "FK_UserWarehouseGrant_UserId");
            Assert("eight-checks", CatalogContract.AddedTables.Sum(x => x.Checks?.Length ?? 0) == 8);
            Assert("one-null-distinct-exception", CatalogContract.AddedTables.SelectMany(x => x.Indexes).Single(x => x.NullsNotDistinct).Name == "UX_UserWarehouseGrant_UserId_WarehouseId");
            Assert("function-metadata", CatalogContract.NameFunction is { Name: "CatalogNameKey", Arguments: "input_name text", Result: "text", Language: "sql", Volatility: "i", Strict: true, Parallel: "s", SecurityDefiner: false });
            Assert("independent-seeds", CatalogContract.CompanySeed.Count == 15 && (int)CatalogContract.CompanySeed["Id"]! == 1 && CatalogContract.NumberSeeds.Length == 5 && CatalogContract.EmptySeedTables.Length == 15);
            Assert("fixed-name-vector", CatalogContract.NameCases.Length == 53 && CatalogContract.NameCases.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() == 53 &&
                CatalogContract.NameCases.All(x => x.Equal == (x.LeftKey == x.RightKey)));
            Assert("runtime-trim-set", Enumerable.Range(0, 0x10000).Where(x => char.IsWhiteSpace((char)x)).SequenceEqual(CatalogContract.TrimCodePoints));
            Assert("named-catalog-scope", CatalogContract.NamedTables.SequenceEqual(new[] { "Warehouse", "UnitMeasure", "ProductGroup", "CustomerGroup", "CustomerCategory", "VendorGroup", "VendorCategory", "Tax" }));
            Assert("closed-capability-expectations", CatalogContract.FormColumns.Length == 17 && CatalogContract.LookupScripts.Length == 13 && CatalogContract.AdminPermissions.Length == 12 &&
                CatalogContract.OrdinaryPermissions.Contains("Warehouse:View") && !CatalogContract.LookupScripts.Contains("Lookup.MasterData.Warehouse"));
            foreach (var set in Enum.GetValues<PostgresCheckSet>())
                Assert(set + "/baseline-admission", CatalogContract.NeedsBaseline(PostgresStage.PG02, set) == (set is PostgresCheckSet.Full or PostgresCheckSet.Schema) &&
                    !CatalogContract.NeedsBaseline(PostgresStage.PG01, set));

            var root = Path.Combine(Path.GetTempPath(), "pg02-contract-probe-never-created");
            string P(string path) => Path.Combine(root, path);
            void Layout(string? baselineSource = null, string? publication = null, string? baselinePublication = null, string? report = null, string? scratch = null) =>
                ArtifactPreflight.Layout(P("source"), baselineSource, publication ?? P("current-publish"), baselinePublication, report ?? P("report"), scratch ?? P("scratch"));
            Assert("paths-local-baseline-same-source", !Reject(() => Layout(P("source"), baselinePublication: P("baseline-publish"))));
            Assert("paths-hosted-source-disjoint", !Reject(() => Layout(P("baseline-source"), baselinePublication: P("baseline-publish"))));
            Assert("paths-source-nested", Reject(() => Layout(P("source/baseline"), baselinePublication: P("baseline-publish"))));
            Assert("paths-source-ancestor", Reject(() => Layout(root, baselinePublication: P("baseline-publish"))));
            Assert("paths-publication-in-source", Reject(() => Layout(publication: P("source/published"))));
            Assert("paths-report-in-publication", Reject(() => Layout(report: P("current-publish/report"))));
            Assert("paths-publication-in-report", Reject(() => Layout(publication: P("report/published"))));
            Assert("paths-scratch-in-source", Reject(() => Layout(scratch: P("source/scratch"))));
            Assert("paths-baseline-overlaps-current", Reject(() => Layout(P("source"), baselinePublication: P("current-publish"))));
            Assert("paths-baseline-overlaps-report", Reject(() => Layout(P("source"), baselinePublication: P("report/baseline"))));
            Assert("paths-baseline-source-overlaps-scratch", Reject(() => Layout(P("scratch/baseline-source"), baselinePublication: P("baseline-publish"))));
            Assert("paths-common-prefix-is-disjoint", !Reject(() => Layout(P("source-two"), baselinePublication: P("baseline-publish"))));
            Assert("paths-relative-rejected", Reject(() => Layout(publication: "relative-publication")));
            Assert("paths-dotdot-canonicalized", Reject(() => Layout(report: P("elsewhere/../current-publish/report"))));

            var artifact = new ApplicationArtifact(P("baseline-publish"), new('a', 40), new('b', 64), new('c', 64));
            var plan = new ArtifactPlan(artifact, null, P("source"), null, null, P("current-publish"), null, P("scratch"), P("scratch/q111111111111"), new('1', 32), new('d', 64));
            Assert("artifact-focused-no-baseline", !Reject(() => plan.ValidateSelection(PostgresStage.PG02, PostgresCheckSet.Names)));
            Assert("artifact-schema-missing-baseline", Reject(() => plan.ValidateSelection(PostgresStage.PG02, PostgresCheckSet.Schema)));
            var baselinePlan = plan with { Baseline = artifact, BaselineSourceRepository = P("source"), BaselinePublishDirectory = P("baseline-publish"), BaselineToolchainSourceRef = artifact.SourceSha };
            Assert("artifact-schema-complete-baseline", !Reject(() => baselinePlan.ValidateSelection(PostgresStage.PG02, PostgresCheckSet.Schema)));
            Assert("artifact-focused-extra-baseline", Reject(() => baselinePlan.ValidateSelection(PostgresStage.PG02, PostgresCheckSet.Names)));
            Assert("artifact-partial-baseline", Reject(() => (baselinePlan with { BaselineSourceRepository = null }).ValidateSelection(PostgresStage.PG02, PostgresCheckSet.Full)));
            Assert("artifact-invalid-baseline-toolchain", Reject(() => (baselinePlan with { BaselineToolchainSourceRef = "short" }).ValidateSelection(PostgresStage.PG02, PostgresCheckSet.Full)));
            JsonElement Manifest(string? head = null, string? source = null, string profile = "Default", bool duplicateDll = false) => JsonSerializer.SerializeToElement(new
            {
                schemaVersion = 3, head = head ?? artifact.SourceSha,
                buildContext = new { activeToolchainSourceSha = artifact.SourceSha, inputs = new { sourceSha = source ?? artifact.SourceSha, buildProfile = new { name = profile }, buildProperties = new { configuration = "Release" } } },
                files = Enumerable.Repeat(new { path = "MyWHMS.Web.dll", sha256 = artifact.AssemblySha256 }, duplicateDll ? 2 : 1).ToArray()
            });
            Assert("artifact-exact-identity", !Reject(() => artifact.VerifyIdentity(Manifest(), artifact.ManifestSha256, artifact.AssemblySha256)));
            Assert("artifact-source-relabel-rejected", Reject(() => artifact.VerifyIdentity(Manifest(head: new('d', 40)), artifact.ManifestSha256, artifact.AssemblySha256)));
            Assert("artifact-effective-source-rejected", Reject(() => artifact.VerifyIdentity(Manifest(source: new('d', 40)), artifact.ManifestSha256, artifact.AssemblySha256)));
            Assert("artifact-manifest-hash-rejected", Reject(() => artifact.VerifyIdentity(Manifest(), new('d', 64), artifact.AssemblySha256)));
            Assert("artifact-dll-hash-rejected", Reject(() => artifact.VerifyIdentity(Manifest(), artifact.ManifestSha256, new('d', 64))));
            Assert("artifact-profile-rejected", Reject(() => artifact.VerifyIdentity(Manifest(profile: "LaptopWinX64"), artifact.ManifestSha256, artifact.AssemblySha256)));
            Assert("artifact-toolchain-source-rejected", Reject(() => artifact.VerifyIdentity(Manifest(), artifact.ManifestSha256, artifact.AssemblySha256, new('d', 40))));
            Assert("artifact-duplicate-dll-rejected", Reject(() => artifact.VerifyIdentity(Manifest(duplicateDll: true), artifact.ManifestSha256, artifact.AssemblySha256)));
            Assert("artifact-full-source-required", Reject(() => (artifact with { SourceSha = "aaaaaaa" }).VerifyIdentity(Manifest(), artifact.ManifestSha256, artifact.AssemblySha256)));
            string[] BaseArgs() => [P("report"), new('a', 40), new('b', 40), "--disposable", "--artifacts", P("artifacts.json")];
            Assert("cli-pg01-default", FixtureOptions.Parse(BaseArgs()).Stage == PostgresStage.PG01);
            Assert("cli-pg02-closed-set", FixtureOptions.Parse([.. BaseArgs(), "--stage", "PG02", "--check-set", "Names"]).CheckSet == PostgresCheckSet.Names);
            Assert("cli-unknown-stage", Reject(() => FixtureOptions.Parse([.. BaseArgs(), "--stage", "PG03"])));
            Assert("cli-numeric-stage", Reject(() => FixtureOptions.Parse([.. BaseArgs(), "--stage", "1"])));
            Assert("cli-arbitrary-case-filter", Reject(() => FixtureOptions.Parse([.. BaseArgs(), "--case", "PG02-01"])));
            Assert("cli-duplicate-set", Reject(() => FixtureOptions.Parse([.. BaseArgs(), "--check-set", "Full", "--check-set", "Full"])));
            Assert("cli-pg01-focused-rejected", Reject(() => FixtureOptions.Parse([.. BaseArgs(), "--check-set", "Names"])));
            Assert("cli-pg02-review-fixes-rejected", Reject(() => FixtureOptions.Parse([.. BaseArgs(), "--stage", "PG02", "--review-fixes"])));
            Console.WriteLine(JsonSerializer.Serialize(new { schemaVersion = "whms-pg02-contract-probe-v1", status = "PASS", checks,
                scope = "Pure synthetic ledger/path/artifact contract checks; no database, application host or child process launched",
                fixtureRequiredCounts = Enum.GetValues<PostgresCheckSet>().ToDictionary(x => x.ToString(), x => CatalogContract.Required(x).Sum(y => y.Value.Length)),
                hostedRequired = CatalogContract.HostedRequired, qualificationEligible = false }, Receipt.Json));
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { schemaVersion = "whms-pg02-contract-probe-v1", status = "FAIL", checks, failure = Receipt.Failure.From(ex), qualificationEligible = false }, Receipt.Json));
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    public static int ProcessProbe()
    {
        Console.WriteLine(FirstOutput);
        Console.WriteLine(SecondOutput);
        Console.Error.WriteLine(ErrorOutput);
        return 0;
    }

    public static async Task Focused(PostgresDatabase database, Receipt receipt, string report, CancellationToken token)
    {
        await database.Create(token);
        await using (var migrate = ApplicationProcess.Migration(receipt, report, "focused-migrate", receipt.CurrentArtifact!, database.ConnectionString))
            if (await migrate.Wait(token) != 0 || !migrate.SelectedVersions().SequenceEqual(FoundationContract.Versions))
                throw new InvalidOperationException("Focused regression database migration did not match the independent contract.");
        await database.ObserveSchema(token);
        await ExpressionIndexRejected(database, receipt, token);
    }

    public static async Task ExpressionIndexRejected(PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        await using var connection = await database.Open(token);
        var expected = FoundationContract.Tables.Single(x => x.Name == "Users").Indexes.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();
        var before = await PostgresDatabase.ObserveIndexes(connection, "Users", token, receipt.Stage);
        await PostgresDatabase.Execute(connection, $"CREATE INDEX \"{ExpressionIndex}\" ON dbo.\"Users\" (lower(\"Username\"))", token);
        Receipt.Failure? rejected = null;
        try { await PostgresDatabase.ObserveIndexes(connection, "Users", token, receipt.Stage); }
        catch (InvalidOperationException ex) when (ex.Message == $"Unexpected invalid, partial or expression index: dbo.Users.{ExpressionIndex}.")
        { rejected = Receipt.Failure.From(ex); }
        await PostgresDatabase.Execute(connection, $"DROP INDEX dbo.\"{ExpressionIndex}\"", token);
        var after = await PostgresDatabase.ObserveIndexes(connection, "Users", token, receipt.Stage);
        receipt.Check("PG01-04", "expression-index-rejected", before.SequenceEqual(expected) && rejected != null && after.SequenceEqual(expected),
            new { clean = expected, rejectedIndex = ExpressionIndex, restored = expected }, new { before, rejected, after });
    }

    public static async Task FailWithProcessCleanup(PostgresDatabase database, Receipt receipt, string report, CancellationToken token)
    {
        var failedReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stalledReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task FailedDrain(StreamReader input, string path, CancellationToken drainToken)
        {
            if (!path.EndsWith(".stdout.log", StringComparison.Ordinal)) { await ApplicationProcess.Drain(input, path, drainToken); return; }
            var line = await input.ReadLineAsync(drainToken);
            await File.WriteAllTextAsync(path, line + "\n", drainToken);
            failedReady.TrySetResult();
            throw new IOException(DrainFailure);
        }
        async Task StalledDrain(StreamReader input, string path, CancellationToken drainToken)
        {
            await ApplicationProcess.Drain(input, path, drainToken);
            if (!path.EndsWith(".stdout.log", StringComparison.Ordinal)) return;
            stalledReady.TrySetResult();
            // Finite, controlled uncooperative completion after the real log has closed. The old unbounded await takes five seconds.
            await Task.Delay(ControlledStallMilliseconds, CancellationToken.None);
        }
        receipt.Facts["controlledDrainStallMilliseconds"] = ControlledStallMilliseconds;
        await using var failed = ApplicationProcess.Probe(receipt, report, "failed-drain", FailedDrain, CleanupBound);
        await using var stalled = ApplicationProcess.Probe(receipt, report, "stalled-drain", StalledDrain, CleanupBound);
        await Task.WhenAll(failedReady.Task, stalledReady.Task).WaitAsync(TimeSpan.FromSeconds(10), token);
        await using var connection = await database.Open(token);
        // This actual database error must survive both process disposals unchanged.
        await PostgresDatabase.Execute(connection, "SELECT pg01_deliberate_missing_column", token);
        throw new InvalidOperationException("The primary SQL error was not raised.");
    }

    private static bool HasFailure(JsonElement failure, string type, string? message = null) =>
        failure.ValueKind == JsonValueKind.Object &&
        ((failure.GetProperty("type").GetString() == type && (message == null || failure.GetProperty("message").GetString() == message)) ||
        HasFailure(failure.GetProperty("inner"), type, message));

    public static async Task ProcessCleanup(PostgresDatabase database, Receipt receipt, string report, CancellationToken token)
    {
        var childReport = Path.Combine(report, "process-cleanup-failure");
        Directory.CreateDirectory(childReport);
        await using var child = ApplicationProcess.FailureChild(receipt, report, childReport, cleanupFailure: true);
        var exit = await child.Wait(token);
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(childReport, "fixture.json")));
        var result = document.RootElement.Clone();
        var primary = result.GetProperty("primaryFailure");
        var cleanup = result.GetProperty("cleanupFailures").EnumerateArray().ToArray();
        var owned = result.GetProperty("databases").EnumerateArray().Single();
        var processes = result.GetProperty("processes").EnumerateArray().ToArray();
        var failed = processes.Single(x => x.GetProperty("label").GetString() == "failed-drain");
        var stalled = processes.Single(x => x.GetProperty("label").GetString() == "stalled-drain");
        var partial = File.ReadAllText(failed.GetProperty("stdout").GetString()!);
        var undrained = result.GetProperty("undrainedLogs").EnumerateArray().Select(x => x.GetString()).ToArray();
        receipt.UndrainedLogs.AddRange(undrained.Select(x => Path.GetRelativePath(report, Path.Combine(childReport, x!))));
        receipt.Check("PG01-09", "primary-process-cleanup", exit == 1 && result.GetProperty("status").GetString() == "FAIL" &&
            primary.GetProperty("type").GetString() == "Npgsql.PostgresException" && primary.GetProperty("sqlState").GetString() == "42703" &&
            primary.GetProperty("message").GetString()!.Contains("pg01_deliberate_missing_column", StringComparison.Ordinal) &&
            cleanup.Length == 2 && cleanup.Any(x => HasFailure(x, "System.IO.IOException", DrainFailure)) && cleanup.Any(x => HasFailure(x, "System.TimeoutException")) &&
            owned.GetProperty("created").GetBoolean() && owned.GetProperty("cleanupAttempted").GetBoolean() && owned.GetProperty("removed").GetBoolean() &&
            !await database.Exists(owned.GetProperty("name").GetString()!, token) &&
            processes.All(x => x.GetProperty("exitCode").GetInt32() == 0 && x.GetProperty("cleanupAttempted").GetBoolean()) &&
            partial.Contains(FirstOutput, StringComparison.Ordinal) && !partial.Contains(SecondOutput, StringComparison.Ordinal) &&
            File.ReadAllText(failed.GetProperty("stderr").GetString()!).Contains(ErrorOutput, StringComparison.Ordinal) &&
            undrained.Contains("failed-drain.stdout.log") && undrained.Contains("stalled-drain.stdout.log") &&
            !result.GetProperty("logHashes").TryGetProperty("failed-drain.stdout.log", out _) &&
            !result.GetProperty("logHashes").TryGetProperty("stalled-drain.stdout.log", out _),
            "Original SQLSTATE 42703 survives separate failed/stalled process drains; partial logs, actual exits and owned DB cleanup retained", new { exit, childReceipt = result });
        var elapsed = stalled.GetProperty("cleanupElapsedMilliseconds").GetDouble();
        var bound = stalled.GetProperty("cleanupTimeoutMilliseconds").GetDouble();
        receipt.Check("PG01-09", "stalled-drain-bound", bound == CleanupBound.TotalMilliseconds && elapsed >= bound * 0.75 &&
            elapsed < bound + SchedulingToleranceMilliseconds && !stalled.GetProperty("stdoutDrained").GetBoolean() &&
            stalled.GetProperty("stderrDrained").GetBoolean() && stalled.GetProperty("exitCode").GetInt32() == 0 &&
            stalled.GetProperty("cleanupFailures").EnumerateArray().Any(x => HasFailure(x, "System.TimeoutException")) &&
            result.GetProperty("facts").GetProperty("controlledDrainStallMilliseconds").GetInt32() == ControlledStallMilliseconds,
            new { cleanupBoundMilliseconds = bound, schedulingToleranceMilliseconds = SchedulingToleranceMilliseconds, controlledStallMilliseconds = ControlledStallMilliseconds },
            new { elapsedMilliseconds = elapsed, process = stalled, markedUndrained = undrained });
    }
}
