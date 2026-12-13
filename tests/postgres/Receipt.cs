using System.Security.Cryptography;
using System.Text.Json;
using Npgsql;

namespace PostgresFixture;

internal sealed class Receipt(string path, string sourceSha, string fixtureSha, bool reviewFixesOnly = false)
{
    public string SchemaVersion => "whms-pg01-local-v1";
    public string Status { get; set; } = "RUNNING";
    public string Scope => reviewFixesOnly ? "I1/I2 focused fixture regressions only; not full foundation qualification" : "PG01-01..09 local foundation; hosted PG01-10..12 pending";
    public string ArtifactSourceSha { get; } = sourceSha;
    public string FixtureSourceSha { get; } = fixtureSha;
    public string BuildProfile => "Default";
    public string StartedUtc { get; } = DateTimeOffset.UtcNow.ToString("O");
    public string? CompletedUtc { get; set; }
    public Dictionary<string, string[]> Required { get; } = reviewFixesOnly ? FoundationContract.ReviewFixesRequired : FoundationContract.Required;
    public Dictionary<string, string> Hosted { get; } = new() { ["PG01-10"] = "PENDING", ["PG01-11"] = "PENDING", ["PG01-12"] = "PENDING_COMPOSITE" };
    public List<Assertion> Assertions { get; } = [];
    public List<ProcessFact> Processes { get; } = [];
    public List<DatabaseOwnership> Databases { get; } = [];
    public Dictionary<string, object?> Facts { get; } = [];
    public Failure? PrimaryFailure { get; set; }
    public List<Failure> CleanupFailures { get; } = [];
    public List<string> CompletenessErrors { get; set; } = [];
    public Dictionary<string, string> LogHashes { get; } = [];
    public List<string> UndrainedLogs { get; } = [];
    public Dictionary<string, string> CaseStatus => Required.ToDictionary(x => x.Key, x =>
        x.Value.All(id => Assertions.Count(a => a.Case == x.Key && a.Id == id && a.Passed) == 1) ? "PASS" :
            Assertions.Any(a => a.Case == x.Key && !a.Passed) ? "FAIL" : "INCOMPLETE");
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    public void Check(string @case, string id, bool passed, object? expected = null, object? actual = null)
    {
        if (!Required.TryGetValue(@case, out var ids) || !ids.Contains(id) || Assertions.Any(a => a.Case == @case && a.Id == id))
            throw new InvalidOperationException("Unexpected or duplicate required assertion: " + @case + "/" + id);
        Assertions.Add(new(@case, id, passed, expected, actual));
        Save();
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {@case}/{id}");
        if (!passed) throw new InvalidOperationException("Required assertion failed: " + @case + "/" + id);
    }
    public void Save()
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
        File.Move(temp, path, true);
    }
    public static List<string> Validate(IEnumerable<Assertion> assertions, Dictionary<string, string[]> required)
    {
        var rows = assertions.ToArray();
        var expected = required.SelectMany(x => x.Value.Select(id => x.Key + "/" + id)).ToHashSet(StringComparer.Ordinal);
        List<string> errors = [];
        foreach (var group in rows.GroupBy(x => x.Case + "/" + x.Id))
        {
            if (!expected.Contains(group.Key)) errors.Add("unexpected:" + group.Key);
            if (group.Count() != 1) errors.Add("duplicate:" + group.Key);
            if (group.Any(x => !x.Passed)) errors.Add("failed:" + group.Key);
        }
        errors.AddRange(expected.Except(rows.Select(x => x.Case + "/" + x.Id)).Select(x => "missing:" + x));
        return errors;
    }
    public static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
    public record Assertion(string Case, string Id, bool Passed, object? Expected = null, object? Actual = null);
    public record Failure(string Type, string Message, string Detail, string? SqlState, string? Constraint, Failure? Inner)
    {
        public static Failure From(Exception ex) => new(ex.GetType().FullName!, ex.Message, ex.ToString(),
            (ex as PostgresException)?.SqlState, (ex as PostgresException)?.ConstraintName,
            ex.InnerException is { } inner ? From(inner) : null);
    }
}

internal sealed class ProcessFact(string label, string stdout, string stderr)
{
    public string Label { get; } = label;
    public string Stdout { get; } = stdout;
    public string Stderr { get; } = stderr;
    public int? Id { get; set; }
    public int? ExitCode { get; set; }
    public bool StoppedByFixture { get; set; }
    public bool StdoutDrained { get; set; }
    public bool StderrDrained { get; set; }
    public bool StreamsDrained => StdoutDrained && StderrDrained;
    public bool CleanupAttempted { get; set; }
    public double CleanupTimeoutMilliseconds { get; set; }
    public double? CleanupElapsedMilliseconds { get; set; }
    public List<Receipt.Failure> CleanupFailures { get; } = [];
}
internal sealed class DatabaseOwnership(string name)
{
    public string Name { get; } = name;
    public bool Created { get; set; }
    public bool CleanupAttempted { get; set; }
    public bool Removed { get; set; }
    public Receipt.Failure? CleanupFailure { get; set; }
}
