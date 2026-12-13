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
        await using (var migrate = ApplicationProcess.Migration(receipt, report, "focused-migrate", database.ConnectionString))
            if (await migrate.Wait(token) != 0 || !migrate.SelectedVersions().SequenceEqual(FoundationContract.Versions))
                throw new InvalidOperationException("Focused regression database migration did not match the independent contract.");
        await database.ObserveSchema(token);
        await ExpressionIndexRejected(database, receipt, token);
    }

    public static async Task ExpressionIndexRejected(PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        await using var connection = await database.Open(token);
        var expected = FoundationContract.Tables.Single(x => x.Name == "Users").Indexes.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();
        var before = await PostgresDatabase.ObserveIndexes(connection, "Users", token);
        await PostgresDatabase.Execute(connection, $"CREATE INDEX \"{ExpressionIndex}\" ON dbo.\"Users\" (lower(\"Username\"))", token);
        Receipt.Failure? rejected = null;
        try { await PostgresDatabase.ObserveIndexes(connection, "Users", token); }
        catch (InvalidOperationException ex) when (ex.Message == $"Unexpected invalid, partial or expression index: dbo.Users.{ExpressionIndex}.")
        { rejected = Receipt.Failure.From(ex); }
        await PostgresDatabase.Execute(connection, $"DROP INDEX dbo.\"{ExpressionIndex}\"", token);
        var after = await PostgresDatabase.ObserveIndexes(connection, "Users", token);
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
