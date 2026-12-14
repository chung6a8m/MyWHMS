using System.Security.Cryptography;
using System.Text.Json;

namespace PostgresFixture;

internal sealed class CatalogHttpEvidence
{
    public sealed record Body(string Path, string Sha256, int ByteCount, string Method, string Route,
        int Status, string? ContentType, string? ContentDisposition, string? ContentEncoding, string Observation);
    private readonly string report;
    private readonly List<Body> bodies = [];
    public IReadOnlyList<Body> Bodies => bodies.AsReadOnly();
    public CatalogHttpEvidence(string report) { this.report = report; Directory.CreateDirectory(System.IO.Path.Combine(report, "http-business")); Save(); }

    // Existing foundation HTTP cases share this evidence sink in PG02 only.
    // Auth pages, login transports, bootstrap bundles and UserData never enter it.
    public void CaptureLegacyBusiness(string method, string route, HttpCases.Result response)
    {
        var path = route.Split('?')[0];
        if (path.StartsWith("/Services/", StringComparison.Ordinal) && path != "/Services/Administration/User/Create" && response.ContentType != "text/html")
        {
            Capture(method, path, "current-stage-foundation-http", response); return;
        }
        var script = path.StartsWith("/DynJS.axd/", StringComparison.Ordinal);
        var name = script && path.EndsWith(".js", StringComparison.Ordinal) ? path[11..^3] :
            path.StartsWith("/DynamicData/", StringComparison.Ordinal) ? path[13..] : "";
        if (CatalogContract.LookupScripts.Contains(name, StringComparer.Ordinal) ||
            CatalogContract.FormColumns.Any(x => name == "Form." + x || name == "Columns." + x) ||
            name is "Lookup.Administration.Language" or "Lookup.Administration.Role" or "Columns.Administration.User" or "Columns.Administration.Role" or "Columns.Administration.Language")
            Capture(method, path, "current-stage-foundation-business-script", response);
    }

    public Body Capture(string method, string route, string observation, HttpCases.Result response)
    {
        if (!(route.StartsWith("/Services/", StringComparison.Ordinal) || route.StartsWith("/DynamicData/", StringComparison.Ordinal) || route.StartsWith("/DynJS.axd/", StringComparison.Ordinal)) ||
            route.Contains("RemoteData.UserData", StringComparison.Ordinal) || response.ContentType == "text/html" || Secret(response.Json))
            throw new InvalidOperationException("Raw retention requires an explicitly selected secret-free business response.");
        if (route == "/Services/Administration/User/Create") throw new InvalidOperationException("Credential setup retains safe identity/status projections only.");
        var extension = response.ContentType switch
        {
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ".xlsx",
            "application/json" => ".json",
            "application/javascript" or "text/javascript" => ".js",
            _ => ".body"
        };
        var relative = "http-business/" + (bodies.Count + 1).ToString("D6", System.Globalization.CultureInfo.InvariantCulture) + extension;
        var path = System.IO.Path.Combine(report, relative);
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) stream.Write(response.EntityBytes);
        var item = new Body(relative, Convert.ToHexString(SHA256.HashData(response.EntityBytes)).ToLowerInvariant(), response.EntityBytes.Length,
            method, route, response.Status, response.ContentType, response.ContentDisposition, response.ContentEncoding, observation);
        bodies.Add(item); Save(); return item;
    }
    private void Save() => File.WriteAllText(System.IO.Path.Combine(report, "http-business-index.json"), JsonSerializer.Serialize(new
    {
        schema = "pg02-business-entity-bytes-v1", originalEntityBytes = true,
        authBodiesRetained = false, credentialsOrCookieHashesRetained = false, responses = bodies
    }, Receipt.Json));
    private static bool Secret(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().Any(x => x.Name.ToLowerInvariant() is
            "password" or "passwordhash" or "passwordsalt" or "csrftoken" or "antiforgerytoken" or "token" or "accesstoken" or "refreshtoken" or
            "cookie" or "set-cookie" or "authorization" || Secret(x.Value)),
        JsonValueKind.Array => element.EnumerateArray().Any(Secret),
        _ => false
    };
}
