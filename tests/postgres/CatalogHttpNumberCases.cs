using System.Globalization;
using static PostgresFixture.CatalogHttpContext;
using static PostgresFixture.CatalogHttpCrudCases;
using static PostgresFixture.CatalogHttpValueCases;

namespace PostgresFixture;

internal static class CatalogHttpNumberCases
{
    private static readonly Dictionary<string, string> Prefixes = new(StringComparer.Ordinal)
    {
        ["Product"] = "PRD", ["Customer"] = "CST", ["Vendor"] = "VND", ["CustomerContact"] = "CC", ["VendorContact"] = "VC"
    };
    public static async Task Run(CatalogHttpContext f)
    {
        List<object> counterSetups = []; f.Receipt.Facts["httpNumberCounterSetup"] = counterSetups;
        foreach (var table in CatalogContract.NumberedTables)
        {
            var child = "number/" + table; var before = await f.Rows("NumberSequence");
            var sequence = before.Single(x => (string)x["SequenceKey"]! == table);
            var expectedNumber = Prefixes[table] + "-" + (Convert.ToInt32(sequence["LastValue"], CultureInfo.InvariantCulture) + 1).ToString("D6", CultureInfo.InvariantCulture);
            var created = await f.Call(table, "Create", E(("Entity", f.Payload(table, "Http numbering " + table))), "C/" + child + "/allocate");
            f.Check("C", child, "allocate", created.Result.Success && (string)sequence["Prefix"]! == Prefixes[table] &&
                StoredMatches(await f.Stored(table, EntityId(created)), E(("Number", expectedNumber))) && CounterDelta(before, await f.Rows("NumberSequence"), table, 1),
                new { expectedNumber, oneNamespaceAdvance = true }, new { created.Observation, before, after = await f.Rows("NumberSequence") });
            var id = EntityId(created); var original = await f.Stored(table, id); var allocatedCounters = await f.Rows("NumberSequence");
            var update = await f.Call(table, "Update", E(("EntityId", id), ("Entity", E(("Description", "number unchanged")))), "C/" + child + "/retain-on-update");
            var updated = await f.Stored(table, id);
            f.Check("C", child, "retain-on-update", update.Result.Success && Same(Merge(original, ("Description", "number unchanged")), updated) && Same(allocatedCounters, await f.Rows("NumberSequence")),
                "Ordinary partial update retains Number and all counters", new { update.Observation, original, updated });
            foreach (var action in new[] { "Create", "Update" })
            {
                var input = action == "Create" ? Merge(f.Payload(table), ("Number", "UNTRUSTED-NUMBER")) : E(("Number", "UNTRUSTED-NUMBER"));
                var rejected = await Reject(f, table, action, ActionBody(table, action, id, input), "ReadOnly", "Number");
                f.Check("C", child, "forged-number-" + action.ToLowerInvariant(), rejected.Passed, "400/ReadOnly(Number), before allocation and without effects", rejected);
            }
            var deleted = await f.Call(table, "Delete", E(("EntityId", id)), "C/" + child + "/retain-on-delete");
            f.Check("C", child, "retain-on-delete", deleted.Result.Success && (await f.Rows(table, "\"Id\"=@id", PostgresDatabase.P("id", id))).Length == 0 &&
                Same(allocatedCounters, await f.Rows("NumberSequence")), "Native delete does not recycle business numbers", deleted.Observation);
            foreach (var (mode, value) in new (string, int?)[] { ("missing", null), ("exhausted", int.MaxValue) })
                await WithCounterState(f, table, value, counterSetups, async () =>
                {
                    var rejected = await Reject(f, table, "Create", E(("Entity", f.Payload(table))), "NumberSequenceUnavailable");
                    f.Check("C", child, mode, rejected.Passed, "400/NumberSequenceUnavailable; controlled counter state and rows unchanged", rejected);
                });
            var reference = table switch
            {
                "Product" => "ProductGroupId", "Customer" => "CustomerGroupId", "Vendor" => "VendorGroupId",
                "CustomerContact" => "CustomerId", _ => "VendorId"
            };
            var failedFk = await Reject(f, table, "Create", E(("Entity", Merge(f.Payload(table), (reference, int.MaxValue)))), "ForeignKeyViolation");
            f.Check("C", child, "failed-fk", failedFk.Passed, "Native downstream FK failure rolls back its number allocation", failedFk);

            var baseline = await f.Rows("NumberSequence");
            var holder = await f.Create(table, f.Payload(table, "Http number collision holder " + table));
            var holderRow = await f.Stored(table, holder);
            var holderCounter = await f.CounterBySequenceKey(table);
            var last = Convert.ToInt32(holderCounter["LastValue"], CultureInfo.InvariantCulture);
            Exception? primary = null;
            try
            {
                await f.Execute("UPDATE dbo.\"NumberSequence\" SET \"LastValue\"=@value WHERE \"SequenceKey\"=@key",
                    PostgresDatabase.P("value", last - 1), PostgresDatabase.P("key", table));
                var rejected = await Reject(f, table, "Create", E(("Entity", f.Payload(table, "Http colliding save " + table))), "UniqueViolation");
                f.Check("C", child, "failed-unique", rejected.Passed, "Actual duplicate business Number rolls back attempted allocation", new
                {
                    holderRow, holderCounter, explicitlyOwnedRewind = last - 1, rejected
                });
                await f.Delete(table, holder);
                var retried = await f.Call(table, "Create", E(("Entity", f.Payload(table, "Http retry " + table))), "C/" + child + "/retry-after-rollback");
                var retryId = EntityId(retried); var retryRow = await f.Stored(table, retryId);
                f.Check("C", child, "retry-after-rollback", retried.Result.Success && Equals(retryRow["Number"], holderRow["Number"]) &&
                    CounterDelta(baseline, await f.Rows("NumberSequence"), table, 1),
                    "Retry receives the unconsumed failed number; unrelated namespaces unchanged; native identity gaps permitted", new { retried.Observation, holderRow, retryRow, baseline, after = await f.Rows("NumberSequence") });
                await f.Delete(table, retryId);
            }
            catch (Exception ex) { primary = ex; throw; }
            finally
            {
                // The owned collision setup is restored even if its assertion failed.
                try
                {
                    await f.Execute("UPDATE dbo.\"NumberSequence\" SET \"Prefix\"=@prefix,\"LastValue\"=@value WHERE \"SequenceKey\"=@key",
                        PostgresDatabase.P("prefix", Prefixes[table]), PostgresDatabase.P("value", last), PostgresDatabase.P("key", table));
                    counterSetups.Add(new { table, kind = "owned-number-collision", holderRow, restored = await f.CounterBySequenceKey(table) });
                    f.Receipt.Save();
                }
                catch (Exception ex) { f.Receipt.CleanupFailures.Add(Receipt.Failure.From(ex)); if (primary == null) throw; }
            }
        }
    }
    private static async Task WithCounterState(CatalogHttpContext f, string table, int? value, List<object> facts, Func<Task> action)
    {
        var before = await f.Rows("NumberSequence"); var owned = before.Single(x => (string)x["SequenceKey"]! == table);
        Exception? primary = null;
        try
        {
            if (value == null) await f.Execute("DELETE FROM dbo.\"NumberSequence\" WHERE \"SequenceKey\"=@key", PostgresDatabase.P("key", table));
            else await f.Execute("UPDATE dbo.\"NumberSequence\" SET \"LastValue\"=@value WHERE \"SequenceKey\"=@key", PostgresDatabase.P("value", value.Value), PostgresDatabase.P("key", table));
            facts.Add(new { table, kind = value == null ? "missing" : "exhausted", before, controlled = await f.Rows("NumberSequence") });
            f.Receipt.Save();
            await action();
        }
        catch (Exception ex) { primary = ex; throw; }
        finally
        {
            try
            {
                await f.Execute("""
                    INSERT INTO dbo."NumberSequence" ("Id","SequenceKey","Prefix","LastValue") OVERRIDING SYSTEM VALUE VALUES (@id,@key,@prefix,@value)
                    ON CONFLICT ("SequenceKey") DO UPDATE SET "Prefix"=EXCLUDED."Prefix","LastValue"=EXCLUDED."LastValue"
                    """, PostgresDatabase.P("id", owned["Id"]!), PostgresDatabase.P("key", owned["SequenceKey"]!),
                    PostgresDatabase.P("prefix", owned["Prefix"]!), PostgresDatabase.P("value", owned["LastValue"]!));
                var restored = await f.Rows("NumberSequence");
                facts.Add(new { table, kind = "restoration", restored, exact = Same(before, restored) });
                if (!Same(before, restored)) throw new InvalidOperationException("Owned HTTP counter setup was not restored exactly.");
                f.Receipt.Save();
            }
            catch (Exception ex) { f.Receipt.CleanupFailures.Add(Receipt.Failure.From(ex)); if (primary == null) throw; }
        }
    }
}
