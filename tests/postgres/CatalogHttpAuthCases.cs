using System.Globalization;
using static PostgresFixture.CatalogHttpContext;

namespace PostgresFixture;

internal static class CatalogHttpAuthCases
{
    public static async Task BusinessBoundaries(CatalogHttpContext f)
    {
        using var anonymous = f.NewSession();
        await anonymous.Send("GET", "/Account/Login", f.Token); // Only in-memory antiforgery setup.
        foreach (var mode in new[] { "anonymous", "wrong-account", "missing-csrf", "invalid-csrf" })
        {
            var before = await f.Snapshot(CatalogContract.CatalogTableNames);
            List<object> observations = []; bool passed = true;
            foreach (var table in CatalogContract.CatalogTableNames)
            {
                var route = "/Services/" + Module(table) + "/List";
                var session = mode == "anonymous" ? anonymous : f.Admin;
                var response = await session.Send("POST", route, f.Token, E(("Take", 1)),
                    csrf: mode == "missing-csrf" ? "missing" : mode == "invalid-csrf" ? "invalid-pg02-fixture-token" : "current",
                    account: mode == "wrong-account" ? f.Database.OrdinaryId.ToString(CultureInfo.InvariantCulture) : "current");
                var body = f.Evidence.Capture("POST", route, "C/auth/new-business-services/" + mode, response);
                var code = mode == "anonymous" ? "NotLoggedIn" : mode == "wrong-account" ? "AccountChanged" : "AntiforgeryRejected";
                var status = mode == "anonymous" ? 401 : mode == "wrong-account" ? 409 : 400;
                var good = Error(new(response, body), code, status: status) && response.SessionError == code && response.Cache == "no-store" &&
                    !response.Json.TryGetProperty("Entities", out _);
                passed &= good; observations.Add(new { table, passed = good, response = response.Observation, original = body });
            }
            var after = await f.Snapshot(CatalogContract.CatalogTableNames);
            f.Check("C", "auth/new-business-services", mode, passed && before == after,
                "Native session/account/antiforgery precedence across all seventeen actual List services; no business effects", new { observations, before, after });
        }
    }
}
