using Serenity.Data;
using static PostgresFixture.CatalogHttpContext;

namespace PostgresFixture;

internal static class CatalogHttpCases
{
    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt,
        ApplicationArtifact artifact, string report, CancellationToken token)
    {
        await database.PrepareCatalogAuthentication(token);
        RowFieldsProvider.SetDefaultFrom(services);
        CatalogHttpEvidence? business = null;
        await using (var server = ApplicationProcess.Serve(receipt, report, "http-current", artifact, database.ConnectionString))
        {
            await server.Ready(token);
            using var f = new CatalogHttpContext(server.Address!, database, receipt, report, token);
            business = f.Evidence; Exception? primary = null;
            try
            {
                var login = await f.Admin.Login("admin", database.Password, database.AdminId, token);
                receipt.Facts["httpAuthenticationSetup"] = new
                {
                    stage = "PG02", assertionFreeSetup = true, passwordShape = "32 lowercase GUID characters; value never retained",
                    login = login.Observation, database.AdminId, f.Admin.LoginCalls, f.Admin.AuthenticatedCookie,
                    authBodiesRetained = false, pg01SetupPreserved = true
                };
                receipt.Facts["taskStatus"] = receipt.Focused
                    ? "PG02/Http diagnostic. Full and external qualification are separate."
                    : "HTTP group within PG02/Full. External qualification is separate.";
                receipt.Save();
                if (!login.Success || !f.Admin.AuthenticatedCookie || f.Admin.Csrf == null)
                    throw new InvalidOperationException("Assertion-free PG02 native authentication setup failed.");
                // First business request: valid native wire, real preceding app.
                // This must be an actual capability RED, never a compile surrogate.
                var admission = await f.Call("UnitMeasure", "List", E(("Take", 1)), "C/crud/UnitMeasure/admission");
                f.Check("C", "crud/UnitMeasure", "admission", admission.Result.Success && admission.Result.ContentType == "application/json" &&
                    admission.Result.Json.TryGetProperty("Entities", out var entities) && entities.ValueKind == System.Text.Json.JsonValueKind.Array &&
                    admission.Result.Json.GetProperty("TotalCount").GetInt32() == 0 && admission.Result.Capability == null,
                    "200 native UnitMeasure/List with empty pristine catalog, no capability denial", admission.Observation);
                await ProviderCases.CapabilityProbes(services, receipt, token);
                ProviderCases.NativePermissions(services, database, receipt);
                await PermissionLifecycleCases.Run(services, database, receipt, token);
                await PermissionConcurrencyCases.Run(services, database, receipt, token);
                await HttpCases.Run(server.Address!, database, receipt, report, token, business);
                await CatalogHttpCapabilityCases.Run(services, f);
                await CatalogHttpCrudCases.Start(f);
                await CatalogHttpValueCases.Run(f);
                var scope = await CatalogHttpScopeCases.Start(f);
                await CatalogHttpNameCases.Run(f, scope);
                await CatalogHttpStageCases.Run(f, server, artifact);
                await CatalogHttpScopeCases.Finish(f, scope);
                await CatalogHttpCrudCases.Finish(f);
                ScopeParentCrosswalk(f);
                await CleanupActors(f);
                await f.RemoveAdminScope();
            }
            catch (Exception ex) { primary = ex; throw; }
            finally
            {
                // Database/process ownership provides final cleanup on a failing
                // scenario. Do not manufacture later business observations or
                // overwrite its primary failure with a receipt-write exception.
                try { f.Book.SaveSummary(); receipt.Save(); }
                catch (Exception ex) { receipt.CleanupFailures.Add(Receipt.Failure.From(ex)); if (primary == null) throw; }
            }
        }
        await using var restarted = ApplicationProcess.Serve(receipt, report, "http-restart", artifact, database.ConnectionString);
        await restarted.Ready(token);
        await HttpCases.Restart(restarted.Address!, database, receipt, token, business);
    }
    private static void ScopeParentCrosswalk(CatalogHttpContext f)
    {
        (string Id, string[] Children)[] crosswalk =
        [
            ("export", ["scope/admin-no-grant", "scope/ordinary-no-grant", "scope/specific-A", "scope/all", "read/view-permission", "export/view-without-export", "export/empty-scope", "scope/filters-intersect"]),
            ("session-scope", ["scope/admin-no-grant", "scope/ordinary-no-grant", "scope/specific-A", "scope/all", "scope/both", "session/query-effects"]),
            ("same-cookie-role", ["role/native-setup", "role/warm-read", "role/warm-write", "role/bindings-before", "role/native-rename", "role/bindings-after", "role/renamed-read", "role/renamed-write", "role/renamed-refresh", "role/referenced-delete", "role-permission/revoke", "role-permission/restore", "cleanup/native-role-dependencies"]),
            ("same-cookie-membership", ["membership/revoke", "membership/restore"]),
            ("same-cookie-permission", ["direct-permission/revoke", "direct-permission/restore", "manage/revoke", "manage/restore"]),
            ("same-cookie-grant", ["grant/revoke", "grant/restore", "grant/patch-retain-specific", "grant/patch-retain-all", "grant/patch-specific-to-all", "grant/patch-all-to-specific"]),
            ("same-cookie-account", ["account/deactivate", "account/after-signout", "account/reactivate"])
        ];
        foreach (var row in crosswalk)
            f.Receipt.Check("PG02-07", row.Id, row.Children.All(child => f.Book.Passed("S", child)),
                "Required native HTTP lifecycle obligations, each backed by its complete frozen child observations", f.Book.References("S", row.Children));
    }
    private static async Task CleanupActors(CatalogHttpContext f)
    {
        foreach (var grant in f.Grants.ToArray())
            if (grant != f.AdminGrant) await f.Delete("UserWarehouseGrant", grant);
        List<object> cleanup = [];
        foreach (var actor in f.Actors)
        {
            if ((await f.Rows("Users", "\"UserId\"=@id", PostgresDatabase.P("id", actor.Id))).Length == 0) continue; // Explicit role child already deleted its user.
            var response = await f.Service(f.Admin, "Administration/User/Delete", E(("EntityId", actor.Id)), "cleanup/native-synthetic-user");
            var absent = (await f.Rows("Users", "\"UserId\"=@id", PostgresDatabase.P("id", actor.Id))).Length == 0;
            cleanup.Add(new { actor.Id, actor.Username, absent, response.Observation });
            if (!response.Result.Success || !absent) throw new InvalidOperationException("Native synthetic-user cleanup failed.");
        }
        f.Receipt.Facts["httpNativeActorCleanup"] = cleanup;
    }
}
