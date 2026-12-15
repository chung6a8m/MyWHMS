using System.Text.Json;

namespace PostgresFixture;

// PG02-11 option B. Independent Chrome network IDs are required in addition to
// the page's Playwright request, native UI and typed SQL evidence.
internal static class CatalogConsoleContract
{
    private const string Route = "/Services/MasterData/Warehouse/Update";
    private const string ScopePath = "browser-scope/warehouse-scope-browser.json";
    private static readonly string[] Actions = ["actor-revoked-save", "actor-deleted-save", "actor-inactive-save"];
    private sealed record Counts(int Console, int Page, int Chromium, int Runtime, int Updates);
    private sealed record Save(string Check, string Actor, int ActorId, int LoginCalls, string Action, int Requests,
        string Route, int Status, string Code, string? SessionError, int PostedId, Counts Before, Counts After);
    private sealed record Update(string RequestId, string Actor, string Check, string Method, string Path,
        int PostedId, int Responses, int Status, string ResponsePath, string ResponseCheck);
    private sealed record ConsoleEvent(string Actor, string Check, bool ActorPage, string ResourcePath, string Text, string Type);
    private sealed record ChromiumEvent(string Actor, string Check, string Source, string RequestId, string ResourcePath, string Text);
    private sealed record Evidence(Save[] Saves, Update[] Updates, ConsoleEvent[] Console, ChromiumEvent[] Chromium,
        int RuntimeErrors, int OtherConsoleErrors, bool ScopeBound);

    internal static void Probe(Action<string, bool> check)
    {
        Counts Bound(int i) => new(i, 0, i, 0, i);
        var saves = Actions.Select((key, i) => new Save(key, "ordinary", 9, 1, "native-save-and-close-click", 1,
            Route, i == 2 ? 401 : 400, i == 2 ? "NotLoggedIn" : "EntityNotFound", i == 2 ? "AccountInactive" : null,
            i == 1 ? 5 : 4, Bound(i), Bound(i + 1))).ToArray();
        var u = saves.Select((x, i) => new Update("42." + i, "ordinary", x.Check, "POST", Route, x.PostedId, 1, x.Status, Route, x.Check)).ToArray();
        var c = saves.Select(x => new ConsoleEvent("ordinary", x.Check, true, Route, Message(x.Status), "error")).ToArray();
        var l = u.Select((x, i) => new ChromiumEvent("ordinary", x.Check, "network", x.RequestId, Route, c[i].Text)).ToArray();
        var valid = new Evidence(saves, u, c, l, 0, 0, true);
        void Reject(string name, Evidence altered) => check("console-reject/" + name, Errors(altered).Count != 0);
        check("console-three-bound", Errors(valid).Count == 0);
        Reject("unbound-sql", valid with { ScopeBound = false });
        Reject("other-driver", valid with { OtherConsoleErrors = 1 });
        Reject("javascript", valid with { RuntimeErrors = 1 });
        Reject("extra", valid with { Console = [.. c, c[2]] });
        Reject("missing-log", valid with { Chromium = l[..2] });
        Reject("extra-log", valid with { Chromium = [.. l, l[0]] });
        Reject("wrong-page", valid with { Console = [c[0] with { ActorPage = false }, .. c[1..]] });
        Reject("wrong-actor", valid with { Console = [c[0] with { Actor = "admin" }, .. c[1..]] });
        Reject("wrong-resource", valid with { Console = [c[0] with { ResourcePath = "/Other" }, .. c[1..]] });
        Reject("same-text-assert", valid with { Console = [c[0] with { Type = "assert" }, .. c[1..]] });
        Reject("wrong-text", valid with { Console = [c[0] with { Text = "uncaught error 400" }, .. c[1..]] });
        Reject("same-text-script", valid with { Chromium = [l[0] with { Source = "javascript" }, .. l[1..]] });
        Reject("wrong-request", valid with { Chromium = [l[0] with { RequestId = u[1].RequestId }, .. l[1..]] });
        Reject("reused-request", valid with { Updates = [u[0] with { RequestId = u[1].RequestId }, .. u[1..]],
            Chromium = [l[0] with { RequestId = u[1].RequestId }, .. l[1..]] });
        Reject("wrong-method", valid with { Updates = [u[0] with { Method = "GET" }, .. u[1..]] });
        Reject("wrong-entity", valid with { Updates = [u[0] with { PostedId = 5 }, .. u[1..]] });
        Reject("wrong-status", valid with { Updates = [u[0] with { Status = 403 }, .. u[1..]] });
        Reject("multiple-responses", valid with { Updates = [u[0] with { Responses = 2 }, .. u[1..]] });
        Reject("wrong-service-code", valid with { Saves = [saves[0] with { Code = "AccessDenied" }, .. saves[1..]] });
        Reject("missing-session-header", valid with { Saves = [.. saves[..2], saves[2] with { SessionError = null }] });
        Reject("wrong-window", valid with { Saves = [saves[0] with { Before = Bound(1) }, .. saves[1..]] });
        Reject("late", valid with { Saves = [saves[0] with { After = Bound(0) }, .. saves[1..]] });
        Reject("missing-save", valid with { Saves = saves[..2] });
        Reject("redispatch", valid with { Updates = [.. u, u[0]] });
        Reject("reordered", valid with { Console = [c[1], c[0], c[2]] });
    }

