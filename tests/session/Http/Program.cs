using System.Net;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MyWHMS.Administration;

const string login = "/Account/Login";
const string status = "/Account/SessionStatus";
const string bootstrap = "/Services/Mobile/V1/Bootstrap";
const string list = "/Services/MasterData/UnitMeasure/List";
const string create = "/Services/MasterData/UnitMeasure/Create";
const string fixtureUnit = "Session HTTP oracle";
const int browserPermitLimit = 64;
bool baseline = args.Contains("--baseline", StringComparer.Ordinal);
var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("MYWHMS_SESSION_SQL") ?? "");
if (!Regex.IsMatch(connection.DataSource, @"\A\(localdb\)\\MyWhmsUx_[0-9a-f]{32}\z") ||
    connection.InitialCatalog != "SessionQualification" || !connection.IntegratedSecurity ||
    connection.UserID.Length != 0 || connection.Password.Length != 0)
    throw new InvalidOperationException("Use the disposable session qualification runner.");

await using var sql = new SqlConnection(connection.ConnectionString);
await sql.OpenAsync();
string password = Guid.NewGuid().ToString("N");
string? salt = null;
string hash = UserHelper.GenerateHash(password, ref salt);
using var seed = new SqlCommand("""
    UPDATE dbo.Users SET PasswordHash = @hash, PasswordSalt = @salt
    OUTPUT inserted.UserId WHERE Username = N'admin';
    """, sql);
seed.Parameters.AddWithValue("@hash", hash);
seed.Parameters.AddWithValue("@salt", salt);

var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var address = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/");
listener.Stop();
var clock = new FixtureClock();
var browserScript = Environment.GetEnvironmentVariable("MYWHMS_SESSION_BROWSER_SCRIPT");
bool browserEnabled = !string.IsNullOrWhiteSpace(browserScript);
var fixtureArguments = new List<string> { "--urls", address.ToString(),
        "--applicationName", "MyWHMS.Web", "--environment", "Production",
        "--Data:Default:ConnectionString", connection.ConnectionString,
        "--Data:Default:ProviderName", "Microsoft.Data.SqlClient",
        "--DataProtection:FolderPath", Environment.GetEnvironmentVariable("MYWHMS_SESSION_KEYS")!,
        "--BackgroundJobs:Enabled", "false", "--Logging:LogLevel:Default", "None" };
// Chrome deliberately compresses long idle periods and many sign-ins into one real rate window.
// The HTTP-only profile separately exercises the unmodified default limiter.
if (browserEnabled)
    fixtureArguments.AddRange(["--AccountRateLimit:PermitLimit", browserPermitLimit.ToString()]);
using var host = MyWHMS.Program.CreateHostBuilder([.. fixtureArguments])
    .ConfigureWebHost(web => web.ConfigureServices(services =>
        services.PostConfigure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme,
            options => options.TimeProvider = clock)))
    .Build();
var policy = host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
    .Get(CookieAuthenticationDefaults.AuthenticationScheme);
