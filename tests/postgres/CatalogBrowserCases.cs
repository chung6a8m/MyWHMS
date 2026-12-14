using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace PostgresFixture;

// Task 8 first executable slice. The Browser selection remains the closed 26-row
// contract; the unimplemented parents are not replaced with passing placeholders.
internal static class CatalogBrowserCases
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
            "tests/masterdata/Browser/package.json", "tests/masterdata/Browser/package-lock.json" };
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

        // Deliberately keep the remaining original vector unverified. The health
        // of the decimal journey is not the health of the entire Browser suite.
        receipt.Facts["browserOutstanding"] = receipt.Required["PG02-11"].Except(receipt.Assertions.Where(x => x.Case == "PG02-11").Select(x => x.Id)).ToArray();
        receipt.Save();
        throw new NotSupportedException("Task 8 decimal slice finished; native lookup, scope, XLSX and whole-suite browser health remain mandatory and unimplemented.");
    }

    private static async Task RunBrowser(Receipt receipt, ApplicationArtifact artifact, string report, string browserReport,
        string script, string playwright, Uri address, string password, Func<JsonElement, Task> observe, CancellationToken token)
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
        start.ArgumentList.Add(script);
        var cleanupTimeout = TimeSpan.FromSeconds(10);
        var fact = new ProcessFact("browser-exact-decimal", Path.Combine(report, "browser-exact-decimal.stdout.log"),
            Path.Combine(report, "browser-exact-decimal.stderr.log"))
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
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { address, password }));
            await process.StandardInput.FlushAsync();
            await process.WaitForExitAsync(token);
            await drains.WaitAsync(token);
            if (process.ExitCode != 0 || observationFailure != null)
                throw new InvalidOperationException("Native exact-decimal browser or independent SQL failed; see owned browser receipts and logs.", observationFailure);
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

        // Only a successfully completed, bounded cleanup may support the decimal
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
