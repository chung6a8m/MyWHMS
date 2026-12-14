using System.Diagnostics;
using Npgsql;
using static PostgresFixture.CatalogHttpContext;

namespace PostgresFixture;

internal static class CatalogHttpStageCases
{
    private const long LaterVersion = 20261213030000;
    private const string MarkerDescription = "PG02 HTTP unsupported-stage fixture";
    public static async Task Run(CatalogHttpContext f, ApplicationProcess server, ApplicationArtifact artifact)
    {
        var pid = server.Fact.Id ?? throw new InvalidOperationException("Missing owned HTTP process identity.");
        using var process = Process.GetProcessById(pid);
        var start = process.StartTime.ToUniversalTime(); var loginCalls = f.Admin.LoginCalls;
        var beforeVersions = await f.Rows("VersionInfo"); var beforeRelations = await Relations(f);
        bool SameProcess() => !process.HasExited && process.Id == pid && process.StartTime.ToUniversalTime() == start &&
            server.Fact.Id == pid && server.Fact.Artifact == artifact && f.Admin.LoginCalls == loginCalls && f.Admin.AuthenticatedCookie;
        object Identity(Response? response = null) => new { pid, start, live = !process.HasExited, artifact, f.Admin.LoginCalls,
            sameInitialCookie = f.Admin.SameInitialCookie, requestUsedInitialCookie = response?.Result.RequestUsedInitialCookie,
            responseAuthCookieSet = response?.Result.AuthCookieSet, responseAuthCookieChanged = response?.Result.AuthCookieChanged };
        f.Check("L", "process/valid-start", "artifact", SameProcess() && artifact == f.Receipt.CurrentArtifact && artifact.SourceSha == f.Receipt.ArtifactSourceSha,
            "Same verified publication and owned live PID", Identity());
        f.Check("L", "process/valid-start", "seven-versions", beforeVersions.Select(x => (long)x["Version"]!).SequenceEqual(CatalogContract.Versions),
            CatalogContract.Versions, beforeVersions);
        var warm = await f.Call("UnitMeasure", "List", ById(f.Ids["UnitMeasure"]), "L/process/valid-start/native-warmup");
        f.Check("L", "process/valid-start", "native-warmup", Selection(warm, [f.Ids["UnitMeasure"]]) && warm.Result.RequestUsedInitialCookie,
            "Valid native read on the same authenticated client", new { warm.Observation, identity = Identity(warm) });
        var productId = await f.Create("Product", f.Payload("Product", "Http live-stage product"));
        var company = await f.Stored("CompanySettings", 1);
        var changes = new (string Field, string Table, object Id, object Valid, object Rejected)[]
        {
            ("BaseUnitMeasureId", "Product", productId, f.AlternateUnit, f.Ids["UnitMeasure"]),
            ("Physical", "Product", productId, false, true),
            ("BaseCurrency", "CompanySettings", 1, "USD", company["BaseCurrency"]!),
            ("BusinessTimeZone", "CompanySettings", 1, "Asia/Bangkok", company["BusinessTimeZone"]!)
        };
        foreach (var change in changes)
        {
            var child = "valid/" + change.Field;
            var before = await f.Stored(change.Table, change.Id); var counters = await f.Rows("NumberSequence");
            var response = await f.Call(change.Table, "Update", E(("EntityId", change.Id), ("Entity", E((change.Field, change.Valid)))), "L/" + child);
            var after = await f.Stored(change.Table, change.Id);
            f.Check("L", child, "response", response.Result.Success, "200 valid current-stage meaning change", response.Observation);
            f.Check("L", child, "storage", StoredMatches(after, Merge(before, (change.Field, change.Valid))) && Same(counters, await f.Rows("NumberSequence")),
                Merge(before, (change.Field, change.Valid)), new { before, after, counters });
            f.Check("L", child, "same-process", SameProcess() && response.Result.RequestUsedInitialCookie, "No restart/relogin/cache reset", Identity(response));
        }
        bool markerOwned = false; Exception? primary = null; Dictionary<string, object?>[] restored = [];
        try
        {
            var immediatelyBefore = await f.Rows("VersionInfo");
            f.Check("L", "stage/commit-later-version", "before", Same(immediatelyBefore, beforeVersions) && SameProcess(), beforeVersions, immediatelyBefore);
            // Fixture-only committed marker: not a registered migration or later schema.
            await f.Execute("""
                INSERT INTO dbo."VersionInfo" ("Version","AppliedOn","Description")
                VALUES (20261213030000,TIMESTAMP '2026-12-14 00:00:00','PG02 HTTP unsupported-stage fixture')
                """);
            markerOwned = true;
            var after = await f.Rows("VersionInfo"); var afterRelations = await Relations(f);
            var marker = after.SingleOrDefault(x => (long)x["Version"]! == LaterVersion);
            f.Check("L", "stage/commit-later-version", "committed-after", after.Length == 8 && marker != null &&
                StoredMatches(marker, E(("Version", LaterVersion), ("AppliedOn", new DateTime(2026, 12, 14)), ("Description", MarkerDescription))) &&
                Same(after.Where(x => (long)x["Version"]! != LaterVersion).ToArray(), beforeVersions) && beforeRelations.SequenceEqual(afterRelations),
                "Exactly one committed later marker, original seven rows untouched, no relation added", new { beforeVersions, after, beforeRelations, afterRelations });
            f.Check("L", "stage/commit-later-version", "same-process", SameProcess(), "Original process remains alive after the committed metadata change", Identity());
            foreach (var change in changes)
            {
                var child = "reject/" + change.Field;
                var before = await f.Snapshot("Product", "ProductUnitConversion", "CompanySettings");
                var response = await f.Call(change.Table, "Update", E(("EntityId", change.Id),
                    ("Entity", E((change.Field, change.Rejected), ("Description", "must not persist after later stage")))), "L/" + child);
                var afterData = await f.Snapshot("Product", "ProductUnitConversion", "CompanySettings");
                f.Check("L", child, "response", Error(response, "PostgresSchemaIncompatible"), "400/PostgresSchemaIncompatible, Arguments/Details absent", response.Observation);
                f.Check("L", child, "storage", before == afterData, "Meaning, Description, all other rows and five counters unchanged", new { before, after = afterData });
                f.Check("L", child, "same-process", SameProcess() && response.Result.RequestUsedInitialCookie, "Same live PID/artifact/client; no startup failure substitutes", Identity(response));
            }
        }
        catch (Exception ex) { primary = ex; throw; }
        finally
        {
            if (markerOwned)
            {
                try
                {
                    await f.Execute("""
                        DELETE FROM dbo."VersionInfo" WHERE "Version"=20261213030000
                          AND "AppliedOn"=TIMESTAMP '2026-12-14 00:00:00' AND "Description"='PG02 HTTP unsupported-stage fixture'
                        """);
                    restored = await f.Rows("VersionInfo");
                    var restoredRelations = await Relations(f);
                    var exact = Same(restored, beforeVersions) && beforeRelations.SequenceEqual(restoredRelations);
                    f.Receipt.Facts["httpLiveStageRestoration"] = new { fixtureOnlyVersion = LaterVersion, markerOwned, exact, beforeVersions, restored, identity = Identity() };
                    f.Receipt.Save();
                    if (!exact) throw new InvalidOperationException("The owned later-version marker was not restored exactly.");
                }
                catch (Exception ex) { f.Receipt.CleanupFailures.Add(Receipt.Failure.From(ex)); if (primary == null) throw; }
            }
        }
        f.Check("L", "stage/restore-and-continue", "restored", Same(restored, beforeVersions), beforeVersions, restored);
        var continued = await f.Call("UnitMeasure", "List", ById(f.Ids["UnitMeasure"]), "L/stage/restore-and-continue");
        f.Check("L", "stage/restore-and-continue", "native-continue", Selection(continued, [f.Ids["UnitMeasure"]]), "200 native read after exact restoration", continued.Observation);
        f.Check("L", "stage/restore-and-continue", "same-process", SameProcess() && continued.Result.RequestUsedInitialCookie, "Original process/client still active", Identity(continued));
        await f.Update("CompanySettings", 1, company.Where(x => x.Key != "Id").ToDictionary(x => x.Key, x => x.Value));
        await f.Delete("Product", productId);
        f.Book.Complete("L");
    }
    private static async Task<string[]> Relations(CatalogHttpContext f)
    {
        await using var connection = await f.Database.Open(f.Token);
        await using var command = new NpgsqlCommand("""
            SELECT n.nspname || '.' || c.relname || ':' || c.relkind::text
            FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
            WHERE n.nspname IN ('dbo','public') ORDER BY n.nspname,c.relname
            """, connection);
        await using var reader = await command.ExecuteReaderAsync(f.Token); List<string> values = [];
        while (await reader.ReadAsync(f.Token)) values.Add(reader.GetString(0));
        return values.ToArray();
    }
}