Require(policy.ExpireTimeSpan == TimeSpan.FromMinutes(30) && policy.SlidingExpiration, "default ticket policy");
Console.WriteLine(browserEnabled ? $"Rate-limit profile: Chrome fixture, {browserPermitLimit} requests per window." : "Rate-limit profile: runtime default.");
await host.StartAsync();
try
{
    int account = (int)(await seed.ExecuteScalarAsync())!;
    using var session = new HttpClient(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseProxy = false, UseCookies = false
    }) { BaseAddress = address, Timeout = TimeSpan.FromSeconds(20) };
    var cookies = new Dictionary<string, string>();
    using var oracle = new SqlCommand("SELECT COUNT(*) FROM dbo.UnitMeasure WHERE Name = @name;", sql);
    oracle.Parameters.AddWithValue("@name", fixtureUnit);
    async Task<int> UnitCount() => (int)(await oracle.ExecuteScalarAsync())!;
    var mutation = new { Entity = new { Name = fixtureUnit } };

    await Send("anonymous login view", HttpMethod.Get, login, expected: 200);
    if (!baseline)
    {
        await Send("anonymous bootstrap", HttpMethod.Get, bootstrap, expected: 401, error: "NotLoggedIn");
        await Send("unsupported mobile version", HttpMethod.Get, "/Services/Mobile/V2/Bootstrap", expected: 404);
    }
    await Send("anonymous service with anonymous CSRF", HttpMethod.Post, list, new { },
        baseline ? 400 : 401, "NotLoggedIn");
    await SignIn();
    Require(!await Send("valid service before renewal threshold", HttpMethod.Post, list, new { }, 200),
        "active request before renewal threshold did not issue a replacement cookie");
    int before = await UnitCount();
    await Send("valid session invalid CSRF", HttpMethod.Post, create, mutation, 400,
        baseline ? null : "AntiforgeryRejected", csrf: "invalid");
    await Send("valid session missing CSRF", HttpMethod.Post, create, mutation, 400,
        baseline ? null : "AntiforgeryRejected", csrf: "");
    Require(await UnitCount() == before, "SQL unchanged after antiforgery rejection");

    if (!baseline)
    {
        await Send("wrong account on authenticated POST", HttpMethod.Post, create, mutation, 409,
            "AccountChanged", expectedAccount: (account + 1).ToString());
        Require(await UnitCount() == before, "SQL unchanged after account mismatch");
    }

    clock.Advance(TimeSpan.FromMinutes(16));
    if (!baseline)
    {
        cookies.Remove("CSRF-TOKEN");
        Require(!await Send("passive bootstrap after renewal threshold", HttpMethod.Get, bootstrap,
            inspect: result =>
            {
                Require(result.GetProperty("SchemaVersion").GetInt32() == 1 &&
                    result.GetProperty("ApiContractVersion").GetString() == "mobile-v1", "bootstrap version and casing");
                Require(result.GetProperty("UserId").GetString() == account.ToString() &&
                    result.GetProperty("Username").GetString() == "admin" &&
                    result.GetProperty("DisplayName").ValueKind == JsonValueKind.String, "bootstrap identity");
                var issued = result.GetProperty("IssuedUtc").GetDateTimeOffset();
                var expires = result.GetProperty("ExpiresUtc").GetDateTimeOffset();
                Require(expires - issued == TimeSpan.FromMinutes(30) &&
                    Math.Abs((clock.GetUtcNow() - issued - TimeSpan.FromMinutes(16)).TotalSeconds) < 5,
                    "bootstrap exposes the original ticket timestamps");
            }), "bootstrap issued no replacement authentication cookie");
        Require(cookies.ContainsKey("CSRF-TOKEN"), "bootstrap issued the authenticated CSRF cookie");
        await Send("bootstrap rejects a different expected account", HttpMethod.Get, bootstrap,
            expected: 409, error: "AccountChanged", expectedAccount: (account + 1).ToString());
        Require(!await Send("passive check after renewal threshold", HttpMethod.Get, status, expected: 200),
            "passive status did not issue an authentication cookie");
        Require(!await Send("passive context refresh after renewal threshold", HttpMethod.Get,
            status + "?refreshToken=true&refreshAuthorization=true", expectedAccount: account.ToString(),
            inspect: result => Require(result.GetProperty("UserData").GetProperty("UserId").GetInt32() == account,
                "fresh Serenity definition belongs to the same stable account")),
            "passive authorization refresh did not issue an authentication cookie");
        await Send("warehouse choices require the matching account", HttpMethod.Get,
            status + "?refreshWarehouseScope=true", expectedAccount: (account + 1).ToString(),
            inspect: result => Require(!result.TryGetProperty("Warehouses", out var choices) ||
                choices.ValueKind == JsonValueKind.Null, "another account did not receive warehouse choices"));
    }
    Require(await Send("active service after renewal threshold", HttpMethod.Post, list, new { }, 200),
        "genuine activity issued a renewed authentication cookie");

    clock.Advance(TimeSpan.FromMinutes(16));
    if (!baseline)
        Require(!await Send("passive check of renewed ticket", HttpMethod.Get, status, expected: 200),
            "passive status did not renew the renewed ticket");
    clock.Advance(TimeSpan.FromMinutes(15));
    Require(cookies.ContainsKey(".AspNetAuth"), "expired ticket still present in HTTP cookie jar");
    if (!baseline)
        await Send("expired bootstrap", HttpMethod.Get, bootstrap, expected: 401, error: "NotLoggedIn");
    await Send("expired ticket with stale CSRF", HttpMethod.Post, create, mutation, baseline ? 400 : 401,
        baseline ? null : "NotLoggedIn");
    Require(await UnitCount() == before, "SQL unchanged after expired mutation");
    cookies[".AspNetAuth"] = "invalid-fixture-ticket";
    await Send("invalid authentication context with stale CSRF", HttpMethod.Post, create, mutation,
        baseline ? 400 : 401, baseline ? null : "NotLoggedIn");
    Require(await UnitCount() == before, "SQL unchanged after invalid authentication context");
    if (baseline)
    {
        await Send("expired ticket page navigation", HttpMethod.Get, "/", expected: 302);
        await Send("missing session-status capability", HttpMethod.Get, status, expected: 404);
        return;
    }

    await Send("renew anonymous antiforgery context", HttpMethod.Get, status + "?refreshToken=true", expected: 200);
    await Send("wrong password", HttpMethod.Post, login, new { Username = "admin", Password = "invalid" },
        400, "AuthenticationError", expectedAccount: account.ToString());
    Require(!await Send("valid password for wrong tab account", HttpMethod.Post, login,
        new { Username = "admin", Password = password }, 400, "AccountChanged", expectedAccount: (account + 1).ToString()),
        "credential check for another account issued no authentication cookie");
    Require(await Send("same-account re-authentication", HttpMethod.Post, login,
        new { Username = "admin", Password = password }, 200, expectedAccount: account.ToString()), "reauthentication issued a new ticket");
    await Send("renew authenticated antiforgery context", HttpMethod.Get, status + "?refreshToken=true", expected: 200);
    await Send("explicit save with refreshed authenticated CSRF", HttpMethod.Post, create, mutation, 200,
        expectedAccount: account.ToString());
    Require(await UnitCount() == before + 1, "SQL contains one explicitly saved unit");
    if (browserEnabled)
    {
        int grantId = 0;
        await Send("grant fixture administrator warehouse scope", HttpMethod.Post,
            "/Services/WarehouseSecurity/UserWarehouseGrant/Create",
            new { Entity = new { UserId = account, AllWarehouses = true } },
            inspect: payload => grantId = payload.GetProperty("EntityId").GetInt32());
        string viewerPassword = Guid.NewGuid().ToString("N");
        string? viewerSalt = null;
        string viewerHash = UserHelper.GenerateHash(viewerPassword, ref viewerSalt);
        using var viewer = new SqlCommand("""
            INSERT dbo.Users (Username, DisplayName, Email, NormalizedUsername, NormalizedEmail,
                Source, PasswordHash, PasswordSalt, InsertDate, InsertUserId, IsActive)
            OUTPUT inserted.UserId
            VALUES (N'sessionviewer', N'Session Viewer', N'sessionviewer@example.test', N'SESSIONVIEWER',
                N'SESSIONVIEWER@EXAMPLE.TEST', N'site', @hash, @salt, SYSUTCDATETIME(), @admin, 1);
            """, sql);
        viewer.Parameters.AddWithValue("@hash", viewerHash);
        viewer.Parameters.AddWithValue("@salt", viewerSalt);
        viewer.Parameters.AddWithValue("@admin", account);
        int viewerId = (int)(await viewer.ExecuteScalarAsync())!;
        await Send("grant viewer master-data read", HttpMethod.Post, "/Services/Administration/UserPermission/Update",
            new { UserID = viewerId, Permissions = new[] { "MasterData:Read", "Warehouse:View", "Warehouse:Create", "Warehouse:Update" }
                .Select(key => new { PermissionKey = key, Granted = true }).ToArray() });
        var viewerGrants = new List<int>();
        await GrantViewerWarehouse(null);
        async Task GrantViewerWarehouse(int? warehouseId) => await Send("grant fixture viewer warehouse scope",
            HttpMethod.Post, "/Services/WarehouseSecurity/UserWarehouseGrant/Create",
            new { Entity = new { UserId = viewerId, WarehouseId = warehouseId, AllWarehouses = warehouseId is null } },
            inspect: payload => viewerGrants.Add(payload.GetProperty("EntityId").GetInt32()));
        var start = new ProcessStartInfo("node")
        {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true
        };
        start.ArgumentList.Add(browserScript!);
        using var browser = Process.Start(start)!;
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        try
        {
            await browser.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { address, password, viewerPassword, viewerId }));
            while (await browser.StandardOutput.ReadLineAsync(deadline.Token) is { } command)
            {
                if (command == "advance")
                {
                    clock.Advance(TimeSpan.FromMinutes(31));
                    await browser.StandardInput.WriteLineAsync(clock.GetUtcNow().ToString("O"));
                }
                else if (command == "unit-count")
                {
                    using var snapshot = new SqlCommand("""
                        SELECT COUNT(*) FROM dbo.UnitMeasure
                        WHERE Name IN (N'Session browser draft A', N'Session browser draft B');
                        """, sql);
                    var count = (int)(await snapshot.ExecuteScalarAsync(deadline.Token))!;
                    Console.WriteLine($"SQL Chrome draft snapshot | UnitMeasure | count={count}");
                    await browser.StandardInput.WriteLineAsync(count.ToString());
                }
                else if (command == "ambiguous-save-count")
                {
                    using var snapshot = new SqlCommand("""
                        SELECT COUNT(*) FROM dbo.UnitMeasure WHERE Name = N'Session ambiguous acknowledgement';
                        """, sql);
                    var count = (int)(await snapshot.ExecuteScalarAsync(deadline.Token))!;
                    Console.WriteLine($"SQL Chrome ambiguous save snapshot | UnitMeasure | count={count}");
                    await browser.StandardInput.WriteLineAsync(count.ToString());
                }
                else if (command == "inventory-snapshot")
                {
                    using var snapshot = new SqlCommand("""
                        SELECT
                            (SELECT COUNT(*) FROM dbo.SalesOrder) AS orderCount,
                            (SELECT TOP (1) State FROM dbo.SalesOrder ORDER BY Id) AS orderState,
                            (SELECT TOP (1) Revision FROM dbo.SalesOrder ORDER BY Id) AS orderRevision,
                            (SELECT LineId, CONVERT(varchar(32), Quantity) AS quantity, CONVERT(varchar(32), UnitPrice) AS unitPrice
                                FROM dbo.SalesOrderLine ORDER BY LineId FOR JSON PATH) AS orderLines,
                            (SELECT TOP (1) document.State FROM dbo.SalesDelivery AS delivery
                                JOIN dbo.InventoryDocument AS document ON document.Id = delivery.DocumentId
                                ORDER BY delivery.DocumentId) AS deliveryState,
                            (SELECT TOP (1) document.Revision FROM dbo.SalesDelivery AS delivery
                                JOIN dbo.InventoryDocument AS document ON document.Id = delivery.DocumentId
                                ORDER BY delivery.DocumentId) AS deliveryRevision,
                            (SELECT COUNT(*) FROM dbo.InventoryOperation) AS operationCount,
                            (SELECT COUNT(*) FROM dbo.InventoryLedger) AS ledgerCount,
                            (SELECT TOP (1) CONVERT(varchar(32), OnHandQuantity) FROM dbo.InventoryBalance) AS quantity,
                            (SELECT TOP (1) CONVERT(varchar(32), ReservedQuantity) FROM dbo.InventoryBalance) AS reserved,
                            (SELECT TOP (1) CONVERT(varchar(32), InventoryValue) FROM dbo.InventoryBalance) AS value,
                            (SELECT LineId, CONVERT(varchar(32), RemainingQuantity) AS remaining
                                FROM dbo.InventoryReservation ORDER BY LineId FOR JSON PATH) AS reservationLines,
                            (SELECT TOP (1) CONVERT(varchar(36), receipt.OperationId) FROM dbo.SalesDelivery AS delivery
                                JOIN dbo.InventoryDocument AS document ON document.Id = delivery.DocumentId
                                JOIN dbo.InventoryOperation AS receipt ON receipt.OperationId = document.PostedOperationId
                                ORDER BY delivery.DocumentId) AS deliveryOperation
                        FOR JSON PATH, WITHOUT_ARRAY_WRAPPER;
                        """, sql);
                    string facts = (string)(await snapshot.ExecuteScalarAsync(deadline.Token))!;
                    Console.WriteLine($"SQL Chrome inventory snapshot | {facts}");
                    await browser.StandardInput.WriteLineAsync(facts);
                }
                else if (command == "revoke-warehouse")
                {
                    await SignIn();
                    await Send("revoke administrator warehouse scope through native endpoint", HttpMethod.Post,
                        "/Services/WarehouseSecurity/UserWarehouseGrant/Delete", new { EntityId = grantId });
                    await browser.StandardInput.WriteLineAsync("revoked");
                }
                else if (command.StartsWith("grant-viewer:", StringComparison.Ordinal))
                {
                    var grants = command["grant-viewer:".Length..].Split(',');
                    await SignIn();
                    foreach (var id in viewerGrants)
                        await Send("remove fixture viewer warehouse grant", HttpMethod.Post,
                            "/Services/WarehouseSecurity/UserWarehouseGrant/Delete", new { EntityId = id });
                    viewerGrants.Clear();
                    foreach (var id in grants)
                        await GrantViewerWarehouse(id == "all" ? null : int.Parse(id));
                    await browser.StandardInput.WriteLineAsync("updated");
                }
                else if (command == "return-snapshot")
                {
                    using var snapshot = new SqlCommand("""
                        SELECT
                            (SELECT COUNT(*) FROM dbo.CommercialReturn) AS returnCount,
                            (SELECT COUNT(*) FROM dbo.InventoryOperation) AS operationCount,
                            (SELECT COUNT(*) FROM dbo.InventoryLedger) AS ledgerCount,
                            (SELECT Id, State, Revision FROM dbo.InventoryDocument
                                ORDER BY Id FOR JSON PATH) AS lifecycle,
                            (SELECT WarehouseId, ProductId, OnHandQuantity, ReservedQuantity, InventoryValue
                                FROM dbo.InventoryBalance ORDER BY WarehouseId, ProductId FOR JSON PATH) AS balances,
                            (SELECT OrderId, LineId, OriginalQuantity, RemainingQuantity, ReleasedQuantity
                                FROM dbo.InventoryReservation ORDER BY OrderId, LineId FOR JSON PATH) AS reservations
                        FOR JSON PATH, WITHOUT_ARRAY_WRAPPER;
                        """, sql);
                    var facts = (string)(await snapshot.ExecuteScalarAsync(deadline.Token))!;
                    Console.WriteLine($"SQL Chrome return scope snapshot | {facts}");
                    await browser.StandardInput.WriteLineAsync(facts);
                }
                else if (command == "edit-order")
                {
                    await SignIn();
                    using var current = new SqlCommand("""
                        SELECT CONVERT(varchar(32), Id) AS Id, CONVERT(varchar(32), Revision) AS Revision,
                            WarehouseId, CustomerId, CONVERT(varchar(10), DATEADD(day, -1, OrderDate), 23) AS OrderDate,
                            (SELECT CONVERT(varchar(32), LineId) AS LineId, ProductId, UnitMeasureId,
                                CONVERT(varchar(32), Quantity) AS Quantity, CONVERT(varchar(32), UnitPrice) AS UnitPrice
                                FROM dbo.SalesOrderLine AS line WHERE line.SalesOrderId = orders.Id ORDER BY LineId
                                FOR JSON PATH) AS Lines
                        FROM dbo.SalesOrder AS orders FOR JSON PATH, WITHOUT_ARRAY_WRAPPER;
                        """, sql);
                    using var updated = JsonDocument.Parse((string)(await current.ExecuteScalarAsync(deadline.Token))!);
                    await Send("separate authenticated editor changes the draft revision", HttpMethod.Post,
                        "/Services/Sales/SalesOrder/Update", updated.RootElement);
                    await browser.StandardInput.WriteLineAsync("updated");
                }
                else if (command == "revoke-permission")
                {
                    await SignIn();
                    await Send("revoke viewer permission through native endpoint", HttpMethod.Post,
                        "/Services/Administration/UserPermission/Update",
                        new { UserID = viewerId, Permissions = Array.Empty<object>() });
                    await browser.StandardInput.WriteLineAsync("revoked");
                }
                else if (command == "revoke-viewer-write")
                {
                    await SignIn();
                    await Send("revoke write while keeping view through native endpoint", HttpMethod.Post,
                        "/Services/Administration/UserPermission/Update",
                        new { UserID = viewerId, Permissions = new[] { "MasterData:Read", "Warehouse:View" }
                            .Select(key => new { PermissionKey = key, Granted = true }).ToArray() });
                    await browser.StandardInput.WriteLineAsync("revoked");
                }
                else if (command == "deactivate-viewer")
                {
                    await Send("deactivate viewer through native endpoint", HttpMethod.Post,
                        "/Services/Administration/User/Update", new { EntityId = viewerId, Entity = new { IsActive = 0 } });
                    await browser.StandardInput.WriteLineAsync("deactivated");
                }
                else
                    throw new InvalidOperationException("Unknown browser fixture command.");
            }
            await browser.WaitForExitAsync(deadline.Token);
            Require(browser.ExitCode == 0, "Chrome session journeys");
        }
        finally
        {
            if (!browser.HasExited)
                browser.Kill(entireProcessTree: true);
        }
    }
    await CheckNativeRateLimiter();

    async Task SignIn()
    {
        await Send("native credential form token", HttpMethod.Get, login);
        await Send("native login", HttpMethod.Post, login, new { Username = "admin", Password = password }, 200);
        await Send("authenticated page", HttpMethod.Get, "/", expected: 200);
    }

    async Task CheckNativeRateLimiter()
    {
        await Send("native login token for rate-limit control", HttpMethod.Get, login);
        for (int attempt = 1; attempt <= (browserEnabled ? browserPermitLimit + 1 : 25); attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, login)
            {
                Content = JsonContent.Create(new { Username = "admin", Password = "invalid" })
            };
            request.Headers.Add("Cookie", string.Join("; ", cookies.Select(x => x.Key + "=" + x.Value)));
            request.Headers.Add("X-CSRF-TOKEN", Uri.UnescapeDataString(cookies["CSRF-TOKEN"]));
            request.Headers.Add("X-MyWHMS-Account", account.ToString());
            using var response = await session.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                Console.WriteLine($"{DateTimeOffset.UtcNow:O} native rate limit | POST {login} | 429 | attempts={attempt}");
                Require(true, "modal login route retains native rate limiting");
                return;
            }
            Require(response.StatusCode == HttpStatusCode.BadRequest, "rate-limit control rejects invalid credentials");
        }
        throw new InvalidOperationException("FAIL native login rate limiter did not throttle invalid attempts");
    }

    async Task<bool> Send(string label, HttpMethod method, string path, object? body = null, int expected = 200,
        string? error = null, string? csrf = null, string? expectedAccount = null, Action<JsonElement>? inspect = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (cookies.Count > 0)
            request.Headers.Add("Cookie", string.Join("; ", cookies.Select(x => x.Key + "=" + x.Value)));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: new JsonSerializerOptions());
            if ((csrf ?? cookies.GetValueOrDefault("CSRF-TOKEN")) is { Length: > 0 } token)
                request.Headers.Add("X-CSRF-TOKEN", Uri.UnescapeDataString(token));
        }
        if (expectedAccount is not null)
            request.Headers.Add("X-MyWHMS-Account", expectedAccount);
        using var response = await session.SendAsync(request);
        var media = response.Content.Headers.ContentType?.MediaType;
        if (path == bootstrap)
        {
            Require(response.Headers.CacheControl?.NoStore == true && media == "application/json",
                "bootstrap response is uncached JSON");
            if (error is not null)
                Require(response.Headers.GetValues("X-MyWHMS-Session-Error").Single() == error &&
                    (!response.Headers.TryGetValues("Set-Cookie", out var rejectedCookies) ||
                        !rejectedCookies.Any(cookie => cookie.StartsWith("CSRF-TOKEN=", StringComparison.Ordinal))),
                    "bootstrap rejection has session error metadata and issues no CSRF token");
        }
        string? code = null;
        if (media == "application/json")
        {
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            inspect?.Invoke(json);
            if (path == bootstrap && error is not null)
                Require(!json.TryGetProperty("UserId", out _) && !json.TryGetProperty("Warehouses", out _),
                    "a rejected bootstrap returns no account context");
            if (json.TryGetProperty("Error", out var result) && result.TryGetProperty("Code", out var value))
                code = value.GetString();
        }
        bool issued = false;
        if (response.Headers.TryGetValues("Set-Cookie", out var headers))
        {
            foreach (string setCookie in headers)
            {
                string pair = setCookie.Split(';', 2)[0];
                int delimiter = pair.IndexOf('=');
                string name = pair[..delimiter];
                string value = pair[(delimiter + 1)..];
                if (value.Length == 0)
                    cookies.Remove(name);
                else
                    cookies[name] = value;
                issued |= name == ".AspNetAuth" && value.Length != 0;
            }
        }
        int actual = (int)response.StatusCode;
        Console.WriteLine($"{DateTimeOffset.UtcNow:O} {label} | {method} {path} | {actual} {media ?? "no-content-type"} | {code ?? "no-error-code"} | auth-cookie-issued={issued}");
        Require(actual == expected && code == error, label);
        return issued;
    }
}
finally
{
    await host.StopAsync();
}

static void Require(bool condition, string label)
{
    if (!condition)
        throw new InvalidOperationException($"FAIL {label}");
    Console.WriteLine($"PASS {label}");
}

sealed class FixtureClock : TimeProvider
{
    private long utcTicks = DateTimeOffset.UtcNow.Ticks;
    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref utcTicks), TimeSpan.Zero);
    public void Advance(TimeSpan duration) => Interlocked.Add(ref utcTicks, duration.Ticks);
}