    private static string Message(int status) => "Failed to load resource: the server responded with a status of " +
        (status == 400 ? "400 (Bad Request)" : "401 (Unauthorized)");

    private static List<string> Errors(Evidence data)
    {
        List<string> errors = [];
        if (!data.ScopeBound) errors.Add("Native scope and SQL evidence changed");
        if (data.RuntimeErrors != 0) errors.Add("JavaScript runtime error");
        if (data.OtherConsoleErrors != 0) errors.Add("Console error outside the scope journey");
        if (data.Saves.Length != 3 || data.Updates.Length != 3 ||
            data.Updates.Select(x => x.RequestId).Distinct(StringComparer.Ordinal).Count() != 3)
            errors.Add("Expected three unique native Updates");
        if (data.Console.Length != data.Chromium.Length || data.Console.Length > 3)
            errors.Add("Unpaired or additional console events");
        if (errors.Count > 0) return errors;

        int seen = 0;
        for (int i = 0; i < Actions.Length; i++)
        {
            var key = Actions[i];
            var save = data.Saves[i];
            var update = data.Updates[i];
            int status = i == 2 ? 401 : 400;
            if (save.Check != key || save.Actor != "ordinary" || save.ActorId <= 0 || save.ActorId != data.Saves[0].ActorId ||
                save.LoginCalls != 1 || save.Action != "native-save-and-close-click" || save.Requests != 1 ||
                save.Route != Route || save.Status != status || save.PostedId <= 0 ||
                save.Code != (i == 2 ? "NotLoggedIn" : "EntityNotFound") || save.SessionError != (i == 2 ? "AccountInactive" : null))
                errors.Add(key + "/native-denial");
            if (string.IsNullOrWhiteSpace(update.RequestId) || update.Actor != "ordinary" || update.Check != key ||
                update.Method != "POST" || update.Path != Route || update.PostedId != save.PostedId ||
                update.Responses != 1 || update.Status != status || update.ResponsePath != Route || update.ResponseCheck != key)
                errors.Add(key + "/network");
            if (save.Before != new Counts(seen, 0, seen, 0, i)) errors.Add(key + "/before-click");
            // A browser may emit no resource message. If emitted, it must be the
            // only event in this click window and have an independent network ID.
            if (save.After.Console > seen && seen < data.Console.Length)
            {
                var browser = data.Console[seen];
                var log = data.Chromium[seen];
                if (browser != new ConsoleEvent("ordinary", key, true, Route, Message(status), "error") ||
                    log != new ChromiumEvent("ordinary", key, "network", update.RequestId, Route, Message(status)))
                    errors.Add(key + "/unattributed-console");
                seen++;
            }
            if (save.After != new Counts(seen, 0, seen, 0, i + 1)) errors.Add(key + "/after-outcome");
        }
        if (seen != data.Console.Length) errors.Add("Console event outside the measured Save windows");
        return errors;
    }

    public static (object Evidence, bool Passed) Assess(Receipt receipt, string report, int allConsole, string observedHash)
    {
        var binding = JsonSerializer.SerializeToElement(receipt.Facts["browserScope"], Receipt.Json);
        var path = Path.Combine(report, ScopePath);
        var sql = Path.Combine(report, "browser-scope/sql-scope-observations.jsonl");
        var bound = observedHash == binding.GetProperty("sha256").GetString() && Receipt.Hash(path) == observedHash &&
            Receipt.Hash(sql) == binding.GetProperty("sqlSha256").GetString() &&
            receipt.Assertions.Count(x => x.Case == "PG02-11" && x.Id.StartsWith("scope-", StringComparison.Ordinal) && x.Passed) == 3;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        T Read<T>(string key) => root.GetProperty(key).Deserialize<T>(Receipt.Json) ?? throw new InvalidDataException(key);
        List<Save> saves = [];
        foreach (var check in root.GetProperty("checks").EnumerateArray())
        {
            var o = check.GetProperty("observation");
            if (!o.TryGetProperty("staleSave", out var save)) continue;
            var net = save.GetProperty("network");
            if (net.ValueKind != JsonValueKind.Object) continue; // A pre-dispatch lock cannot prove a server rejection.
            var window = save.GetProperty("errors");
            saves.Add(new(check.GetProperty("check").GetString()!, o.GetProperty("actor").GetString()!,
                o.GetProperty("actorId").GetInt32(), o.GetProperty("loginCalls").GetInt32(),
                save.GetProperty("action").GetString()!, save.GetProperty("requestCount").GetInt32(),
                net.GetProperty("route").GetString()!, net.GetProperty("status").GetInt32(),
                net.GetProperty("code").GetString()!, net.GetProperty("sessionError").GetString(),
                net.GetProperty("postedId").GetInt32(), window.GetProperty("beforeClick").Deserialize<Counts>(Receipt.Json)!,
                window.GetProperty("afterOutcome").Deserialize<Counts>(Receipt.Json)!));
        }
        var events = Read<ConsoleEvent[]>("consoleErrors");
        var data = new Evidence([.. saves], Read<Update[]>("updates"), events, Read<ChromiumEvent[]>("chromiumErrors"),
            root.GetProperty("runtimeErrors").GetArrayLength(), allConsole - events.Length, bound);
        var errors = Errors(data);
        return (new { decision = "PG02-11-B", literalZeroConsoleErrors = allConsole == 0, data, errors }, errors.Count == 0);
    }
}
