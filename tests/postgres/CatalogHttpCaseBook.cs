using System.Text.Json;

namespace PostgresFixture;

// A closed receipt for this one HTTP fixture, not a selectable/general test runner.
internal sealed class CatalogHttpCaseBook
{
    public sealed record Observation(string Group, string Child, string Step, bool Passed, object? Expected, object? Actual);
    private static readonly JsonSerializerOptions Compact = new(Receipt.Json) { WriteIndented = false };
    private readonly Receipt receipt;
    private readonly string report;
    private readonly List<Observation> observed = [];
    private readonly HashSet<string> emitted = new(StringComparer.Ordinal);
    public string LedgerHash { get; }
    public IReadOnlyList<Observation> Observed => observed.AsReadOnly();
    public CatalogHttpCaseBook(Receipt receipt, string report)
    {
        this.receipt = receipt; this.report = report;
        if (CatalogHttpContract.Children.Length != CatalogHttpContract.ChildCount || CatalogHttpContract.Children.Sum(x => x.Observations.Length) != CatalogHttpContract.ObservationCount || CatalogHttpContract.Children.GroupBy(x => x.Group)
            .Any(x => x.Count() != (x.Key switch { "C" => 96, "L" => 11, "S" => 50, "N" => 144, _ => -1 })) ||
            CatalogHttpContract.Children.Select(x => x.Group + "/" + x.Id).Distinct(StringComparer.Ordinal).Count() != 301 ||
            CatalogHttpContract.Children.Any(x => x.Observations.IsEmpty || x.Observations.Distinct(StringComparer.Ordinal).Count() != x.Observations.Length))
            throw new InvalidOperationException("Invalid closed HTTP child/subobservation declaration.");
        var ledgerPath = Path.Combine(report, "http-child-ledger.json");
        File.WriteAllText(ledgerPath, JsonSerializer.Serialize(new
        {
            schema = "pg02-http-child-ledger-v1", state = "FROZEN_FOR_FIXTURE_SOURCE", receipt.FixtureSourceSha,
            children = CatalogHttpContract.Children, childCount = 301,
            subobservationCount = CatalogHttpContract.Children.Sum(x => x.Observations.Length),
            originalHistoricalChildrenRecovered = false
        }, Receipt.Json));
        LedgerHash = Receipt.Hash(ledgerPath);
        using (File.Create(Path.Combine(report, "http-child-observations.jsonl"))) { }
        receipt.Facts["httpChildLedger"] = new { path = "http-child-ledger.json", sha256 = LedgerHash, childCount = 301,
            subobservationCount = CatalogHttpContract.Children.Sum(x => x.Observations.Length),
            observations = "http-child-observations.jsonl", summary = "http-child-summary.json" };
        SaveSummary(); receipt.Save();
    }
    private static string Key(Observation item) => item.Group + "/" + item.Child + "::" + item.Step;
    public static string[] Validate(IEnumerable<Observation> observations, string group)
    {
        var required = CatalogHttpContract.Children.Where(x => x.Group == group)
            .SelectMany(x => x.Observations.Select(step => x.Group + "/" + x.Id + "::" + step)).ToArray();
        var actual = observations.Where(x => x.Group == group).ToArray();
        List<string> errors = [];
        errors.AddRange(required.Except(actual.Select(Key), StringComparer.Ordinal).Select(x => "missing:" + x));
        errors.AddRange(actual.Select(Key).Except(required, StringComparer.Ordinal).Select(x => "unexpected:" + x));
        errors.AddRange(actual.GroupBy(Key, StringComparer.Ordinal).Where(x => x.Count() != 1).Select(x => "duplicate:" + x.Key));
        errors.AddRange(actual.Where(x => !x.Passed).Select(x => "failed:" + Key(x)));
        return errors.ToArray();
    }
    public void Check(string group, string child, string step, bool passed, object? expected = null, object? actual = null)
    {
        var definition = CatalogHttpContract.Children.SingleOrDefault(x => x.Group == group && x.Id == child);
        var row = new Observation(group, child, step, passed, expected, actual);
        if (definition == null || !definition.Observations.Contains(step, StringComparer.Ordinal) || observed.Any(x => Key(x) == Key(row)))
            throw new InvalidOperationException("Unexpected or duplicate HTTP child observation: " + Key(row));
        var serialized = JsonSerializer.Serialize(row, Compact);
        File.AppendAllText(Path.Combine(report, "http-child-observations.jsonl"), serialized + "\n");
        observed.Add(row);
        if (!passed)
        {
            SaveSummary();
            var parent = CatalogHttpContract.Parent(group);
            emitted.Add(group);
            receipt.Check(parent.Case, parent.Id, false, definition, new { failure = row, errors = Validate(observed, group), LedgerHash,
                observations = "http-child-observations.jsonl", observationsSha256 = Receipt.Hash(Path.Combine(report, "http-child-observations.jsonl")) });
        }
    }
    public bool Passed(string group, string child)
    {
        var definition = CatalogHttpContract.Children.Single(x => x.Group == group && x.Id == child);
        var rows = observed.Where(x => x.Group == group && x.Child == child).ToArray();
        return rows.Length == definition.Observations.Length && rows.All(x => x.Passed) &&
            rows.Select(x => x.Step).Order(StringComparer.Ordinal).SequenceEqual(definition.Observations.Order(StringComparer.Ordinal));
    }
    public object References(string group, params string[] children) => new
    {
        group, children, path = "http-child-observations.jsonl", LedgerHash,
        observations = observed.Where(x => x.Group == group && children.Contains(x.Child, StringComparer.Ordinal)).Select(x => new { x.Child, x.Step, x.Passed }).ToArray()
    };
    public void Complete(string group)
    {
        if (!emitted.Add(group)) throw new InvalidOperationException("Duplicate HTTP parent emission.");
        SaveSummary();
        var errors = Validate(observed, group);
        var parent = CatalogHttpContract.Parent(group);
        receipt.Check(parent.Case, parent.Id, errors.Length == 0,
            CatalogHttpContract.Children.Where(x => x.Group == group).ToArray(), new
            {
                errors, checkedChildren = observed.Where(x => x.Group == group).Select(x => x.Child).Distinct().Count(),
                checkedObservations = observed.Count(x => x.Group == group), LedgerHash,
                observations = "http-child-observations.jsonl", observationsSha256 = Receipt.Hash(Path.Combine(report, "http-child-observations.jsonl"))
            });
    }
    public void SaveSummary() => File.WriteAllText(Path.Combine(report, "http-child-summary.json"), JsonSerializer.Serialize(new
    {
        schema = "pg02-http-child-observations-v1", LedgerHash, requiredChildren = 301,
        requiredObservations = CatalogHttpContract.Children.Sum(x => x.Observations.Length), checkedObservations = observed.Count,
        groups = new[] { "C", "L", "S", "N" }.Select(group => new { group, errors = Validate(observed, group),
            checkedChildren = observed.Where(x => x.Group == group).Select(x => x.Child).Distinct().Count() }),
        observations = "http-child-observations.jsonl", observationsSha256 = Receipt.Hash(Path.Combine(report, "http-child-observations.jsonl"))
    }, Receipt.Json));
    public static bool CompletenessGuards()
    {
        var exact = CatalogHttpContract.Children.Where(x => x.Group == "L")
            .SelectMany(x => x.Observations.Select(step => new Observation("L", x.Id, step, true, null, null))).ToArray();
        return CatalogHttpContext.EntityNotFoundDisclosureGuards() &&
            Validate(exact, "L").Length == 0 && Validate(exact[..^1], "L").Any(x => x.StartsWith("missing:", StringComparison.Ordinal)) &&
            Validate([.. exact, exact[0]], "L").Any(x => x.StartsWith("duplicate:", StringComparison.Ordinal)) &&
            Validate([.. exact, new("L", "undeclared", "step", true, null, null)], "L").Any(x => x.StartsWith("unexpected:", StringComparison.Ordinal)) &&
            Validate([exact[0] with { Passed = false }, .. exact[1..]], "L").Any(x => x.StartsWith("failed:", StringComparison.Ordinal));
    }
}
