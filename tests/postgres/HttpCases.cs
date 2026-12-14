using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PostgresFixture;

internal static class HttpCases
{
    internal sealed record Result(int Status, [property: System.Text.Json.Serialization.JsonIgnore] string Text,
        [property: System.Text.Json.Serialization.JsonIgnore] JsonElement Json, string? ContentType, string? Capability,
        string? SessionError, string? Cache, string? Location, bool AuthCookieSet)
    {
        [System.Text.Json.Serialization.JsonIgnore] public byte[] EntityBytes { get; init; } = [];
        public string? ContentDisposition { get; init; }
        public string? ContentEncoding { get; init; }
        public bool RequestHadAuthCookie { get; init; }
        public bool RequestUsedInitialCookie { get; init; }
        public bool ResponseHasAuthCookie { get; init; }
        public bool AuthCookieChanged { get; init; }
        public string? Code => Json.ValueKind == JsonValueKind.Object && Json.TryGetProperty("Error", out var e) && e.TryGetProperty("Code", out var code) ? code.GetString() : null;
        public bool Success => Status == 200 && Code == null;
        public bool IsUnavailable(PostgresStage stage) => Status == 503 && Code == "CapabilityUnavailable" &&
            Capability == (stage == PostgresStage.PG01 ? "PostgresFoundation" : CatalogContract.Capability) && Cache == "no-store";
        public object Observation => new { Status, Code, ContentType, Capability, SessionError, Cache, Location, AuthCookieSet,
            entityByteCount = EntityBytes.Length, textProjectionByteCount = System.Text.Encoding.UTF8.GetByteCount(Text),
            ContentDisposition, ContentEncoding, RequestHadAuthCookie, RequestUsedInitialCookie, ResponseHasAuthCookie, AuthCookieChanged };
    }
    internal sealed class Session(Uri address, List<object> observations, bool safeAuthEvidence = false, CatalogHttpEvidence? businessEvidence = null) : IDisposable
    {
        private readonly HttpClientHandler handler = new() { AllowAutoRedirect = false, UseProxy = false };
        private HttpClient? client;
        private string? initialAuthCookie;
        private HttpClient Client => client ??= new(handler) { BaseAddress = address, Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 4 * 1024 * 1024 };
        public string? Account { get; set; }
        public string Culture { get; set; } = safeAuthEvidence ? "en-US" : "";
        public int LoginCalls { get; private set; }
        [System.Text.Json.Serialization.JsonIgnore]
        public string? Csrf => handler.CookieContainer.GetCookies(address)["CSRF-TOKEN"]?.Value is { } value ? Uri.UnescapeDataString(value) : null;
        private string? AuthCookie => handler.CookieContainer.GetCookies(address)[".AspNetAuth"]?.Value;
        public bool AuthenticatedCookie => AuthCookie != null;
        public bool SameInitialCookie => initialAuthCookie != null && AuthCookie == initialAuthCookie;
        public async Task<Result> Send(string method, string path, CancellationToken token, object? body = null, string csrf = "current", string? account = "current", bool form = false)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            var cookieBefore = AuthCookie;
            if ((account == "current" ? Account : account) is { } bound) request.Headers.Add("X-MyWHMS-Account", bound);
            if ((csrf == "current" ? Csrf : csrf == "missing" ? null : csrf) is { } anti) request.Headers.Add("X-CSRF-TOKEN", anti);
            if (Culture.Length != 0) request.Headers.Add("Accept-Language", Culture);
            if (body != null) request.Content = form ? new FormUrlEncodedContent((IEnumerable<KeyValuePair<string, string>>)body) : JsonContent.Create(body);
            using var response = await Client.SendAsync(request, token);
            var contentType = response.Content.Headers.ContentType?.MediaType;
            var bytes = await response.Content.ReadAsByteArrayAsync(token);
            var text = contentType?.Contains("image", StringComparison.Ordinal) == true ? "<binary>" : System.Text.Encoding.UTF8.GetString(bytes);
            JsonElement json = default;
            if (bytes.Length != 0 && contentType?.Contains("json", StringComparison.Ordinal) == true) json = JsonDocument.Parse(text).RootElement.Clone();
            // Auth projections are explicitly not original response bodies. CSRF stays in the
            // in-memory cookie jar; a PG02 receipt must never serialize a refreshed token.
            if (safeAuthEvidence && path.StartsWith("/Account/", StringComparison.Ordinal) && json.ValueKind == JsonValueKind.Object)
                json = JsonSerializer.SerializeToElement(json.EnumerateObject().Where(x => x.Name is
                    "Error" or "UserId" or "AccountInactive" or "IssuedUtc" or "ExpiresUtc" or "UserData" or "DeniedServiceActions" or "Warehouses")
                    .ToDictionary(x => x.Name, x => x.Value.Clone()));
            string? Header(string name) => response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;
            var result = new Result((int)response.StatusCode, text, json, contentType, Header("X-MyWHMS-Capability"), Header("X-MyWHMS-Session-Error"),
                Header("Cache-Control"), response.Headers.Location?.ToString(), response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(x => x.StartsWith(".AspNetAuth=", StringComparison.Ordinal)))
            {
                EntityBytes = bytes, ContentDisposition = response.Content.Headers.ContentDisposition?.ToString(),
                ContentEncoding = string.Join(", ", response.Content.Headers.ContentEncoding), RequestHadAuthCookie = cookieBefore != null,
                RequestUsedInitialCookie = initialAuthCookie != null && cookieBefore == initialAuthCookie,
                ResponseHasAuthCookie = AuthenticatedCookie, AuthCookieChanged = cookieBefore != AuthCookie
            };
            observations.Add(new { method, path, result = result.Observation });
            businessEvidence?.CaptureLegacyBusiness(method, path, result);
            return result;
        }
        public async Task<Result> Login(string username, string password, int id, CancellationToken token)
        {
            LoginCalls++;
            await Send("GET", "/Account/Login", token);
            var result = await Send("POST", "/Account/Login", token, new { Username = username, Password = password });
            Account = id.ToString(CultureInfo.InvariantCulture);
            initialAuthCookie = AuthCookie;
            if (safeAuthEvidence && result.Success) await Send("GET", "/Account/SessionStatus?refreshToken=true", token);
            return result;
        }
        public async Task<Result> Service(string name, object body, CancellationToken token) => await Send("POST", "/Services/" + name, token, body);
        public Session Clone()
        {
            var copy = new Session(address, observations, safeAuthEvidence, businessEvidence) { Account = Account, Culture = Culture,
                initialAuthCookie = initialAuthCookie, LoginCalls = LoginCalls };
            foreach (Cookie cookie in handler.CookieContainer.GetCookies(address)) copy.handler.CookieContainer.Add(address, new Cookie(cookie.Name, cookie.Value, cookie.Path));
            return copy;
        }
        public void Dispose() { client?.Dispose(); handler.Dispose(); }
    }
    private static bool Has(JsonElement root, string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) && value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);
    private static bool Envelope(JsonElement data, int id, string name, params string[] permissions) =>
        data.ValueKind == JsonValueKind.Object && data.GetProperty("UserId").GetInt32() == id && data.GetProperty("Username").GetString() == name &&
        !data.GetProperty("IsAdmin").GetBoolean() && data.GetProperty("Permissions").EnumerateObject().Where(x => x.Value.GetBoolean()).Select(x => x.Name).Order(StringComparer.Ordinal).SequenceEqual(permissions.Order(StringComparer.Ordinal));
    private static bool UserRead(Result result, PostgresDatabase database) => result.Success && Has(result.Json, "Entities") &&
        result.Json.GetProperty("Entities").EnumerateArray().Any(x => x.GetProperty("UserId").GetInt32() == database.OrdinaryId && x.GetProperty("Username").GetString() == "pgordinary") &&
        result.Json.GetProperty("Entities").EnumerateArray().All(x => !Has(x, "PasswordHash") && !Has(x, "PasswordSalt") && !Has(x, "NormalizedUsername") && !Has(x, "NormalizedEmail"));

    public static async Task Run(Uri address, PostgresDatabase database, Receipt receipt, string report, CancellationToken token, CatalogHttpEvidence? businessEvidence = null)
    {
        var observations = new List<object>(); receipt.Facts["http"] = observations;
        using var admin = new Session(address, observations, receipt.Stage == PostgresStage.PG02, businessEvidence);
        var page = await admin.Send("GET", "/Account/Login", token);
        if (receipt.Stage == PostgresStage.PG01) File.WriteAllText(Path.Combine(report, "login.html"), page.Text);
        var paths = Regex.Matches(page.Text, "(?:src|href)=[\"']([^\"']+)[\"']").Select(x => WebUtility.HtmlDecode(x.Groups[1].Value))
            .Concat(Regex.Matches(page.Text, "import\\s+\\w+\\s+from\\s+['\"]([^'\"]+)['\"]").Select(x => x.Groups[1].Value))
            .Where(x => x.StartsWith('/') && x != "/" && !x.StartsWith("/Account/", StringComparison.Ordinal)).Distinct().Order(StringComparer.Ordinal).ToArray();
        List<object> dependencies = []; bool dependencyPass = true;
        foreach (var path in paths)
        {
            var result = await admin.Send("GET", path, token);
            var passed = result.Status == 200 && (path.Split('?')[0].EndsWith(".js", StringComparison.Ordinal) ? result.ContentType is "text/javascript" or "application/javascript" : true);
            dependencyPass &= passed; dependencies.Add(new { path, passed, response = result.Observation });
        }
        var form = await admin.Send("GET", "/DynamicData/Form.Membership.Login", token);
        var language = await admin.Send("GET", "/DynamicData/Lookup.Administration.Language", token);
        receipt.Check("PG01-06", "login-page-dependencies", page.Status == 200 && page.ContentType == "text/html" && dependencyPass && paths.Length > 10 &&
            paths.Any(x => x.StartsWith("/esm/Modules/Membership/Account/Login/LoginPage.js", StringComparison.Ordinal)) &&
            paths.Any(x => x.StartsWith("/esm/Modules/Common/ScriptInit.js", StringComparison.Ordinal)) &&
            paths.Any(x => x.StartsWith("/DynJS.axd/LocalText.Site.", StringComparison.Ordinal)) &&
            page.Text.Contains("Lookup.Administration.Language", StringComparison.Ordinal) && form.Success && language.Success && admin.Csrf != null &&
            Regex.IsMatch(page.Text, "\"canSignUp\"\\s*:\\s*false") && Regex.IsMatch(page.Text, "\"canResetPassword\"\\s*:\\s*false"),
            "Rendered login's local resources, required modules/form/language/localtext and CSRF; unsupported account choices hidden", dependencies);
        var anonymous = await admin.Service("Administration/User/List", new { }, token);
        receipt.Check("PG01-06", "anonymous-denied", anonymous.Status == 401 && anonymous.Code == "NotLoggedIn" && !admin.AuthenticatedCookie && !Has(anonymous.Json, "Entities"), "401/NotLoggedIn, no cookie/data", anonymous.Observation);
        var bad = await admin.Send("POST", "/Account/Login", token, new { Username = "admin", Password = database.Password + "-invalid" });
        var deniedAgain = await admin.Service("Administration/User/List", new { }, token);
        receipt.Check("PG01-06", "bad-login", bad.Status == 400 && bad.Code == "AuthenticationError" && !admin.AuthenticatedCookie && deniedAgain.Status == 401, "400/AuthenticationError and remains anonymous", bad.Observation);
        var login = await admin.Login("ADMIN", database.Password, database.AdminId, token);
        receipt.Check("PG01-06", "admin-login", login.Success && admin.AuthenticatedCookie && login.AuthCookieSet, "Mixed-case ADMIN login authenticates seed", login.Observation);
        var status = await admin.Send("GET", "/Account/SessionStatus?refreshToken=true&refreshAuthorization=true", token);
        receipt.Check("PG01-06", "session-csrf", status.Success && status.Json.GetProperty("UserId").GetString() == admin.Account && !status.Json.GetProperty("AccountInactive").GetBoolean() && admin.Csrf != null,
            "Same active account and authenticated CSRF token", status.Json);
        var users = await admin.Service("Administration/User/List", new { }, token);
        receipt.Check("PG01-06", "authenticated-read", UserRead(users, database), "Native User/List returns fixture identity and no secret/normalized fields", users.Json);
        var noCsrf = await admin.Send("POST", "/Services/Administration/User/List", token, new { }, csrf: "missing");
        receipt.Check("PG01-06", "csrf-missing", noCsrf.Status == 400 && noCsrf.Code == "AntiforgeryRejected" && !Has(noCsrf.Json, "Entities"), "400/AntiforgeryRejected", noCsrf.Observation);
        var invalidCsrf = await admin.Send("POST", "/Services/Administration/User/List", token, new { }, csrf: "invalid-fixture-token");
        receipt.Check("PG01-06", "csrf-invalid", invalidCsrf.Status == 400 && invalidCsrf.Code == "AntiforgeryRejected" && !Has(invalidCsrf.Json, "Entities"), "400/AntiforgeryRejected", invalidCsrf.Observation);
        var wrong = await admin.Send("POST", "/Services/Administration/User/List", token, new { }, account: database.OrdinaryId.ToString());
        receipt.Check("PG01-06", "account-mismatch", wrong.Status == 409 && wrong.Code == "AccountChanged" && wrong.SessionError == "AccountChanged" && !Has(wrong.Json, "Entities"), "409/AccountChanged", wrong.Observation);
        var passive = await admin.Send("GET", "/Account/SessionStatus", token);
        receipt.Check("PG01-06", "passive-session", passive.Success && passive.Json.GetProperty("UserId").GetString() == admin.Account && !passive.AuthCookieSet &&
            DateTimeOffset.Parse(passive.Json.GetProperty("ExpiresUtc").GetString()!, CultureInfo.InvariantCulture) > DateTimeOffset.Parse(passive.Json.GetProperty("IssuedUtc").GetString()!, CultureInfo.InvariantCulture) &&
            !Has(passive.Json, "UserData") && !Has(passive.Json, "Warehouses"), "Passive active status has finite lifetime and no renewal/authorization/warehouse payload", passive.Json);
        var direct = await admin.Send("GET", "/DynamicData/RemoteData.UserData", token);
        var adminPermissions = receipt.Stage == PostgresStage.PG01 ? new[] { "Administration:Security", "Administration:Translation" } : CatalogContract.AdminPermissions;
        var deniedService = receipt.Stage == PostgresStage.PG01 ? "Services/MasterData/UnitMeasure/List" : "Services/Purchasing/PurchaseOrder/List";
        receipt.Check("PG01-07", "admin-envelope", direct.Success && Envelope(direct.Json, database.AdminId, "admin", adminPermissions) &&
            Envelope(status.Json.GetProperty("UserData"), database.AdminId, "admin", adminPermissions) &&
            status.Json.GetProperty("DeniedServiceActions").EnumerateArray().Any(x => x.GetString() == deniedService),
            new { isAdmin = false, permissions = adminPermissions, deniedService }, new { direct = direct.Json, session = status.Json });
        var dashboard = await admin.Send("GET", "/", token);
        receipt.Check("PG01-07", "admin-shell", dashboard.Status == 200 &&
            dashboard.Text.Contains(receipt.Stage == PostgresStage.PG01 ? "PostgreSQL foundation is ready" : "PostgreSQL", StringComparison.Ordinal) &&
            !dashboard.Text.Contains("WarehouseDashboard", StringComparison.Ordinal) &&
            dashboard.Text.Contains("href=\"/MasterData/", StringComparison.Ordinal) == (receipt.Stage == PostgresStage.PG02) &&
            dashboard.Text.Contains("href=\"/Administration/User\"", StringComparison.Ordinal),
            "Bounded PostgreSQL landing and stage-specific native navigation; no unported warehouse dashboard", dashboard.Observation);
        List<object> forbidden = []; bool forbiddenPass = true;
        foreach (var (method, path) in receipt.Stage == PostgresStage.PG01 ? FoundationContract.DeniedRoutes : CatalogContract.DeniedRoutes)
        {
            var result = await admin.Send(method, path, token, method == "POST" ? new { } : null);
            forbiddenPass &= result.IsUnavailable(receipt.Stage) && !Has(result.Json, "Entities");
            forbidden.Add(new { method, path, passed = result.IsUnavailable(receipt.Stage), response = result.Observation });
        }
        // Native method routing must not turn a wrong verb into an admitted foundation request.
        var wrongMethod = await admin.Send("GET", "/Services/Administration/User/List", token);
        forbiddenPass &= wrongMethod.Status is 404 or 405;
        receipt.Check("PG01-07", "forbidden-routes", forbiddenPass, "503/CapabilityUnavailable for explicit business paths; wrong foundation verb keeps native 404/405", new { forbidden, wrongMethod = wrongMethod.Observation });
        List<object> warehouse = []; bool warehousePass = true;
        var validWarehouseQueries = receipt.Stage == PostgresStage.PG01 ? FoundationContract.WarehouseQueries[..3] : CatalogContract.ValidWarehouseQueries;
        var invalidWarehouseQueries = receipt.Stage == PostgresStage.PG01 ? FoundationContract.WarehouseQueries[3..] : CatalogContract.InvalidWarehouseQueries;
        foreach (var query in validWarehouseQueries.Concat(invalidWarehouseQueries))
        {
            var result = await admin.Send("GET", "/Account/SessionStatus" + query, token);
            var refresh = receipt.Stage == PostgresStage.PG02 && query.EndsWith("=true", StringComparison.OrdinalIgnoreCase);
            var passed = validWarehouseQueries.Contains(query, StringComparer.Ordinal)
                ? result.Success && Has(result.Json, "Warehouses") == refresh : result.IsUnavailable(receipt.Stage);
            warehousePass &= passed; warehouse.Add(new { query, passed, response = result.Observation });
        }
        receipt.Check("PG01-07", "warehouse-parameters", warehousePass, new { allowed = validWarehouseQueries, denied = invalidWarehouseQueries }, warehouse);
        await AlternateInputs(admin, receipt, token);
        await DynamicTransports(admin, receipt, token);
        await PermissionMutations(admin, database, receipt, token);
        using var ordinary = new Session(address, observations, receipt.Stage == PostgresStage.PG02, businessEvidence);
        var ordinaryLogin = await ordinary.Login("pgordinary", database.Password, database.OrdinaryId, token);
        var ordinaryStatus = await ordinary.Send("GET", "/Account/SessionStatus?refreshToken=true&refreshAuthorization=true", token);
        var ordinaryRead = await ordinary.Service("Administration/User/List", new { }, token);
        var ordinaryAllowed = await ordinary.Service("Administration/Language/List", new { }, token);
        receipt.Check("PG01-06", "ordinary-login-read", ordinaryLogin.Success && ordinary.AuthenticatedCookie && ordinaryRead.Status == 400 && ordinaryRead.Code == "AccessDenied" &&
            ordinaryAllowed.Success && Has(ordinaryAllowed.Json, "Entities"), "Ordinary native translation grant permits Language/List, denies security User/List", new { login = ordinaryLogin.Observation, userRead = ordinaryRead.Observation, languageRead = ordinaryAllowed.Observation });
        var ordinaryData = await ordinary.Send("GET", "/DynamicData/RemoteData.UserData", token);
        var ordinaryDenied = await ordinary.Service(receipt.Stage == PostgresStage.PG01 ? "MasterData/UnitMeasure/List" : "Purchasing/PurchaseOrder/List", new { }, token);
        var ordinaryPermissions = receipt.Stage == PostgresStage.PG01 ? new[] { "Administration:Translation" } : CatalogContract.OrdinaryPermissions;
        receipt.Check("PG01-07", "ordinary-envelope", ordinaryData.Success && Envelope(ordinaryData.Json, database.OrdinaryId, "pgordinary", ordinaryPermissions) &&
            Envelope(ordinaryStatus.Json.GetProperty("UserData"), database.OrdinaryId, "pgordinary", ordinaryPermissions) && ordinaryDenied.IsUnavailable(receipt.Stage),
            new { isAdmin = false, permissions = ordinaryPermissions, futureCapabilityDenied = true }, new { direct = ordinaryData.Json, session = ordinaryStatus.Json, denied = ordinaryDenied.Observation });
        await AccountPrecedence(admin, ordinary, address, observations, database, receipt, token, businessEvidence);
        var signout = await ordinary.Send("GET", "/Account/Signout", token);
        ordinary.Account = null;
        var outStatus = await ordinary.Send("GET", "/Account/SessionStatus", token);
        var outRead = await ordinary.Service("Administration/User/List", new { }, token);
        receipt.Check("PG01-06", "logout", signout.Status == 302 && !ordinary.AuthenticatedCookie && outStatus.Success && outStatus.Json.GetProperty("UserId").GetString() == "" &&
            outRead.Status == 401 && outRead.Code == "NotLoggedIn", "Native signout expires auth and denies protected reads", new { signout = signout.Observation, status = outStatus.Json, read = outRead.Observation });
    }
    public static async Task Restart(Uri address, PostgresDatabase database, Receipt receipt, CancellationToken token, CatalogHttpEvidence? businessEvidence = null)
    {
        List<object> observations = []; using var session = new Session(address, observations, receipt.Stage == PostgresStage.PG02, businessEvidence);
        var login = await session.Login("admin", database.Password, database.AdminId, token);
        var status = await session.Send("GET", "/Account/SessionStatus?refreshToken=true", token);
        var read = await session.Service("Administration/User/List", new { }, token);
        receipt.Check("PG01-05", "restart-login-read", login.Success && session.AuthenticatedCookie && status.Success && UserRead(read, database),
            "Fresh real login and authenticated read after process restart", observations);
    }
    private static async Task AlternateInputs(Session admin, Receipt receipt, CancellationToken token)
    {
        var allTrue = new Dictionary<string, string> { ["refreshWarehouseScope"] = "true", ["refreshAuthorization"] = "true", ["refreshToken"] = "true" };
        bool pass = true; List<object> results = [];
        foreach (var query in FoundationContract.WarehouseQueries[..3])
        {
            var result = await admin.Send("GET", "/Account/SessionStatus" + query, token, allTrue, form: true);
            pass &= result.Success && !Has(result.Json, "Warehouses") && !Has(result.Json, "UserData"); results.Add(new { query, response = result.Observation });
        }
        var json = await admin.Send("GET", "/Account/SessionStatus", token, new { refreshWarehouseScope = true, refreshAuthorization = true, refreshToken = true });
        pass &= json.Success && !Has(json.Json, "Warehouses") && !Has(json.Json, "UserData");
        var queryWins = await admin.Send("GET", "/Account/SessionStatus?refreshAuthorization=true&refreshWarehouseScope=false", token,
            new Dictionary<string, string> { ["refreshAuthorization"] = "false", ["refreshWarehouseScope"] = "true" }, form: true);
        pass &= queryWins.Success && Has(queryWins.Json, "UserData") && !Has(queryWins.Json, "Warehouses");
        var cannotOverride = await admin.Send("GET", "/Account/SessionStatus?refreshWarehouseScope=true", token,
            new Dictionary<string, string> { ["refreshWarehouseScope"] = "false" }, form: true);
        pass &= receipt.Stage == PostgresStage.PG01 ? cannotOverride.IsUnavailable(receipt.Stage) : cannotOverride.Success && Has(cannotOverride.Json, "Warehouses");
        receipt.Check("PG01-07", "alternate-inputs", pass, "Form/JSON cannot select or override query refresh flags", new { results, json = json.Observation, queryWins = queryWins.Observation, cannotOverride = cannotOverride.Observation });
    }
    private static async Task DynamicTransports(Session admin, Receipt receipt, CancellationToken token)
    {
        bool pass = true; List<object> results = [];
        foreach (var script in FoundationContract.ScriptOnly)
        {
            var json = await admin.Send("GET", "/DynamicData/" + script, token); pass &= json.IsUnavailable(receipt.Stage);
            results.Add(new { script, transport = "json", passed = json.IsUnavailable(receipt.Stage), response = json.Observation });
        }
        foreach (var script in new[] { "ColumnAndFormBundle", "LocalText.Site.en-US.Public" })
        {
            var js = await admin.Send("GET", "/DynJS.axd/" + script + ".js", token);
            var good = js.Status == 200 && js.ContentType is "text/javascript" or "application/javascript"; pass &= good;
            results.Add(new { script, transport = "script", passed = good, response = js.Observation });
        }
        foreach (var script in new[] { "RemoteData.UserData", "Lookup.Administration.Language", "Form.Membership.Login", "Columns.Administration.User" })
        {
            var json = await admin.Send("GET", "/DynamicData/" + script, token); var js = await admin.Send("GET", "/DynJS.axd/" + script + ".js", token);
            var good = json.Success && js.Status == 200 && js.ContentType is "text/javascript" or "application/javascript"; pass &= good;
            results.Add(new { script, transport = "both", passed = good, json = json.Observation, js = js.Observation });
        }
        foreach (var path in new[] { "/DynamicData/RegisteredScripts", "/DynJS.axd/RegisteredScripts.js" })
        {
            var result = await admin.Send("GET", path, token); var good = result.Status == 403 && result.Capability == null; pass &= good;
            results.Add(new { path, passed = good, response = result.Observation });
        }
        receipt.Check("PG01-07", "dynamic-transports", pass, "Data-capable scripts work in both transports; script-only JSON rejected; RegisteredScripts remains native 403", results);
    }
    private static async Task AccountPrecedence(Session admin, Session ordinary, Uri address, List<object> observations, PostgresDatabase database, Receipt receipt, CancellationToken token, CatalogHttpEvidence? businessEvidence = null)
    {
        bool pass = true; List<object> results = [];
        using var anonymous = new Session(address, observations, receipt.Stage == PostgresStage.PG02, businessEvidence);
        var unboundPage = await anonymous.Send("GET", "/Reports/Warehouse/Print", token);
        var hidden = await anonymous.Send("GET", "/DynamicData/Lookup.MasterData.UnitMeasure", token);
        pass &= unboundPage.Status == 302 && unboundPage.Location?.Contains("/Account/Login", StringComparison.Ordinal) == true && hidden.Status == 404;
        results.Add(new { state = "anonymous-unbound", page = unboundPage.Observation, dynamic = hidden.Observation });
        var routes = receipt.Stage == PostgresStage.PG01
            ? new[] { ("GET", "/Reports/Warehouse/Print?whmsAccount="), ("POST", "/Services/MasterData/UnitMeasure/List"), ("GET", "/DynamicData/Lookup.MasterData.UnitMeasure") }
            : new[] { ("GET", "/Reports/Warehouse/Print?whmsAccount="), ("POST", "/Services/Purchasing/PurchaseOrder/List"), ("GET", "/DynamicData/Form.Membership.SignUp") };
        foreach (var (method, path) in routes)
        {
            var actualPath = path.EndsWith('=') ? path + database.OrdinaryId : path;
            var mismatch = await admin.Send(method, actualPath, token, method == "POST" ? new { } : null, account: path.EndsWith('=') ? null : database.OrdinaryId.ToString());
            var anon = await anonymous.Send(method, actualPath, token, method == "POST" ? new { } : null, account: path.EndsWith('=') ? null : database.OrdinaryId.ToString());
            var matched = await ordinary.Send(method, actualPath, token, method == "POST" ? new { } : null);
            pass &= mismatch.Status == 409 && mismatch.Code == "AccountChanged" && mismatch.SessionError == "AccountChanged" &&
                anon.Status == 401 && anon.Code == "NotLoggedIn" && anon.SessionError == "NotLoggedIn" && matched.IsUnavailable(receipt.Stage);
            results.Add(new { actualPath, mismatch = mismatch.Observation, anonymous = anon.Observation, matched = matched.Observation });
        }
        var inactive = new[] { ordinary.Clone(), ordinary.Clone(), ordinary.Clone() };
        try
        {
            var disable = await admin.Service("Administration/User/Update", new { EntityId = database.OrdinaryId, Entity = new { IsActive = 0 } }, token);
            pass &= disable.Success;
            for (int i = 0; i < routes.Length; i++)
            {
                var (method, path) = routes[i]; var actualPath = path.EndsWith('=') ? path + database.OrdinaryId : path;
                var result = await inactive[i].Send(method, actualPath, token, method == "POST" ? new { } : null);
                pass &= result.Status == 401 && result.Code == "NotLoggedIn" && result.SessionError == "AccountInactive";
                results.Add(new { state = "inactive", actualPath, result = result.Observation });
            }
        }
        finally
        {
            foreach (var session in inactive) session.Dispose();
            var enabled = await admin.Service("Administration/User/Update", new { EntityId = database.OrdinaryId, Entity = new { IsActive = 1 } }, token);
            pass &= enabled.Success;
        }
        receipt.Check("PG01-07", "account-precedence", pass, "Wrong account, anonymous bound and inactive identities keep native results before capability; matching active receives 503", results);
    }
    private static async Task PermissionMutations(Session admin, PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        async Task<JsonElement[]> UserRows(int id)
        {
            var result = await admin.Service("Administration/UserPermission/List", new { UserID = id }, token);
            if (!result.Success) throw new InvalidOperationException("Permission List failed: " + result.Text);
            return result.Json.GetProperty("Entities").EnumerateArray().Select(x => x.Clone()).ToArray();
        }
        var initial = await UserRows(database.OrdinaryId);
        var otherBefore = JsonSerializer.Serialize(await UserRows(database.AdminId));
        var original = initial.Single(x => x.GetProperty("PermissionKey").GetString() == "Administration:Translation");
        var id = original.GetProperty("UserPermissionId").GetInt64();
        bool pass = true; List<object> results = [];
        foreach (var (key, granted, label) in new[] { ("administration:translation", false, "true-to-false"), ("ADMINISTRATION:TRANSLATION", true, "false-to-true"),
            ("administration:TRANSLATION", true, "case-only-no-op"), ("Administration:Translation", false, "exact-case-toggle") })
        {
            var update = await admin.Service("Administration/UserPermission/Update", new { UserID = database.OrdinaryId,
                Permissions = new[] { new { PermissionKey = key, Granted = granted }, new { PermissionKey = "warehouse:view", Granted = true } } }, token);
            var rows = await UserRows(database.OrdinaryId); var row = rows.Single(x => x.GetProperty("PermissionKey").GetString() == "Administration:Translation");
            var good = update.Success && rows.Length == 2 && row.GetProperty("UserPermissionId").GetInt64() == id && row.GetProperty("Granted").GetBoolean() == granted &&
                rows.Single(x => x.GetProperty("PermissionKey").GetString() == "Warehouse:View").GetProperty("Granted").GetBoolean() &&
                JsonSerializer.Serialize(await UserRows(database.AdminId)) == otherBefore;
            pass &= good; results.Add(new { label, requestedKey = key, passed = good, update = update.Observation, persisted = rows });
        }
        var remove = await admin.Service("Administration/UserPermission/Update", new { UserID = database.OrdinaryId, Permissions = new[] { new { PermissionKey = "WAREHOUSE:VIEW", Granted = true } } }, token);
        var removed = await UserRows(database.OrdinaryId);
        pass &= remove.Success && removed.Length == 1 && removed[0].GetProperty("PermissionKey").GetString() == "Warehouse:View";
        results.Add(new { label = "removal", response = remove.Observation, persisted = removed });
        var restore = await admin.Service("Administration/UserPermission/Update", new { UserID = database.OrdinaryId, Permissions = new[] {
            new { PermissionKey = "Administration:Translation", Granted = true }, new { PermissionKey = "Warehouse:View", Granted = true } } }, token);
        pass &= restore.Success;
        receipt.Check("PG01-07", "user-permission-mutation", pass,
            "OrdinalIgnoreCase identity; changed grant targets unchanged stored row ID/key, one row; no-op/removal/other-user scope preserved", results);
        await using var connection = await database.Open(token);
        async Task<string> RoleSnapshot() => (string)(await PostgresDatabase.Row(connection,
            "SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY \"RolePermissionId\"),'[]'::jsonb)::text FROM dbo.\"RolePermissions\" t WHERE \"RoleId\"=@role", token, PostgresDatabase.P("role", database.RoleId)))[0]!;
        var roleBefore = await RoleSnapshot();
        var noOp = await admin.Service("Administration/RolePermission/Update", new { RoleID = database.RoleId, Permissions = new[] { "administration:translation" } }, token);
        var noOpUnchanged = noOp.Success && roleBefore == await RoleSnapshot();
        var add = await admin.Service("Administration/RolePermission/Update", new { RoleID = database.RoleId, Permissions = new[] { "ADMINISTRATION:TRANSLATION", "Administration:Security" } }, token);
        var mixed = await admin.Service("Administration/RolePermission/List", new { RoleID = database.RoleId }, token);
        var retained = await RoleSnapshot();
        var roleRemove = await admin.Service("Administration/RolePermission/Update", new { RoleID = database.RoleId, Permissions = new[] { "administration:security" } }, token);
        var remaining = await admin.Service("Administration/RolePermission/List", new { RoleID = database.RoleId }, token);
        var roleRestored = await admin.Service("Administration/RolePermission/Update", new { RoleID = database.RoleId, Permissions = new[] { "Administration:Translation" } }, token);
        var mixedKeys = mixed.Json.GetProperty("Entities").EnumerateArray().Select(x => x.GetString()).Order().ToArray();
        var remainingKeys = remaining.Json.GetProperty("Entities").EnumerateArray().Select(x => x.GetString()).ToArray();
        receipt.Check("PG01-07", "role-permission-set", noOpUnchanged && add.Success && mixed.Success &&
            mixedKeys.SequenceEqual(new[] { "Administration:Security", "Administration:Translation" }) &&
            JsonDocument.Parse(retained).RootElement.EnumerateArray().Single(x => x.GetProperty("PermissionKey").GetString() == "Administration:Translation").GetProperty("RolePermissionId").GetInt64() ==
                JsonDocument.Parse(roleBefore).RootElement[0].GetProperty("RolePermissionId").GetInt64() &&
            roleRemove.Success && remaining.Success && remainingKeys.SequenceEqual(new[] { "Administration:Security" }) && roleRestored.Success,
            "Unchanged case-insensitive role set: case-only no-op, retained stored key/ID, add/removal", new { noOpUnchanged, roleBefore, retained, mixedKeys, remainingKeys });
    }
}
