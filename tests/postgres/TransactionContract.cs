using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace PostgresFixture;

// PG03A independent planned expectations; no observed result is derived from this table.
// The existing PG02 runtime selector deliberately does not admit PG03A yet.
internal enum TransactionSelection { Full, Locks, Savepoints, ErrorsRetry, Regression, Hosted }

internal static class TransactionContract
{
    internal sealed record Obligation(string Case, string Id, TransactionSelection Selection, string Owner, string Expected);

    private static readonly Obligation[] obligations =
    [
        new("PG03A-01", "active-owner", TransactionSelection.Locks, "Task2", "Captured native transaction and server ReadCommitted; same connection; one mutation; commit persists 1"),
        new("PG03A-01", "unbound-owner", TransactionSelection.Locks, "Task2", "Reject before mutation or lock; persisted count 0"),
        new("PG03A-01", "completed-commit-predecessor", TransactionSelection.Locks, "Task2", "Reject stale committed owner; successor usable; no stale mutation"),
        new("PG03A-01", "completed-rollback-predecessor", TransactionSelection.Locks, "Task2", "Reject stale rolled-back owner; successor usable; no stale mutation"),
        new("PG03A-01", "native-completion-callback", TransactionSelection.Locks, "Task2", "Native endpoint commit/rollback (sync and async paths) and callbacks start successor before close; old owner rejected"),
        new("PG03A-01", "async-dispose-successor", TransactionSelection.Locks, "Task2", "Completed async disposal owner rejected; successor usable"),
        new("PG03A-01", "closed-connection", TransactionSelection.Locks, "Task2", "Reject before lock or write"),
        new("PG03A-01", "provider-mismatch", TransactionSelection.Locks, "Task2", "Reject unsupported or mismatched provider before lock or write"),
        new("PG03A-01", "isolation-provider", TransactionSelection.Locks, "Task2", "Reject RepeatableRead/Serializable for waited-read protocol"),
        new("PG03A-01", "isolation-server-changed", TransactionSelection.Locks, "Task2", "SHOW transaction_isolation disagrees with provider property; reject before mutation"),
        new("PG03A-02", "fixed-key-vector", TransactionSelection.Locks, "Task2", "All 19 encoder and 3 source-aligned posting literals match candidate canonical resource bytes; no candidate-derived expected value"),
        new("PG03A-02", "cross-process-key", TransactionSelection.Locks, "Task2", "Same resource, independent process and culture: identical signed bigint"),
        new("PG03A-02", "namespace-distinction", TransactionSelection.Locks, "Task2", "Distinct source namespace 0/1 for GoodsReceive and other approved namespace examples do not alias; identical resource maps identically"),
        new("PG03A-02", "numeric-uuid-format", TransactionSelection.Locks, "Task2", "Invariant integer and canonical D UUID; no ambiguous concatenation"),
        new("PG03A-02", "unicode-parameterization", TransactionSelection.Locks, "Task2", "Synthetic Unicode encoding vectors do not expand admitted document types; reject invalid document types before locking; SQL receives typed bigint, not interpolated text"),
        new("PG03A-02", "shared-reentry", TransactionSelection.Locks, "Task2", "Two shared acquisitions in same UOW; owner release makes other session progress"),
        new("PG03A-02", "exclusive-reentry", TransactionSelection.Locks, "Task2", "Two exclusive acquisitions in same UOW; owner release makes other session progress"),
        new("PG03A-03", "shared-shared", TransactionSelection.Locks, "Task2", "Both independent owners acquire shared same-key locks concurrently"),
        new("PG03A-03", "shared-exclusive", TransactionSelection.Locks, "Task2", "Exclusive contender blocked until shared owner completes"),
        new("PG03A-03", "exclusive-shared", TransactionSelection.Locks, "Task2", "Shared contender blocked until exclusive owner completes"),
        new("PG03A-03", "exclusive-exclusive", TransactionSelection.Locks, "Task2", "Exclusive contender blocked until exclusive owner completes"),
        new("PG03A-03", "unrelated-progress", TransactionSelection.Locks, "Task2", "Independent key commits while contested key still waiting"),
        new("PG03A-03", "commit-release", TransactionSelection.Locks, "Task2", "Wait observed; owner commits; contender reads committed marker 1"),
        new("PG03A-03", "rollback-release", TransactionSelection.Locks, "Task2", "Wait observed; owner rolls back; contender reads original marker 0"),
        new("PG03A-03", "bounded-timeout", TransactionSelection.Locks, "Task2", "Contender fails within reviewed finite budget; no mutation; original error retained"),
        new("PG03A-03", "cancellation", TransactionSelection.Locks, "Task2", "Cancellation propagates; no retry or partial durable write"),
        new("PG03A-03", "pooled-successor", TransactionSelection.Locks, "Task2", "After commit/rollback/disposal no session lock or timeout setting leaks"),
        new("PG03A-03", "timeout-restoration", TransactionSelection.Locks, "Task2", "Session/transaction lock timeout restored after success and failure"),
        new("PG03A-04", "first-row-commit-a-b", TransactionSelection.Locks, "Task2", "Initially absent; A commits +1; B waits then reads 1 and adds 2; one row value 3"),
        new("PG03A-04", "first-row-commit-b-a", TransactionSelection.Locks, "Task2", "Initially absent; B commits +2; A waits then reads 2 and adds 1; one row value 3"),
        new("PG03A-04", "first-row-rollback-a", TransactionSelection.Locks, "Task2", "Initially absent; A rolls back +1; B reads absence and commits +2; one row value 2; separate explicit fresh-owner attempt after known rollback adds +1 exactly once (final 3); no automatic replay"),
        new("PG03A-04", "first-row-rollback-b", TransactionSelection.Locks, "Task2", "Initially absent; B rolls back +2; A reads absence and commits +1; one row value 1; separate explicit fresh-owner attempt after known rollback adds +2 exactly once (final 3); no automatic replay"),
        new("PG03A-05", "opposite-input-order", TransactionSelection.Locks, "Task2", "Independent owners request keys (2,1) and (1,2); acquire same canonical order 1,2; no deadlock"),
        new("PG03A-05", "duplicate-resource", TransactionSelection.Locks, "Task2", "Input 2,1,2 yields one acquisition per canonical key; order 1,2"),
        new("PG03A-05", "mixed-mode-order", TransactionSelection.Locks, "Task2", "Same-resource mode decisions and mixed shared/exclusive order avoid lock upgrade surprises"),
        new("PG03A-05", "nested-order", TransactionSelection.Locks, "Task2", "Outer and nested paths follow reviewed precedence; no newly acquired earlier key"),
        new("PG03A-05", "observed-wait", TransactionSelection.Locks, "Task2", "Server wait or deterministic barrier proves contention; not sleep alone"),
        new("PG03A-05", "lock-order-consumer-boundary", TransactionSelection.Locks, "Task2", "Unresolved later workflow ordering remains blocked; no capability enabled"),
        new("PG03A-06", "success-release", TransactionSelection.Savepoints, "Task3", "Caller marker 10 and inner marker 20 both persist"),
        new("PG03A-06", "statement-failure-recovery", TransactionSelection.Savepoints, "Task3", "Caller marker 10 persists; inner 20 rolled back; actual original SQLSTATE retained"),
        new("PG03A-06", "nested-success-outer-failure", TransactionSelection.Savepoints, "Task3", "Inner and outer writes roll back; pre-outer marker 10 preserved"),
        new("PG03A-06", "inner-failure-recovered", TransactionSelection.Savepoints, "Task3", "Recoverable documented scope: 10 and later 30 persist; failed inner 20 absent"),
        new("PG03A-06", "repeated-savepoint", TransactionSelection.Savepoints, "Task3", "Two repeated logical names do not alias active nested scope"),
        new("PG03A-06", "before-savepoint-lock", TransactionSelection.Savepoints, "Task3", "Pre-savepoint transaction lock retained on rollback to savepoint until owner completion"),
        new("PG03A-06", "after-savepoint-lock", TransactionSelection.Savepoints, "Task3", "Lock acquired after savepoint follows real provider rollback lifetime; no false held-lock assumption"),
        new("PG03A-06", "safe-savepoint-identifier", TransactionSelection.Savepoints, "Task3", "Invalid identifier cannot execute injected SQL; no mutation"),
        new("PG03A-07", "aborted-transaction", TransactionSelection.Savepoints, "Task3", "SQLSTATE 25P02 on real aborted transaction; no continued command"),
        new("PG03A-07", "rollback-failure-primary", TransactionSelection.Savepoints, "Task3", "Original failure retained, rollback failure separately reported; owner cannot report success"),
        new("PG03A-07", "release-failure-primary", TransactionSelection.Savepoints, "Task3", "Release failure never reports success; owner rolls back"),
        new("PG03A-07", "cancelled-write", TransactionSelection.Savepoints, "Task3", "Cancellation preserved; no partial durable effect"),
        new("PG03A-07", "connection-loss", TransactionSelection.Savepoints, "Task3", "Loss during recovery requires owner rollback/disposal; no false commit or silent retry"),
        new("PG03A-07", "owner-rollback-cleanup", TransactionSelection.Savepoints, "Task3", "Unrecoverable command leaves zero durable effects and no owned live transaction"),
        new("PG03A-08", "lock-unavailable-55p03", TransactionSelection.ErrorsRetry, "Task4", "55P03; known lock-timeout path only may map to InventoryBusy; retain SQLSTATE"),
        new("PG03A-08", "deadlock-40p01", TransactionSelection.ErrorsRetry, "Task4", "40P01 actual deadlock; whole-command eligible only after known rollback"),
        new("PG03A-08", "serialization-40001", TransactionSelection.ErrorsRetry, "Task4", "40001 actual serialization failure; eligible only at approved owner/isolation boundary"),
        new("PG03A-08", "unique-23505", TransactionSelection.ErrorsRetry, "Task4", "23505; exact known constraint required for domain mapping; not retryable"),
        new("PG03A-08", "foreign-key-23503", TransactionSelection.ErrorsRetry, "Task4", "23503; not duplicate and not retryable"),
        new("PG03A-08", "check-23514", TransactionSelection.ErrorsRetry, "Task4", "23514; not duplicate and not retryable"),
        new("PG03A-08", "not-null-23502", TransactionSelection.ErrorsRetry, "Task4", "23502; not retryable"),
        new("PG03A-08", "range-22003", TransactionSelection.ErrorsRetry, "Task4", "22003; not retryable"),
        new("PG03A-08", "aborted-25p02", TransactionSelection.ErrorsRetry, "Task4", "25P02; require recovery or owner rollback; not a fragment retry"),
        new("PG03A-08", "cancel-57014", TransactionSelection.ErrorsRetry, "Task4", "57014; no automatic retry; distinguish cancellation from lock timeout"),
        new("PG03A-08", "unknown-error", TransactionSelection.ErrorsRetry, "Task4", "Unrecognized structured error propagates; no blanket busy or duplicate mapping"),
        new("PG03A-08", "known-constraint-only", TransactionSelection.ErrorsRetry, "Task4", "UX_UnitMeasure_Name 23505 native UniqueViolation retained; arbitrary constraint not assigned invented business meaning"),
        new("PG03A-09", "whole-command-deadlock", TransactionSelection.ErrorsRetry, "Task4", "First attempt fully rolled back, fresh owner, same immutable command; exactly one committed effect"),
        new("PG03A-09", "whole-command-serialization", TransactionSelection.ErrorsRetry, "Task4", "Real serialization failure at reviewed admissible owner boundary; new attempt or explicit non-admission; no partial effect"),
        new("PG03A-09", "identity-and-payload", TransactionSelection.ErrorsRetry, "Task4", "Original operation ID and payload byte/semantic identity retained for all attempts"),
        new("PG03A-09", "reauthorize", TransactionSelection.ErrorsRetry, "Task4", "Permission revoked before retry: denial and zero committed effect"),
        new("PG03A-09", "bounded-exhaustion", TransactionSelection.ErrorsRetry, "Task4", "Attempt/deadline bound reached; no extra attempt; zero partial effects"),
        new("PG03A-09", "constraint-no-retry", TransactionSelection.ErrorsRetry, "Task4", "Real constraint failure: exactly one attempt; zero partial effects"),
        new("PG03A-09", "cancel-no-retry", TransactionSelection.ErrorsRetry, "Task4", "Cancellation: no retry; zero partial effects"),
        new("PG03A-09", "unknown-commit-no-replay", TransactionSelection.ErrorsRetry, "Task4", "Unknown commit response: no automatic replay; reconciliation required"),
        new("PG03A-09", "no-nested-fragment-retry", TransactionSelection.ErrorsRetry, "Task4", "One owner boundary; no fragment/nested retry; independent durable state correct"),
        new("PG03A-10", "pg02-seven-versions", TransactionSelection.Regression, "Task5", "Exactly 20141103140000,20141111113000,20160515072600,20161029130000,20261105120000,20261213010000,20261213020000"),
        new("PG03A-10", "pg02-capability", TransactionSelection.Regression, "Task5", "PostgresCatalogs; denied unported inventory/purchasing/mobile work before database access"),
        new("PG03A-10", "pg02-permission-uow", TransactionSelection.Regression, "Task5", "Applicable PG02 permission and lifecycle assertions retained at actual candidate or reviewed unaffected receipt"),
        new("PG03A-10", "pg02-scope-uom-numbering", TransactionSelection.Regression, "Task5", "Applicable native scope/UOM/numbering/catalog/history-free admission assertions accounted for"),
        new("PG03A-10", "pg02-browser", TransactionSelection.Regression, "Task5", "Applicable PG02-11-B native browser contract retained with original error accounting"),
        new("PG03A-11", "source-artifact", TransactionSelection.Regression, "Task5", "Exact source/fixture/profile/toolchain/provider and verified application artifact identity"),
        new("PG03A-11", "raw-errors-attempts", TransactionSelection.Regression, "Task5", "Raw original errors/SQLSTATE, attempt identity, lock barriers and cleanup failures preserved"),
        new("PG03A-11", "owned-resource-cleanup", TransactionSelection.Regression, "Task5", "All owned databases/processes/scratch retired or explicit failure"),
        new("PG03A-11", "checked-vector", TransactionSelection.Regression, "Task5", "Every required fixture row executed exactly once, no unexpected or missing rows; no primary/cleanup failure"),
        new("PG03A-12", "actual-hosted-postgres", TransactionSelection.Hosted, "Task5", "Actual source-bound required PG workflow and independent runtime receipts"),
        new("PG03A-12", "sqlserver-linux-runtime", TransactionSelection.Hosted, "Task5", "Actual required Linux runtime receipt at candidate SHA"),
        new("PG03A-12", "sqlserver-windows-runtime", TransactionSelection.Hosted, "Task5", "Actual required Windows runtime receipt at candidate SHA"),
        new("PG03A-12", "sqlserver-current-business", TransactionSelection.Hosted, "Task5", "Actual selected affected inventory/master-data/browser and error/lifecycle regressions"),
        new("PG03A-12", "sqlserver-historical-stream", TransactionSelection.Hosted, "Task5", "28 original migration blobs/modes and four-version baseline preserved"),
        new("PG03A-12", "vendor-linux-windows", TransactionSelection.Hosted, "Task5", "Both required vendor jobs successful"),
        new("PG03A-12", "reviewed-impact", TransactionSelection.Hosted, "Task5", "Full actual delta and each inherited evidence disposition reviewed"),
        new("PG03A-12", "independent-review", TransactionSelection.Hosted, "Task5", "Independent review fixes and affected requalification verified"),
        new("PG03A-12", "external-composite", TransactionSelection.Hosted, "Task5", "Actual external join; fixture alone never qualifies composite"),
    ];

