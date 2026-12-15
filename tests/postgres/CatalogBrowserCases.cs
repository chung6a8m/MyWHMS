using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace PostgresFixture;

// Task 8 uses one isolated publication and database for the four serial native journeys.
internal static partial class CatalogBrowserCases
{
    private sealed record DecimalCase(string Key, string Table, string Field, string Minimum, string Maximum, string Exact);
    private static readonly DecimalCase[] DecimalCases =
    [
        new("product", "Product", "UnitPrice", "0.000000", "9999999999999.999999", "9999999999999.123456"),
        new("tax", "Tax", "Percentage", "0.000000", "100.000000", "7.125001"),
        new("factor", "ProductUnitConversion", "Factor", "0.000000001", "9999999999.999999999", "9999999999.123456789")
    ];
    private sealed record Probe(DecimalCase Definition, string Expected, int Count, string Identity);
    private sealed record Observation(string Check, string Table, string Field, int Id, string Expected, string Actual);
    private const string Precision = "01R-I18N-06 display precision changes only the price list and preserves exact price on save";

    public static async Task Run(PostgresDatabase database, Receipt receipt, ApplicationArtifact artifact, string report, CancellationToken token)
    {
        var plan = JsonSerializer.Deserialize<ArtifactPlan>(File.ReadAllText(receipt.ArtifactPlanPath!), Receipt.Json)
            ?? throw new InvalidOperationException("Missing Browser artifact plan.");
        plan.Verify(receipt.Stage, receipt.CheckSet, report, receipt.ArtifactSourceSha);
        var browserInputs = new[] { "tests/masterdata/Browser/exact-decimal.mjs", "tests/masterdata/Browser/master-grid-excel.mjs",
            "tests/masterdata/Browser/accent-lookup.mjs", "tests/masterdata/Browser/warehouse-scope.mjs",
            "tests/masterdata/Browser/browser-errors.mjs", "tests/masterdata/Browser/package.json", "tests/masterdata/Browser/package-lock.json" };
        using var adapter = JsonDocument.Parse(File.ReadAllText(Path.Combine(report, "postgres-smoke.json")));
        var hashes = adapter.RootElement.GetProperty("browserInputs").EnumerateArray()
            .ToDictionary(x => x.GetProperty("path").GetString()!, x => x.GetProperty("sha256").GetString()!, StringComparer.Ordinal);
        if (hashes.Count != browserInputs.Length || browserInputs.Any(path => !hashes.TryGetValue(path, out var hash) ||
            hash != Receipt.Hash(Path.Combine(plan.SourceRepository, path))))
            throw new InvalidOperationException("Browser source inputs differ from the adapter's exact recorded bytes.");
        var playwright = Environment.GetEnvironmentVariable("MYWHMS_BROWSER_PLAYWRIGHT")
            ?? throw new InvalidOperationException("A locked Playwright installation with Chrome is required.");
        ArtifactPreflight.PlainFile(playwright);
        using (var package = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(playwright)!, "package.json"))))
            if (package.RootElement.GetProperty("version").GetString() != "1.65.1")
                throw new InvalidOperationException("Playwright version differs from the required lock.");
        var installRoot = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(playwright)!)!)!;
        if (Receipt.Hash(Path.Combine(installRoot, "package-lock.json")) != hashes["tests/masterdata/Browser/package-lock.json"])
            throw new InvalidOperationException("Installed browser lock differs from committed lock.");
        receipt.Facts["browserSourceInputs"] = hashes;
        await database.PrepareCatalogAuthentication(token);
        await using var server = ApplicationProcess.Serve(receipt, report, "browser-current", artifact, database.ConnectionString);
        await server.Ready(token);
        var browserReport = Path.Combine(report, "browser-decimal");
        Directory.CreateDirectory(browserReport);

        Dictionary<string, Probe> expected = new(StringComparer.Ordinal);
        foreach (var culture in new[] { "vi-VN", "en-US" })
            foreach (var test in DecimalCases)
            {
                expected.Add($"01R-I18N-02 {culture} {test.Key} create", new(test, test.Exact, 1, culture + "/" + test.Key));
                expected.Add($"01R-I18N-04 {culture} {test.Key} invalid input", new(test, test.Exact, 5, "vi-VN/" + test.Key));
                foreach (var boundary in new[] { ("minimum", test.Minimum), ("maximum", test.Maximum), ("exact", test.Exact) })
                    expected.Add($"01R-I18N-05 {culture} {test.Key} {boundary.Item1} save and reopen", new(test, boundary.Item2, 1, "vi-VN/" + test.Key));
            }
        expected.Add(Precision, new(DecimalCases[0], DecimalCases[0].Exact, 1, "vi-VN/product"));

        List<Observation> observations = [];
        Dictionary<string, int> identities = new(StringComparer.Ordinal);
        var sqlPath = Path.Combine(browserReport, "sql-decimal-observations.jsonl");
        var script = Path.Combine(plan.SourceRepository, browserInputs[0]);
        using var sqlEvidence = new StreamWriter(new FileStream(sqlPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        await RunBrowser(receipt, artifact, report, browserReport, script, playwright,
            server.Address!, database.Password, async request =>
            {
                var check = request.GetProperty("check").GetString()!;
                if (!expected.TryGetValue(check, out var probe) ||
                    request.GetProperty("path").GetString() != (probe.Definition.Table == "Tax" ? "Settings/" : "MasterData/") + probe.Definition.Table ||
                    request.GetProperty("field").GetString() != probe.Definition.Field + "Text" ||
                    request.GetProperty("expected").GetString() != probe.Expected ||
                    observations.Count(x => x.Check == check) >= probe.Count)
                    throw new InvalidOperationException("Unexpected, duplicate or mismatched browser SQL request.");
                var id = request.GetProperty("id").GetInt32();
                if (id <= 0) throw new InvalidOperationException("Browser SQL observation requires a positive native identity.");
                if (check.StartsWith("01R-I18N-02 ", StringComparison.Ordinal))
                {
                    if (!identities.TryAdd(probe.Identity, id) ||
                        identities.Any(x => x.Key != probe.Identity && x.Key.EndsWith("/" + probe.Definition.Key, StringComparison.Ordinal) && x.Value == id))
                        throw new InvalidOperationException("Distinct browser creates must retain distinct identities.");
                }
                else if (!identities.TryGetValue(probe.Identity, out var bound) || bound != id)
                    throw new InvalidOperationException("Browser update/rejection changed its declared identity.");
                await using var connection = await database.Open(token);
                // Identifier components come only from the fixed declaration above.
                var row = await PostgresDatabase.Row(connection,
                    $"SELECT \"{probe.Definition.Field}\" FROM dbo.\"{probe.Definition.Table}\" WHERE \"Id\"=@id",
                    token, PostgresDatabase.P("id", id));
                if (row[0] is not decimal actual || actual != decimal.Parse(probe.Expected, CultureInfo.InvariantCulture))
                    throw new InvalidOperationException("Independent persisted decimal differs from the fixed invariant.");
                var observation = new Observation(check, probe.Definition.Table, probe.Definition.Field, id, probe.Expected,
                    actual.ToString(probe.Definition.Key == "factor" ? "F9" : "F6", CultureInfo.InvariantCulture));
                observations.Add(observation);
                sqlEvidence.WriteLine(JsonSerializer.Serialize(observation, new JsonSerializerOptions(Receipt.Json) { WriteIndented = false }));
            }, token);

        var path = Path.Combine(browserReport, "exact-decimal-browser.json");
        using var browserReceipt = JsonDocument.Parse(File.ReadAllText(path));
        var root = browserReceipt.RootElement;
        if (root.GetProperty("status").GetString() != "passed" || root.GetProperty("playwright").GetString() != "1.65.1" ||
            string.IsNullOrWhiteSpace(root.GetProperty("chrome").GetString()) || !root.GetProperty("browserClosed").GetBoolean() ||
            root.GetProperty("pageErrors").GetArrayLength() != 0 || root.GetProperty("consoleErrors").GetArrayLength() != 0 ||
            expected.Any(x => observations.Count(y => y.Check == x.Key) != x.Value.Count) || identities.Count != 6)
            throw new InvalidOperationException("Incomplete exact-decimal browser or SQL evidence.");
        var checks = root.GetProperty("checks").EnumerateArray().ToArray();
        bool Has(string name) => checks.Count(x => x.GetProperty("check").GetString() == name && x.GetProperty("status").GetString() == "passed") == 1;
        receipt.Facts["browserDecimal"] = new
        {
            browserReceipt = Path.GetRelativePath(report, path), sha256 = Receipt.Hash(path),
            sqlObservations = Path.GetRelativePath(report, sqlPath), sqlSha256 = Receipt.Hash(sqlPath),
            expectedCount = expected.Values.Sum(x => x.Count), actualCount = observations.Count, identities,
            chrome = root.GetProperty("chrome").GetString(), playwright = root.GetProperty("playwright").GetString()
        };
        foreach (var culture in new[] { "vi-VN", "en-US" })
            foreach (var test in DecimalCases)
            {
                var passed = Has($"01R-I18N-02 {culture} {test.Key} create") &&
                    Has($"01R-I18N-03 {culture} {test.Key} list and reopen") &&
                    Has($"01R-I18N-04 {culture} {test.Key} invalid input") &&
                    new[] { "minimum", "maximum", "exact" }.All(boundary => Has($"01R-I18N-05 {culture} {test.Key} {boundary} save and reopen")) &&
                    (test.Key != "product" || Has(Precision));
                receipt.Check("PG02-11", (culture == "vi-VN" ? "vi" : "en") + "-" + test.Key + "-decimal", passed,
                    "Real localized native Create/Update, client rejection with zero Save dispatch, exact reopen, and independent typed SQL after every save/rejected input; product display precision preserves exact price",
                    new { culture, test.Key, exactSql = observations.Where(x => x.Check.Contains(culture + " " + test.Key + " ", StringComparison.Ordinal) ||
                        (test.Key == "product" && x.Check == Precision)).ToArray(), browserReceiptSha256 = Receipt.Hash(path) });
            }

        receipt.Save(); // Preserve the completed decimal slice if lookup fails.
        await RunAccentLookup(database, receipt, artifact, report, Path.Combine(plan.SourceRepository, browserInputs[2]),
            playwright, server.Address!, root.GetProperty("chrome").GetString()!, token);

        receipt.Save(); // Preserve the complete lookup slice if scope fails.
        await RunWarehouseScope(database, receipt, artifact, report, Path.Combine(plan.SourceRepository, browserInputs[3]),
            playwright, server.Address!, root.GetProperty("chrome").GetString()!, token);

        await RunWorkbooks(database, receipt, artifact, report, Path.Combine(plan.SourceRepository, browserInputs[1]),
            playwright, server.Address!, root.GetProperty("chrome").GetString()!, token);
        CheckBrowserHealth(receipt, report);
    }

    private sealed record LookupSlot(string Table, string Field, string Lookup);
    private static readonly LookupSlot[] LookupSlots =
    [
        new("Product", "BaseUnitMeasureId", "UnitMeasure"),
        new("Product", "ProductGroupId", "ProductGroup"),
        new("ProductUnitConversion", "UnitMeasureId", "UnitMeasure"),
        new("Customer", "CustomerGroupId", "CustomerGroup"),
        new("Customer", "CustomerCategoryId", "CustomerCategory"),
        new("Vendor", "VendorGroupId", "VendorGroup"),
        new("Vendor", "VendorCategoryId", "VendorCategory")
    ];
    private static readonly string[] LookupLabels = ["PG02 Lookup Ca", "PG02 Lookup Cá"];
    private static readonly string[] LookupVariants = ["plain", "marked"];

    private static async Task RunAccentLookup(PostgresDatabase database, Receipt receipt, ApplicationArtifact artifact,
        string report, string script, string playwright, Uri address, string chrome, CancellationToken token)
    {
        var browserReport = Path.Combine(report, "browser-lookup");
        Directory.CreateDirectory(browserReport);
        var expected = LookupSlots.SelectMany(slot => LookupVariants.Select((variant, index) =>
            (Check: $"PG02 lookup {slot.Table}/{slot.Field}/{variant}", Slot: slot, Variant: variant, Index: index)))
            .ToDictionary(x => x.Check, StringComparer.Ordinal);
        var observed = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var entityIds = new Dictionary<(string Table, string Variant), int>();
        var sqlPath = Path.Combine(browserReport, "sql-lookup-observations.jsonl");
        using var sqlEvidence = new StreamWriter(new FileStream(sqlPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };

        await RunBrowser(receipt, artifact, report, browserReport, script, playwright, address, database.Password, async request =>
        {
            var check = request.GetProperty("check").GetString()!;
            if (!expected.TryGetValue(check, out var entry) || observed.ContainsKey(check))
                throw new InvalidOperationException("Unexpected or duplicate accent lookup observation.");
            var slot = entry.Slot;
            var label = LookupLabels[entry.Index];
            var entityName = slot.Table == "ProductUnitConversion" ? "01R browser price" : $"PG02 Lookup {slot.Table} {entry.Variant}";
            if (request.GetProperty("table").GetString() != slot.Table ||
                request.GetProperty("field").GetString() != slot.Field ||
                request.GetProperty("lookup").GetString() != slot.Lookup ||
                request.GetProperty("variant").GetString() != entry.Variant ||
                request.GetProperty("entityName").GetString() != entityName ||
                request.GetProperty("createRoute").GetString() != $"/Services/MasterData/{slot.Table}/Create" ||
                request.GetProperty("createStatus").GetInt32() != 200 ||
                request.GetProperty("retrieveStatus").GetInt32() != 200 ||
                request.GetProperty("selectedLabel").GetString() != label ||
                request.GetProperty("reopenedLabel").GetString() != label ||
                !request.GetProperty("options").EnumerateArray().Select(x => x.GetString())
                    .OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(LookupLabels.OrderBy(x => x, StringComparer.Ordinal)))
                throw new InvalidOperationException("Native lookup action or exact displayed spelling differs from the fixed vector.");

            await using var connection = await database.Open(token);
            // All identifiers come from the source-authored slot list. Neither browser-provided
            // IDs nor API lookup results determine the independent expected identity.
            var pair = new int[2];
            for (var index = 0; index < LookupLabels.Length; index++)
            {
                var row = await PostgresDatabase.Row(connection,
                    $"SELECT \"Id\",\"Name\" FROM dbo.\"{slot.Lookup}\" WHERE \"Name\" COLLATE pg_catalog.\"C\"=@name",
                    token, PostgresDatabase.P("name", LookupLabels[index]));
                if (row[0] is not int pairId || pairId <= 0 || row[1] is not string stored || stored != LookupLabels[index])
                    throw new InvalidOperationException("Independent accent-pair SQL row differs from the declared spelling/identity.");
                pair[index] = pairId;
            }
            if (pair[0] == pair[1] || !request.GetProperty("seedIds").EnumerateArray().Select(x => x.GetInt32()).SequenceEqual(pair))
                throw new InvalidOperationException("Native seed identities do not match distinct independent SQL lookup identities.");
            var expectedId = pair[entry.Index];
            var postedValue = request.GetProperty("postedValue");
            var postedId = postedValue.ValueKind == JsonValueKind.Number ? postedValue.GetInt32() :
                int.Parse(postedValue.GetString()!, NumberStyles.None, CultureInfo.InvariantCulture);
            if (postedId != expectedId || new[] { "selectedId", "postedId", "retrievedId", "reopenedId" }
                    .Any(field => request.GetProperty(field).GetInt32() != expectedId))
                throw new InvalidOperationException("Native selected/posted/retrieved/reopened FK did not retain the expected distinct identity.");

            // Locate the saved row by an independent fixture name (or product/unit pair),
            // not by trusting a browser-returned EntityId. Require an exact single SQL row.
            var join = $"JOIN dbo.\"{slot.Lookup}\" r ON r.\"Id\"=e.\"{slot.Field}\"";
            var persisted = slot.Table == "ProductUnitConversion"
                ? await PostgresDatabase.Row(connection,
                    $"SELECT e.\"Id\",e.\"{slot.Field}\",r.\"Name\",p.\"BaseUnitMeasureId\" FROM dbo.\"{slot.Table}\" e {join} " +
                    "JOIN dbo.\"Product\" p ON p.\"Id\"=e.\"ProductId\" WHERE p.\"Name\" COLLATE pg_catalog.\"C\"=@name AND r.\"Name\" COLLATE pg_catalog.\"C\"=@label",
                    token, PostgresDatabase.P("name", entityName), PostgresDatabase.P("label", label))
                : await PostgresDatabase.Row(connection,
                    $"SELECT e.\"Id\",e.\"{slot.Field}\",r.\"Name\" FROM dbo.\"{slot.Table}\" e {join} WHERE e.\"Name\" COLLATE pg_catalog.\"C\"=@name",
                    token, PostgresDatabase.P("name", entityName));
            if (persisted[0] is not int entityId || entityId <= 0 ||
                persisted[1] is not int actualId || actualId != expectedId ||
                persisted[2] is not string actualLabel || actualLabel != label ||
                request.GetProperty("entityId").GetInt32() != entityId || request.GetProperty("retrievedEntityId").GetInt32() != entityId ||
                (slot.Table == "ProductUnitConversion" && (persisted[3] is not int baseId || pair.Contains(baseId))))
                throw new InvalidOperationException("Independent saved SQL identity, FK, spelling or conversion base differs from the native observation.");
            var entityKey = (slot.Table, entry.Variant);
            if (entityIds.TryGetValue(entityKey, out var boundId) ? boundId != entityId :
                entityIds.Any(x => x.Key.Table == slot.Table && x.Value == entityId))
                throw new InvalidOperationException("Lookup observations must bind each variant to a distinct native record.");
            entityIds[entityKey] = entityId;
            observed.Add(check, request.Clone());
            var evidence = new { browser = request.Clone(), sql = new { pairIds = pair, pairNames = LookupLabels,
                entityId, expectedId, actualId, actualLabel, conversionBaseId = slot.Table == "ProductUnitConversion" ? persisted[3] : null } };
            sqlEvidence.WriteLine(JsonSerializer.Serialize(evidence, new JsonSerializerOptions(Receipt.Json) { WriteIndented = false }));
        }, token, "browser-accent-lookup");

        var path = Path.Combine(browserReport, "accent-lookup-browser.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        var checks = root.GetProperty("checks").EnumerateArray().ToArray();
        var requiredChecks = expected.Keys.Concat(["PG02 lookup native sign-in", "PG02 lookup browser runtime health"])
            .OrderBy(x => x, StringComparer.Ordinal);
        if (root.GetProperty("status").GetString() != "passed" ||
            root.GetProperty("node").GetString() != "v24.23.0" || root.GetProperty("playwright").GetString() != "1.65.1" ||
            root.GetProperty("chrome").GetString() != chrome || !root.GetProperty("browserClosed").GetBoolean() ||
            root.GetProperty("pageErrors").GetArrayLength() != 0 || root.GetProperty("consoleErrors").GetArrayLength() != 0 ||
            observed.Count != 14 || entityIds.Count != 8 || checks.Any(x => x.GetProperty("status").GetString() != "passed") ||
            !checks.Select(x => x.GetProperty("check").GetString()).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(requiredChecks) ||
            checks.Where(x => expected.ContainsKey(x.GetProperty("check").GetString()!))
                .Any(x => !JsonElement.DeepEquals(x.GetProperty("observation"), observed[x.GetProperty("check").GetString()!])))
            throw new InvalidOperationException("Incomplete or mismatched native lookup browser/SQL evidence.");
        var facts = new { browserReceipt = Path.GetRelativePath(report, path), sha256 = Receipt.Hash(path),
            sqlObservations = Path.GetRelativePath(report, sqlPath), sqlSha256 = Receipt.Hash(sqlPath),
            expectedCount = expected.Count, actualCount = observed.Count, chrome, playwright = "1.65.1" };
        receipt.Facts["browserLookup"] = facts;
        receipt.Check("PG02-11", "lookup-accent-distinct-selection", true,
            "All seven native lookup slots select both distinct IDs, post through actual Create/Save, reopen and match independent SQL FK", facts);
        receipt.Check("PG02-11", "lookup-preserved-spelling", true,
            "All fourteen observations preserve both exact visible options, selected and reopened labels and independent SQL spelling", facts);
    }

    private static async Task RunBrowser(Receipt receipt, ApplicationArtifact artifact, string report, string browserReport,
        string script, string playwright, Uri address, string password, Func<JsonElement, Task> observe, CancellationToken token,
        string label = "browser-exact-decimal", object? fixture = null)
    {
        ArtifactPreflight.PlainFile(script);
        var start = new ProcessStartInfo("node") { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = browserReport };
        start.Environment.Clear();
        foreach (var pair in ApplicationProcess.ChildEnvironment(null, Environment.GetEnvironmentVariable))
            start.Environment[pair.Key] = pair.Value;
        start.Environment["MYWHMS_BROWSER_REPORT"] = browserReport;
        start.Environment["MYWHMS_BROWSER_PLAYWRIGHT"] = playwright;
        start.Environment["MYWHMS_PG02_SQL_OBSERVE"] = "1";
        if (fixture != null) start.Environment["MYWHMS_PG02_BROWSER"] = "1";
        start.ArgumentList.Add(script);
        var cleanupTimeout = TimeSpan.FromSeconds(10);
        var fact = new ProcessFact(label, Path.Combine(report, label + ".stdout.log"),
            Path.Combine(report, label + ".stderr.log"))
        { Artifact = artifact, WorkingDirectory = browserReport, ExecutionIdentity = receipt.ExecutionIdentity, CleanupTimeoutMilliseconds = cleanupTimeout.TotalMilliseconds };
        receipt.Processes.Add(fact);
        receipt.Save();
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start owned Chrome browser driver.");
        fact.Id = process.Id;
        receipt.Save();
        Exception? observationFailure = null;
        var stdout = PumpOutput();
        var stderr = PumpError();
        var drains = Task.WhenAll(stdout, stderr);
        _ = drains.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        try
        {
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { address, password, fixture }));
            await process.StandardInput.FlushAsync();
            // The shared workbook driver consumes its fixed fixture to EOF.
            // Interactive SQL observers keep the pipe open for acknowledgements.
            if (fixture != null) process.StandardInput.Close();
            await process.WaitForExitAsync(token);
            await drains.WaitAsync(token);
            if (process.ExitCode != 0 || observationFailure != null)
                throw new InvalidOperationException($"Native {label} browser or independent SQL failed; see owned browser receipts and logs.", observationFailure);
        }
        finally
        {
            // Measure the cleanup phase only, not the native browser journey.
            // Termination, exit observation and both drains share one budget.
            var elapsed = Stopwatch.StartNew();
            using var deadline = new CancellationTokenSource(cleanupTimeout);
            fact.CleanupAttempted = true;
            try
            {
                if (!process.HasExited) { fact.StoppedByFixture = true; process.Kill(entireProcessTree: true); }
            }
            catch (Exception ex) { RecordCleanupFailure("termination", ex); }
            try
            {
                await process.WaitForExitAsync(deadline.Token);
                fact.ExitCode = process.ExitCode;
                await drains.WaitAsync(deadline.Token);
            }
            catch (OperationCanceledException ex) when (deadline.IsCancellationRequested)
            {
                RecordCleanupFailure("wait/drain deadline", new TimeoutException(
                    $"Owned browser process cleanup exceeded {cleanupTimeout.TotalMilliseconds} ms.", ex));
            }
            catch (Exception ex) { RecordCleanupFailure("wait/drain", ex); }
            fact.StdoutDrained = stdout.IsCompletedSuccessfully;
            fact.StderrDrained = stderr.IsCompletedSuccessfully;
            var cleanupElapsed = elapsed.Elapsed.TotalMilliseconds;
            fact.CleanupElapsedMilliseconds = cleanupElapsed;
            if (cleanupElapsed > fact.CleanupTimeoutMilliseconds && fact.CleanupFailures.Count == 0)
                RecordCleanupFailure("elapsed budget", new TimeoutException(
                    $"Owned browser process cleanup exceeded {cleanupTimeout.TotalMilliseconds} ms."));
            receipt.Save();
        }

        // Only a successfully completed, bounded cleanup may support the browser
        // parents. On an earlier runtime exception the original failure remains
        // primary; cleanup failures are recorded separately in the receipt.
        if (fact.CleanupFailures.Count != 0 || fact.ExitCode != 0 || !fact.StreamsDrained)
            throw new InvalidOperationException("Owned browser process did not complete and drain within its cleanup contract.");

        void RecordCleanupFailure(string phase, Exception ex)
        {
            var failure = Receipt.Failure.From(new InvalidOperationException($"Owned browser process {phase} failed.", ex));
            fact.CleanupFailures.Add(failure);
            receipt.CleanupFailures.Add(failure);
        }

        async Task PumpOutput()
        {
            using var log = new StreamWriter(new FileStream(fact.Stdout, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
            while (await process.StandardOutput.ReadLineAsync() is { } line)
            {
                if (line.StartsWith("PG02-SQL ", StringComparison.Ordinal))
                {
                    bool ok = false;
                    try
                    {
                        if (observationFailure == null)
                        {
                            using var message = JsonDocument.Parse(line["PG02-SQL ".Length..]);
                            await observe(message.RootElement); ok = true;
                        }
                    }
                    catch (Exception ex) { observationFailure = ex; }
                    await process.StandardInput.WriteLineAsync(ok ? "{\"ok\":true}" : "{\"ok\":false}");
                    await process.StandardInput.FlushAsync();
                    await log.WriteLineAsync(ok ? "PG02 independent SQL observation PASS" : "PG02 independent SQL observation FAIL");
                }
                else await log.WriteLineAsync(line.Replace(password, "[redacted]", StringComparison.Ordinal));
            }
        }

        async Task PumpError()
        {
            using var log = new StreamWriter(new FileStream(fact.Stderr, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
            while (await process.StandardError.ReadLineAsync() is { } line)
                await log.WriteLineAsync(line.Replace(password, "[redacted]", StringComparison.Ordinal));
        }
    }
}
