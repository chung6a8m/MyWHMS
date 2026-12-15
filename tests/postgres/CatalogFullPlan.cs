namespace PostgresFixture;

// One run, one receipt. The order and per-group cardinalities are independent of the enum declaration.
internal static class CatalogFullPlan
{
    internal record Group(PostgresCheckSet Selector, string Purpose, int BusinessRows);
    public static Group[] Groups =>
    [
        new(PostgresCheckSet.Schema, "fresh", 160), new(PostgresCheckSet.Scope, "scope", 44),
        new(PostgresCheckSet.Names, "names", 125), new(PostgresCheckSet.Uom, "uom", 44),
        new(PostgresCheckSet.Catalog, "catalog", 62), new(PostgresCheckSet.Http, "http", 119),
        new(PostgresCheckSet.Browser, "browser", 17)
    ];
    public static bool ExactPurposes(IEnumerable<string> observed) =>
        observed.SequenceEqual(CatalogContract.DatabasePurposes(PostgresCheckSet.Full), StringComparer.Ordinal);

    // Reconcile the actual segment of the shared ledger. No focused results are imported.
    public static Dictionary<string, string[]> Rows(PostgresCheckSet selector)
    {
        var rows = CatalogContract.Required(selector);
        rows.Remove("PG02-14");
        if (selector == PostgresCheckSet.Scope)
            rows.Add("PG01-08", [.. FoundationContract.Required["PG01-08"].Where(x => x != "inherited-timestamp")]);
        if (selector == PostgresCheckSet.Schema)
        {
            rows.Add("PG01-09", [.. FoundationContract.Required["PG01-09"].Where(x => x is not ("cleanup-main" or "processes-stopped"))]);
            rows.Add("PG02-14", ["original-primary-error", "bounded-process-drain"]);
        }
        return rows;
    }

    public static bool Closed()
    {
        var groups = Groups;
        var full = CatalogContract.Required(PostgresCheckSet.Full);
        var partition = groups.SelectMany(g => Receipt.Vector(Rows(g.Selector))).ToList();
        partition.AddRange(["PG01-09/cleanup-main", "PG01-09/processes-stopped"]);
        partition.AddRange(full["PG02-14"].Where(id => id is not ("original-primary-error" or "bounded-process-drain")).Select(id => "PG02-14/" + id));
        return ExactPurposes([groups[0].Purpose, "upgrade", .. groups.Skip(1).Select(g => g.Purpose)]) &&
            groups.All(g => Rows(g.Selector).Where(x => x.Key is not ("PG01-09" or "PG02-14")).Sum(x => x.Value.Length) == g.BusinessRows) &&
            partition.Count == 591 && partition.Distinct(StringComparer.Ordinal).Count() == 591 &&
            partition.Order(StringComparer.Ordinal).SequenceEqual(Receipt.Vector(full).Order(StringComparer.Ordinal));
    }

    internal sealed class Phase(Group group, Receipt receipt)
    {
        public Group Requested { get; } = group;
        public DateTimeOffset Started { get; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? Finished { get; private set; }
        public int AssertionStart { get; } = receipt.Assertions.Count;
        public int ProcessStart { get; } = receipt.Processes.Count;
        public int DatabaseStart { get; } = receipt.Databases.Count;
        public int AssertionEnd { get; private set; }
        public int ProcessEnd { get; private set; }
        public int DatabaseEnd { get; private set; }
        public string[] DatabaseNames { get; private set; } = [];
        public int?[] ProcessIds { get; private set; } = [];
        public string[] ProcessLabels { get; private set; } = [];
        public List<string> Errors { get; private set; } = [];
        public bool Released { get; private set; }
        public string Status { get; private set; } = "RUNNING";
        public void Finish(bool returned)
        {
            var dbs = receipt.Databases.Skip(DatabaseStart).ToArray();
            var processes = receipt.Processes.Skip(ProcessStart).ToArray();
            AssertionEnd = receipt.Assertions.Count;
            ProcessEnd = receipt.Processes.Count;
            DatabaseEnd = receipt.Databases.Count;
            DatabaseNames = dbs.Select(x => x.Name).ToArray();
            ProcessIds = processes.Select(x => x.Id).ToArray();
            ProcessLabels = processes.Select(x => x.Label).ToArray();
            string[] purposes = Requested.Selector == PostgresCheckSet.Schema ? ["fresh", "upgrade"] : [Requested.Purpose];
            Released = dbs.Select(x => x.Purpose).SequenceEqual(purposes) &&
                dbs.All(x => x.Created && x.CleanupAttempted && x.Removed && x.CleanupFailure == null) &&
                processes.Length > 0 && processes.All(x => x.Id.HasValue && x.ExitCode.HasValue &&
                    x.CleanupAttempted && x.StreamsDrained && x.CleanupFailures.Count == 0);
            Errors = Receipt.Validate(receipt.Assertions.Skip(AssertionStart), Rows(Requested.Selector));
            Status = returned && Released && Errors.Count == 0 && receipt.CleanupFailures.Count == 0 ? "PASS" : "FAIL";
            Finished = DateTimeOffset.UtcNow;
            receipt.Save();
        }
    }

    internal static bool Complete(Receipt receipt)
    {
        if (receipt.Facts.GetValueOrDefault("fullPhases") is not List<Phase> phases ||
            !phases.Select(x => x.Requested).SequenceEqual(Groups) ||
            !ExactPurposes(receipt.Databases.Select(x => x.Purpose))) return false;
        int assertions = 0, processes = 0, databases = 0;
        foreach (var phase in phases)
        {
            if (phase.Status != "PASS" || !phase.Released || phase.Finished == null ||
                phase.AssertionStart != assertions || phase.ProcessStart != processes || phase.DatabaseStart != databases)
                return false;
            (assertions, processes, databases) = (phase.AssertionEnd, phase.ProcessEnd, phase.DatabaseEnd);
        }
        return assertions == 579 && databases == receipt.Databases.Count && processes == receipt.Processes.Count;
    }
}