    internal static Obligation[] Planned => [.. obligations];

    // Independently transcribed reviewed identities in source order:
    // Case/Id/Selection/Owner, LF-delimited, no trailing newline, strict UTF-8.
    // A change to an obligation identity or routing requires explicit review of
    // the pinned digest as well as the acceptance contract.
    private const string ReviewedVectorSha256 =
        "6AB5C62E7B19B06E166D10A6E215CFB431359D7A9A89F285883BA1C60EC51A3F";

    private static bool MatchesReviewedVector(IEnumerable<Obligation> rows) =>
        Convert.ToHexString(SHA256.HashData(new UTF8Encoding(false, true).GetBytes(
            string.Join("\n", rows.Select(x => $"{x.Case}/{x.Id}/{x.Selection}/{x.Owner}"))))) ==
        ReviewedVectorSha256;

    // Independent, source-authored reference vectors. The candidate lock code
    // must not call this oracle or use it to manufacture observed results.
    internal const string KeyDomain = "MyWHMS.InventoryLock/v1\0";
    internal sealed record KeyExpectation(string Resource, long Key);
    internal static KeyExpectation[] KeyCases =>
    [
        new("Inventory:Operation:01234567-89ab-cdef-0123-456789abcdef", 8380961003450206722L),
        new("Inventory:Document:1:PurchaseReceipt:42", 7666601570821577899L),
        new("Inventory:Lifecycle:42", -5833245556543261422L),
        new("Inventory:Reversal:01234567-89ab-cdef-0123-456789abcdef", -1048389102003518135L),
        new("Inventory:ReservationOrder:42", -7470678039152251638L),
        new("Inventory:Balance:1:23", -319624917357159075L),
        new("Inventory:Balance:12:3", -6513598480854757882L),
        new("Inventory:Balance:23:1", 711322134990188857L),
        new("Inventory:NegativePolicy:42", 6154569291177018550L),
        new("Purchasing:Order:42", -3908817322004756135L),
        new("Sales:Order:42", 6556974203399775927L),
        new("Inventory:WarehouseTransfer:42", -7684223046535406325L),
        new("Inventory:StockAdjustment:42", 4968301004207349222L),
        new("Inventory:StockCount:42", -7030155592978423271L),
        new("Inventory:Document:1:Kho Đà Nẵng:42", -4094389048478749081L),
        new("Inventory:Document:1:Kho Đa\u0300 Na\u0306\u0303ng:42", 2435510559073392045L),
        new("Inventory:Document:1:purchaseReceipt:42", -2132875611918020599L),
        new("Inventory:Balance:2147483647:2147483647", 2972096503310207366L),
        new("Inventory:Lifecycle:9223372036854775807", -397141829227238226L),
    ];

