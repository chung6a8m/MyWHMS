using System.Net;

internal static class DocumentPrintMatrix
{
    internal static Task Printed(Session session, string kind, string id, params string[] expected)
        => Printable(session, kind, id, null, expected);

    internal static async Task Printable(Session session, string kind, string id, string? revision, params string[] expected)
    {
        session.SetCulture("en-US");
        using var response = await session.Get(PrintPath(kind, id, revision));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        var missing = expected.Where(value => !html.Contains(value, StringComparison.Ordinal)).ToArray();
        if (missing.Length > 0)
            throw new FixtureFailure($"06A-PRINT {kind} {id} (HTTP {(int)response.StatusCode}) missing {string.Join(" | ", missing)}");
        Check($"{kind} renders localized document facts and exact text for {id} (HTTP {(int)response.StatusCode})",
            response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType == "text/html" &&
            response.Headers.CacheControl?.NoStore == true && html.Contains("PrintWarehouseDocument", StringComparison.Ordinal));
    }

    internal static async Task Unavailable(Session session, string kind, string id, string scenario, string? revision = null)
    {
        using var response = await session.Get(PrintPath(kind, id, revision));
        using var missing = await session.Get(PrintPath(kind, long.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture), revision));
        Check($"{kind} {scenario} is indistinguishable from an unknown document (HTTP {(int)response.StatusCode})",
            response.StatusCode == HttpStatusCode.NotFound && missing.StatusCode == HttpStatusCode.NotFound &&
            response.Headers.CacheControl?.NoStore == true && missing.Headers.CacheControl?.NoStore == true &&
            await response.Content.ReadAsStringAsync() == await missing.Content.ReadAsStringAsync());
    }

    internal static async Task PermissionDenied(Session session, string kind, string id, string permission, string? revision = null)
    {
        using var response = await session.Get(PrintPath(kind, id, revision));
        Check($"{kind} denies an existing session without {permission} (HTTP {(int)response.StatusCode})",
            response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect &&
            response.Headers.CacheControl?.NoStore == true &&
            !(await response.Content.ReadAsStringAsync()).Contains("PrintWarehouseDocument", StringComparison.Ordinal));
    }

    private static string PrintPath(string kind, string id, string? revision = null)
    {
        var path = $"/Reports/Documents/Print/{kind}?id={Uri.EscapeDataString(id)}";
        return revision is null ? path : path + "&revision=" + Uri.EscapeDataString(revision);
    }

    private static void Check(string description, bool passed)
    {
        if (!passed)
            throw new FixtureFailure($"06A-PRINT {description}");
        Console.WriteLine($"PASS 06A-PRINT {description}");
    }
}
