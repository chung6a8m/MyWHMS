using System.Security.Cryptography;
using System.Text.Json;
using Npgsql;

namespace PostgresFixture;

internal sealed class Receipt
{
    private readonly string path;
    private readonly bool reviewFixesOnly;
    private readonly Dictionary<string, string[]> required;
    public Receipt(string path, string sourceSha, string fixtureSha, bool reviewFixesOnly = false,
        PostgresStage stage = PostgresStage.PG01, PostgresCheckSet checkSet = PostgresCheckSet.Full)
    {
        if (!PostgresSelections.Admitted(stage, checkSet) || (reviewFixesOnly && stage != PostgresStage.PG01))
            throw new ArgumentException("Unsupported stage/check-set admission.");
        this.path = path;
        this.reviewFixesOnly = reviewFixesOnly;
        Stage = stage;
        CheckSet = checkSet;
        ArtifactSourceSha = sourceSha;
        FixtureSourceSha = fixtureSha;
        ExecutionIdentity = FixtureExecutionIdentity.Capture(Environment.GetEnvironmentVariable);
        required = Clone(stage switch
        {
            PostgresStage.PG03A => TransactionContract.Required(TransactionSelection.Locks),
            PostgresStage.PG02 => CatalogContract.Required(checkSet),
            _ => reviewFixesOnly ? FoundationContract.ReviewFixesRequired : FoundationContract.Required
        });
    }
    public PostgresStage Stage { get; }
    public PostgresCheckSet CheckSet { get; }
    public string SchemaVersion => Stage switch
    {
        PostgresStage.PG03A => "whms-pg03a-fixture-v1",
        PostgresStage.PG02 => "whms-pg02-fixture-v1",
        _ => "whms-pg01-local-v1"
    };
    public string Status { get; set; } = "RUNNING";
    public bool Focused => reviewFixesOnly || CheckSet != PostgresCheckSet.Full;
    public bool QualificationEligible => !Focused && Status == "PASS" && PrimaryFailure == null && CleanupFailures.Count == 0 &&
        CompletenessErrors.Count == 0 && Validate(Assertions, required).Count == 0;
    public bool CompositeQualificationEligible => false; // Joined external receipts are owned by the coordinator, not this executable.
    public FixtureExecutionIdentity ExecutionIdentity { get; }
    public string ExecutionEnvironment => ExecutionIdentity.Environment;
    public string Scope => Stage switch
    {
        PostgresStage.PG03A => "PG03A/Locks closed Task 2 selection; ineligible for PG03A Full and hosted/composite qualification",
        PostgresStage.PG02 => Focused ? $"PG02/{CheckSet} closed diagnostic; ineligible for Full qualification" :
            "PG02 Full fixture obligations in the recorded environment; hosted/composite obligations separate",
        _ => reviewFixesOnly ? "Closed migration/schema/process review regressions; ineligible for Full foundation qualification" :
            "PG01-01..09 foundation in the recorded environment; hosted PG01-10..12 separate"
    };
    public string ArtifactSourceSha { get; }
    public string FixtureSourceSha { get; }
    public ApplicationArtifact? CurrentArtifact { get; set; }
    public ApplicationArtifact? BaselineArtifact { get; set; }
    public string? ArtifactPlanPath { get; set; }
    public string BuildProfile => "Default";
    public string StartedUtc { get; } = DateTimeOffset.UtcNow.ToString("O");
    public string? CompletedUtc { get; set; }
    public Dictionary<string, string[]> Required => Clone(required);
    public string[] RequiredVector => Vector(required);
    public string[] CheckedVector => Assertions.Select(x => x.Case + "/" + x.Id).ToArray();
    public string[] OutstandingFull
    {
        get
        {
            var passed = Assertions.GroupBy(x => x.Case + "/" + x.Id, StringComparer.Ordinal)
                .Where(g => g.Count() == 1 && g.Single().Passed).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
            return Vector(Stage switch
            {
                PostgresStage.PG03A => TransactionContract.Required(TransactionSelection.Full),
                PostgresStage.PG02 => CatalogContract.Required(PostgresCheckSet.Full),
                _ => FoundationContract.Required
            })
                .Where(key => !passed.Contains(key)).ToArray();
        }
    }
    public Dictionary<string, string[]> HostedRequired => Stage switch
    {
        PostgresStage.PG03A => TransactionContract.Required(TransactionSelection.Hosted),
        PostgresStage.PG02 => CatalogContract.HostedRequired,
        _ => new() { ["PG01-10"] = ["hosted-postgres"], ["PG01-11"] = ["hosted-sqlserver"], ["PG01-12"] = ["composite"] }
    };
    public Dictionary<string, string> Hosted => HostedRequired.ToDictionary(x => x.Key, x => x.Key is "PG01-12" or "PG02-14" or "PG03A-12" ? "PENDING_COMPOSITE" : "PENDING");
    public List<Assertion> Assertions { get; } = [];
    public List<ProcessFact> Processes { get; } = [];
    public List<DatabaseOwnership> Databases { get; } = [];
    public Dictionary<string, object?> Facts { get; } = [];
    public Failure? PrimaryFailure { get; set; }
    public List<Failure> CleanupFailures { get; } = [];
    public List<string> CompletenessErrors { get; set; } = [];
    public Dictionary<string, string> LogHashes { get; } = [];
    public List<string> UndrainedLogs { get; } = [];
    public Dictionary<string, string> CaseStatus => required.ToDictionary(x => x.Key, x =>
    {
        var errors = Validate(Assertions.Where(a => a.Case == x.Key), new() { [x.Key] = x.Value });
        return errors.Count == 0 ? "PASS" : errors.All(e => e.StartsWith("missing:", StringComparison.Ordinal)) ? "INCOMPLETE" : "FAIL";
    });
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };
    public static Dictionary<string, string[]> Clone(Dictionary<string, string[]> vector) => vector.ToDictionary(x => x.Key, x => x.Value.ToArray(), StringComparer.Ordinal);
    public static string[] Vector(Dictionary<string, string[]> vector) => vector.SelectMany(x => x.Value.Select(id => x.Key + "/" + id)).ToArray();
    public bool HasSameExecutionIdentity(JsonElement child) =>
        child.TryGetProperty("executionEnvironment", out var environment) && environment.GetString() == ExecutionEnvironment &&
        child.TryGetProperty("executionIdentity", out var identity) && identity.Deserialize<FixtureExecutionIdentity>(Json) == ExecutionIdentity;
    public string Complete(bool deliberateFailure = false)
    {
        CompletenessErrors = Validate(Assertions, required);
        Status = !deliberateFailure && PrimaryFailure == null && CleanupFailures.Count == 0 && CompletenessErrors.Count == 0
            ? Focused ? "FOCUSED_PASS" : "PASS" : "FAIL";
        CompletedUtc = DateTimeOffset.UtcNow.ToString("O");
        return Status;
    }
    public void Check(string @case, string id, bool passed, object? expected = null, object? actual = null)
    {
        Record(@case, id, passed, expected, actual);
        if (!passed) throw new InvalidOperationException("Required assertion failed: " + @case + "/" + id);
    }
    // The terminal row is a verdict. Preserve the original failed assertion and keep cleanup errors separate.
    public void RecordVector(bool passed, object actual) => Record("PG02-14", "checked-vector", passed,
        "Exactly one successful observation per required row, complete ordered phases and no primary or cleanup failure", actual);
    private void Record(string @case, string id, bool passed, object? expected, object? actual)
    {
        if (!required.TryGetValue(@case, out var ids) || !ids.Contains(id) || Assertions.Any(a => a.Case == @case && a.Id == id))
            throw new InvalidOperationException("Unexpected or duplicate required assertion: " + @case + "/" + id);
        Assertions.Add(new(@case, id, passed, expected, actual));
        Save();
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {@case}/{id}");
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
        var vector = Vector(required);
        var expected = vector.ToHashSet(StringComparer.Ordinal);
        List<string> errors = [];
        if (required.Count == 0 || required.Any(x => string.IsNullOrWhiteSpace(x.Key) || x.Value.Length == 0 || x.Value.Any(string.IsNullOrWhiteSpace)))
            errors.Add("invalid:empty-required-contract");
        errors.AddRange(vector.GroupBy(x => x, StringComparer.Ordinal).Where(x => x.Count() != 1).Select(x => "duplicate-required:" + x.Key));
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

// Capture the nonsecret run identity once. Fixture children receive these exact values,
// rather than inferring a new identity from the sanitized application environment.
internal sealed record FixtureExecutionIdentity(string? RunId, string? RunAttempt, string? SourceSha,
    string? Repository, string? Workflow, string? Job)
{
    public string Environment => RunId == null ? "LOCAL" : "HOSTED";
    public static FixtureExecutionIdentity Capture(Func<string, string?> read)
    {
        string? Value(string name) => read(name) is { Length: > 0 } value ? value : null;
        return new(Value("GITHUB_RUN_ID"), Value("GITHUB_RUN_ATTEMPT"), Value("GITHUB_SHA"),
            Value("GITHUB_REPOSITORY"), Value("GITHUB_WORKFLOW"), Value("GITHUB_JOB"));
    }
    public Dictionary<string, string> Variables() => new Dictionary<string, string?>
    {
        ["GITHUB_RUN_ID"] = RunId, ["GITHUB_RUN_ATTEMPT"] = RunAttempt, ["GITHUB_SHA"] = SourceSha,
        ["GITHUB_REPOSITORY"] = Repository, ["GITHUB_WORKFLOW"] = Workflow, ["GITHUB_JOB"] = Job
    }.Where(x => x.Value != null).ToDictionary(x => x.Key, x => x.Value!, StringComparer.Ordinal);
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
    public ApplicationArtifact? Artifact { get; set; }
    public string? WorkingDirectory { get; set; }
    public string? ContentRoot { get; set; }
    public FixtureExecutionIdentity? ExecutionIdentity { get; set; }
}
internal sealed class DatabaseOwnership(string name, string purpose = "fresh")
{
    public string Name { get; } = name;
    public string Purpose { get; } = purpose;
    public bool Created { get; set; }
    public bool CleanupAttempted { get; set; }
    public bool Removed { get; set; }
    public Receipt.Failure? CleanupFailure { get; set; }
}