    // Additional source-aligned tuple values are also exposed for the Task 2
    // candidate comparison. Pure reference success is not a candidate lock test.
    internal static KeyExpectation[] PostingKeyCases =>
    [
        new("Inventory:Document:0:GoodsReceive:42", 5312596947810704752L),
        new("Inventory:Document:1:GoodsReceive:42", 534299993442720680L),
        new("Inventory:Document:1:goodsreceive:42", -7228629443070027055L),
    ];

    // Reference implementation used only to detect mistakes in the literal oracle.
    // Strict UTF-8 preserves the exact resource spelling and rejects malformed UTF-16.
    private static long ReferenceKey(string resource) =>
        BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(
            new UTF8Encoding(false, true).GetBytes(KeyDomain + resource)));


    internal static Dictionary<string, string[]> Required(TransactionSelection selection)
    {
        if (!Enum.IsDefined(selection))
            throw new ArgumentException("Unknown PG03A contract selection.", nameof(selection));
        return obligations.Where(x => selection == TransactionSelection.Full
                ? x.Selection != TransactionSelection.Hosted
                : x.Selection == selection)
            .GroupBy(x => x.Case, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.Select(y => y.Id).ToArray(), StringComparer.Ordinal);
    }

    // Pure admission/oracle tests. The PASS rows here are synthetic inputs to the
    // existing Receipt.Validate; they are never written into a runtime receipt.
    internal static void Probe(Action<string, bool> assert)
    {
        void Check(string id, bool pass) => assert("pg03a/" + id, pass);
        var keys = KeyCases;
        Check("key-vector-shape", keys.Length == 19 &&
            keys.Select(x => x.Resource).Distinct(StringComparer.Ordinal).Count() == keys.Length &&
            keys.Select(x => x.Key).Distinct().Count() == keys.Length &&
            keys.Any(x => x.Key < 0) && keys.Any(x => x.Key > 0));
        for (int i = 0; i < keys.Length; i++)
            Check("reference-key/" + i, ReferenceKey(keys[i].Resource) == keys[i].Key);
        Check("exact-resource-no-normalization", keys[14].Resource.Normalize() == keys[15].Resource.Normalize() &&
            keys[14].Key != keys[15].Key && keys[1].Key != keys[16].Key);
        // Source-aligned posting tuple: QuantityPosting admits ASCII tokens,
        // and the historical unique tuple uses a BIN2 DocumentType and source byte.
        var postingKeys = PostingKeyCases;
        Check("posting-key-vector-shape", postingKeys.Length == 3 &&
            keys.Concat(postingKeys).Select(x => x.Key).Distinct().Count() == keys.Length + postingKeys.Length);
        for (int i = 0; i < postingKeys.Length; i++)
            Check("posting-reference-key/" + i, ReferenceKey(postingKeys[i].Resource) == postingKeys[i].Key);
        try
        {
            _ = ReferenceKey("\uD800");
            Check("malformed-utf16-rejected", false);
        }
        catch (EncoderFallbackException) { Check("malformed-utf16-rejected", true); }
        // Candidate comparison against the frozen independent literal vector.
        // This executes application encoding code, not a native lock acquisition.
        var candidateKey = typeof(MyWHMS.Inventory.QuantityPosting).Assembly
            .GetType("MyWHMS.Inventory.InventoryLocks", throwOnError: true)!
            .GetMethod("CanonicalPostgresKey", System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic) ??
            throw new InvalidOperationException("PG03A candidate key method missing.");
        foreach (var sample in keys.Concat(postingKeys).Select((value, index) => (value, index)))
            Check("candidate-key/" + sample.index,
                candidateKey.Invoke(null, [sample.value.Resource]) is long candidate &&
                candidate == sample.value.Key);
        try
        {
            _ = candidateKey.Invoke(null, ["\uD800"]);
            Check("candidate-malformed-utf16-rejected", false);
        }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is EncoderFallbackException)
        {
            Check("candidate-malformed-utf16-rejected", true);
        }
        Check("reviewed-vector-fingerprint", MatchesReviewedVector(obligations));
        Check("reviewed-vector-omission-rejected", !MatchesReviewedVector(obligations.Skip(1)));
        Check("reviewed-vector-route-change-rejected", !MatchesReviewedVector(
            obligations.Select((x, i) => i == 0 ? x with { Selection = TransactionSelection.Savepoints } : x)));
        Check("reviewed-vector-owner-change-rejected", !MatchesReviewedVector(
            obligations.Select((x, i) => i == 0 ? x with { Owner = "Task3" } : x)));
        var full = Required(TransactionSelection.Full);
        var external = Required(TransactionSelection.Hosted);
        var allIds = obligations.Select(x => x.Case + "/" + x.Id).ToArray();
        var fullIds = Receipt.Vector(full);
        var externalIds = Receipt.Vector(external);
        Check("unique-closed-source-vector", allIds.Distinct(StringComparer.Ordinal).Count() == allIds.Length &&
            obligations.All(x => !string.IsNullOrWhiteSpace(x.Expected) && !string.IsNullOrWhiteSpace(x.Owner)) &&
            obligations.Select(x => x.Case).Distinct(StringComparer.Ordinal).SequenceEqual(
                Enumerable.Range(1, 12).Select(i => FormattableString.Invariant($"PG03A-{i:00}"))));
        Check("reviewed-vector-partition-counts", fullIds.Length == 82 && externalIds.Length == 9);
        Check("external-separate", external.Keys.SequenceEqual(new[] { "PG03A-12" }) &&
            !full.ContainsKey("PG03A-12") && !externalIds.Intersect(fullIds, StringComparer.Ordinal).Any() &&
            fullIds.Concat(externalIds).ToHashSet(StringComparer.Ordinal).SetEquals(allIds));
        var diagnostics = new[] { TransactionSelection.Locks, TransactionSelection.Savepoints,
            TransactionSelection.ErrorsRetry, TransactionSelection.Regression };
        var diagnosticIds = diagnostics.SelectMany(x => Receipt.Vector(Required(x))).ToArray();
        Check("diagnostics-partition", diagnosticIds.Length == fullIds.Length &&
            diagnosticIds.Distinct(StringComparer.Ordinal).Count() == diagnosticIds.Length &&
            diagnosticIds.ToHashSet(StringComparer.Ordinal).SetEquals(fullIds));
        var copy = Required(TransactionSelection.Full);
        copy["PG03A-01"][0] = "tampered";
        Check("immutable-vector", Required(TransactionSelection.Full)["PG03A-01"][0] == "active-owner");
        try
        {
            _ = Required((TransactionSelection)999);
            Check("unknown-selection-rejected", false);
        }
        catch (ArgumentException) { Check("unknown-selection-rejected", true); }
        foreach (var selection in diagnostics.Append(TransactionSelection.Full).Append(TransactionSelection.Hosted))
        {
            var required = Required(selection);
            var rows = required.SelectMany(x => x.Value.Select(id => new Receipt.Assertion(x.Key, id, true))).ToArray();
            Check(selection + "/synthetic-exact", Receipt.Validate(rows, required).Count == 0);
            Check(selection + "/empty-rejected", Receipt.Validate([], required).Count == rows.Length);
            Check(selection + "/unexpected-rejected", Receipt.Validate(
                [.. rows, new Receipt.Assertion("EXTRA", "unexpected", true)], required).Contains("unexpected:EXTRA/unexpected"));
            // Exercise the actual shared validator independently for every Full and hosted obligation.
            if (selection is TransactionSelection.Full or TransactionSelection.Hosted)
                foreach (var row in rows)
                {
                    var key = row.Case + "/" + row.Id;
                    Check("missing/" + key, Receipt.Validate(rows.Where(x => x != row), required).SequenceEqual(new[] { "missing:" + key }));
                    Check("failed/" + key, Receipt.Validate(rows.Select(x => x == row ? x with { Passed = false } : x), required).SequenceEqual(new[] { "failed:" + key }));
                    Check("duplicate/" + key, Receipt.Validate([.. rows, row], required).SequenceEqual(new[] { "duplicate:" + key }));
                }
            if (selection != TransactionSelection.Full && selection != TransactionSelection.Hosted)
                Check(selection + "/cannot-satisfy-full", Receipt.Validate(rows, full).Any(x => x.StartsWith("missing:", StringComparison.Ordinal)));
        }
        Check("pg02-fixture-vector-unchanged", Receipt.Vector(CatalogContract.Required(PostgresCheckSet.Full)).Length == 591 &&
            !Receipt.Vector(CatalogContract.Required(PostgresCheckSet.Full)).Any(x => x.StartsWith("PG03A-", StringComparison.Ordinal)));
        Check("pg01-fixture-vector-unchanged", FoundationContract.Required.Sum(x => x.Value.Length) == 140);
    }
}
