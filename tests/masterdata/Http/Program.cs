using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using MyWHMS.Administration;

#if PDF_ADMISSION_FIXTURE
if (PdfAdmissionFixture.TryRun(args) is int workerExit)
    return workerExit;
#endif

const string loginPath = "/Account/Login";
const string product = "MasterData/Product";
const string warehouse = "MasterData/Warehouse";
const string conversion = "MasterData/ProductUnitConversion";
const string company = "Settings/CompanySettings";
const string tax = "Settings/Tax";
const string sequence = "Settings/NumberSequence";
const string price = "9999999999999.123456";
bool warehouseSecurity = Environment.GetEnvironmentVariable("MYWHMS_WAREHOUSE_SECURITY") == "1";
bool completeParity = Environment.GetEnvironmentVariable("MYWHMS_PARITY_COMPLETION") == "1";

var configured = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("MYWHMS_MASTERDATA_SQL") ?? "");
if (!Regex.IsMatch(configured.DataSource, @"\A\(localdb\)\\MyWhms01B_[0-9a-f]{32}\z") ||
    configured.InitialCatalog != "MasterDataFresh" || !configured.IntegratedSecurity ||
    !string.IsNullOrEmpty(configured.UserID) || !string.IsNullOrEmpty(configured.Password))
{
    Console.Error.WriteLine("Supply the acceptance runner's disposable LocalDB connection.");
    return 1;
}
using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(ExactDecimalBrowser.Enabled ? (completeParity ? 12 : 6) : 3));
var token = deadline.Token;

try
{
    string password = Guid.NewGuid().ToString("N");
    string viewerPassword = Guid.NewGuid().ToString("N");
    string? salt = null;
    string? viewerSalt = null;
    string hash = UserHelper.GenerateHash(password, ref salt);
    string viewerHash = UserHelper.GenerateHash(viewerPassword, ref viewerSalt);
    int adminId;
    int viewerId;
    await using (var sql = new SqlConnection(configured.ConnectionString))
    {
        await sql.OpenAsync(token);
        using var command = new SqlCommand("""
            UPDATE dbo.Users SET PasswordHash = @hash, PasswordSalt = @salt
            OUTPUT inserted.UserId WHERE Username = N'admin';
            """, sql);
        command.Parameters.AddWithValue("@hash", hash);
        command.Parameters.AddWithValue("@salt", salt);
        adminId = (int?)await command.ExecuteScalarAsync(token) ?? 0;
        Check("disposable administrator initialized", adminId > 0);

        using var viewerCommand = new SqlCommand("""
            INSERT INTO dbo.Users (Username, DisplayName, Email, NormalizedUsername, NormalizedEmail,
                Source, PasswordHash, PasswordSalt, InsertDate, InsertUserId, IsActive)
            OUTPUT inserted.UserId
            SELECT N'masterdataviewer', N'Master data viewer', N'viewer@example.test', N'MASTERDATAVIEWER', N'VIEWER@EXAMPLE.TEST',
                N'site', @hash, @salt, SYSUTCDATETIME(), UserId, 1
            FROM dbo.Users WHERE Username = N'admin';
            """, sql);
        viewerCommand.Parameters.AddWithValue("@hash", viewerHash);
        viewerCommand.Parameters.AddWithValue("@salt", viewerSalt);
        viewerId = (int?)await viewerCommand.ExecuteScalarAsync(token) ?? 0;
        Check("unprivileged fixture user initialized", viewerId > 0 && viewerId != adminId);
    }

    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    var address = new Uri($"http://127.0.0.1:{port}");
    using var app = StartApp(configured.ConnectionString, address);
    try
    {
        using var admin = new Session(address, token);
        await WaitForLogin(app, admin);
        var anonymous = await admin.Post(warehouse + "/List", new { });
        Check("01B-MASTER-01 anonymous Warehouse/List denied", anonymous.ErrorCode == "NotLoggedIn", anonymous);
        await admin.SignIn(loginPath, "admin", password);

        using var viewer = new Session(address, token);
        await viewer.SignIn(loginPath, "masterdataviewer", viewerPassword);
        var deniedMaster = await viewer.Post(warehouse + "/List", new { });
        Check("01B-MASTER-01 logged-in caller without permission denied", deniedMaster.ErrorCode == "AccessDenied", deniedMaster);
        var deniedSettings = await viewer.Post(company + "/Retrieve", new { EntityId = 1 });
        Check("01B-SETTINGS-01 logged-in caller cannot retrieve settings", deniedSettings.ErrorCode == "AccessDenied", deniedSettings);

        if (warehouseSecurity)
            await WarehouseSecurityMatrix.Run(admin, viewer, adminId, viewerId, configured.ConnectionString, address, token);

        int warehouseId = await Create(admin, warehouse, new { Name = "Acceptance Warehouse" });
        await Update(admin, warehouse, warehouseId, new { Description = "Acceptance Warehouse updated" });
        var warehouseEntity = await Retrieve(admin, warehouse, warehouseId);
        Check("01B-MASTER-01 warehouse update persists", warehouseEntity.GetProperty("Description").GetString() == "Acceptance Warehouse updated");
        await AssertListed(admin, warehouse, warehouseId);
        await Delete(admin, warehouse, warehouseId);

        var named = new Dictionary<string, int>();
        foreach (string name in new[] { "UnitMeasure", "ProductGroup", "CustomerGroup", "CustomerCategory", "VendorGroup", "VendorCategory" })
        {
            string path = "MasterData/" + name;
            named[name] = await Create(admin, path, new { Name = "Acceptance " + name });
            await Update(admin, path, named[name], new { Description = "Acceptance updated" });
            Check($"01B-MASTER-01 {name} update persists", (await Retrieve(admin, path, named[name])).GetProperty("Description").GetString() == "Acceptance updated");
            await AssertListed(admin, path, named[name]);
        }
        int caseUnit = await Create(admin, "MasterData/UnitMeasure", new { Name = "Acceptance alternate unit" });
        int productId = await Create(admin, product, new
        {
            Name = "Acceptance Product", BaseUnitMeasureId = named["UnitMeasure"], ProductGroupId = named["ProductGroup"], UnitPriceText = price, Physical = false
        });
        var productEntity = await Retrieve(admin, product, productId);
        if (warehouseSecurity)
            await WarehouseSecurityMatrix.VerifySharedMaster(viewer, productId);
        string originalNumber = productEntity.GetProperty("Number").GetString()!;
        Check("01B-NUMBER-01 first product receives an assigned number", originalNumber.StartsWith("PRD", StringComparison.Ordinal));
        Check("01B-UOM-01 exact product price and explicitly false Physical round-trip",
            productEntity.GetProperty("UnitPriceText").GetString() == price && !productEntity.GetProperty("Physical").GetBoolean());
        await Update(admin, product, productId, new { Name = "Acceptance Product updated" });
        Check("01B-NUMBER-01 updating product preserves its number", (await Retrieve(admin, product, productId)).GetProperty("Number").GetString() == originalNumber);
        await AssertListed(admin, product, productId);

        const string exactFactor = "9999999999.123456789";
        object Conversion(int unit, string factor) => new { Entity = new { ProductId = productId, UnitMeasureId = unit, FactorText = factor } };
        foreach (string invalid in new[] { "0", "1,25", "1.1234567891", "10000000000.000000000" })
        {
            var rejected = await admin.Post(conversion + "/Create", Conversion(caseUnit, invalid));
            Check($"01B-UOM-01 invalid factor rejected ({invalid})", rejected.ErrorCode == "InvalidDecimal", rejected);
        }
        var sameUnit = await admin.Post(conversion + "/Create", Conversion(named["UnitMeasure"], "1.000000000"));
        Check("01B-UOM-01 converting to the product's base unit is rejected", sameUnit.ErrorCode == "BaseUnitConversion", sameUnit);

        int conversionId = await Create(admin, conversion, new { ProductId = productId, UnitMeasureId = caseUnit, FactorText = exactFactor });
        Check("01B-UOM-01 19-digit factor round-trips as invariant JSON text",
            (await Retrieve(admin, conversion, conversionId)).GetProperty("FactorText").GetString() == exactFactor);
        await Update(admin, conversion, conversionId, new { FactorText = "12.345678901" });
        Check("01B-UOM-01 factor update persists", (await Retrieve(admin, conversion, conversionId)).GetProperty("FactorText").GetString() == "12.345678901");
        await AssertListed(admin, conversion, conversionId);
        var blockedBaseChange = await admin.Post(product + "/Update", new { EntityId = productId, Entity = new { BaseUnitMeasureId = caseUnit } });
        Check("01B-UOM-01 an existing conversion blocks product base redefinition", blockedBaseChange.ErrorCode == "BaseUnitChange", blockedBaseChange);
        await Delete(admin, conversion, conversionId);

        var competing = await Task.WhenAll(Enumerable.Range(1, 8).Select(async index =>
        {
            var response = await admin.Post(product + "/Create", new { Entity = new
            {
                Name = $"Acceptance parallel product {index}", BaseUnitMeasureId = named["UnitMeasure"], ProductGroupId = named["ProductGroup"]
            } });
            Check($"01B-NUMBER-01 parallel product save {index}/8 returns success", response.Success, response);
            return response.Value.GetProperty("EntityId").GetInt32();
        }));
        var parallelRows = await Task.WhenAll(competing.Select(id => Retrieve(admin, product, id)));
        var allocated = parallelRows.Select(row => row.GetProperty("Number").GetString()!).ToArray();
        Check("01B-MASTER-01 omitted Physical defaults to true", parallelRows.All(row => row.GetProperty("Physical").GetBoolean()));
        Check("01B-NUMBER-01 eight competing saves issued eight distinct numbers",
            allocated.Distinct(StringComparer.Ordinal).Count() == 8 && !allocated.Contains(originalNumber));
        var readSequence = await admin.Post(sequence + "/List", new { });
        Check("01B-NUMBER-01 read-only sequence list preserves all nine issued ordinals", readSequence.Success &&
            readSequence.Value.GetProperty("Entities").EnumerateArray().Any(row =>
                row.GetProperty("SequenceKey").GetString() == "Product" && row.GetProperty("LastValue").GetInt32() == 9));
        await AssertNoAction(admin, sequence + "/Create");
        await AssertNoAction(admin, sequence + "/Update");
        await AssertNoAction(admin, sequence + "/Delete");
        foreach (int id in competing)
            await Delete(admin, product, id);
        await Delete(admin, "MasterData/UnitMeasure", caseUnit);

        foreach (string kind in new[] { "Customer", "Vendor" })
        {
            string path = "MasterData/" + kind;
            int id = await Create(admin, path, new Dictionary<string, object>
            {
                ["Name"] = "Acceptance " + kind, ["Street"] = "Fixture Street", ["City"] = "Fixture City",
                ["State"] = "Fixture State", ["ZipCode"] = "01234", ["PhoneNumber"] = "0123456789", ["EmailAddress"] = "company@example.test",
                [kind + "GroupId"] = named[kind + "Group"], [kind + "CategoryId"] = named[kind + "Category"]
            });
            await Update(admin, path, id, new { City = "Updated City" });
            var entity = await Retrieve(admin, path, id);
            Check($"01B-MASTER-01 {kind} update persists", entity.GetProperty("City").GetString() == "Updated City");
            Check($"01B-NUMBER-01 {kind} receives its own number prefix", entity.GetProperty("Number").GetString()!
                .StartsWith(kind == "Customer" ? "CST" : "VND", StringComparison.Ordinal));
            await AssertListed(admin, path, id);

            string contacts = path + "Contact";
            int contactId = await Create(admin, contacts, new Dictionary<string, object>
            {
                ["Name"] = "Fixture contact", ["JobTitle"] = "Fixture role", ["PhoneNumber"] = "0123456789",
                ["EmailAddress"] = "contact@example.test", [kind + "Id"] = id
            });
            await Update(admin, contacts, contactId, new { JobTitle = "Updated role" });
            Check($"01B-MASTER-01 {kind} contact update persists", (await Retrieve(admin, contacts, contactId))
                .GetProperty("JobTitle").GetString() == "Updated role");
            await AssertListed(admin, contacts, contactId);
            int unlinked = await Create(admin, contacts, new
            {
                Name = "Unlinked fixture contact", JobTitle = "Fixture role", PhoneNumber = "0123456789", EmailAddress = "unlinked@example.test"
            });
            var matching = await admin.Post(contacts + "/List", new { EqualityFilter = new Dictionary<string, int> { [kind + "Id"] = id } });
            Check($"01B-MASTER-01 {kind} contact equality filter returns only the requested parent",
                matching.Success && matching.Value.GetProperty("Entities").EnumerateArray().Select(row => row.GetProperty("Id").GetInt32())
                    .SequenceEqual(new[] { contactId }), matching);
            await Delete(admin, contacts, unlinked);
            await Delete(admin, contacts, contactId);
            await Delete(admin, path, id);
        }
        int taxId = await Create(admin, tax, new { Name = "Fixture tax", PercentageText = "7.125001" });
        Check("01B-SETTINGS-01 tax rate round-trips at six decimal places", (await Retrieve(admin, tax, taxId))
            .GetProperty("PercentageText").GetString() == "7.125001");
        await Update(admin, tax, taxId, new { PercentageText = "8.123456" });
        Check("01B-SETTINGS-01 tax rate update persists", (await Retrieve(admin, tax, taxId)).GetProperty("PercentageText").GetString() == "8.123456");
        await AssertListed(admin, tax, taxId);
        await Delete(admin, tax, taxId);

        var companyEntity = await Retrieve(admin, company, 1);
        Check("01B-SETTINGS-01 defaults are VND, 0 display decimals and Vietnam time zone",
            companyEntity.GetProperty("BaseCurrency").GetString() == "VND" &&
            companyEntity.GetProperty("DisplayDecimals").GetInt32() == 0 &&
            companyEntity.GetProperty("BusinessTimeZone").GetString() == "Asia/Ho_Chi_Minh");
        await Update(admin, company, 1, new { BaseCurrency = "USD", DisplayDecimals = 3 });
        companyEntity = await Retrieve(admin, company, 1);
        Check("01B-SETTINGS-01 controlled currency and display update persists",
            companyEntity.GetProperty("BaseCurrency").GetString() == "USD" && companyEntity.GetProperty("DisplayDecimals").GetInt32() == 3);
        var companies = await admin.Post(company + "/List", new { });
        Check("01B-SETTINGS-01 exactly one company settings row is visible", companies.Success && companies.Value.GetProperty("Entities").GetArrayLength() == 1);
        var badPrecision = await admin.Post(company + "/Update", new { EntityId = 1, Entity = new { DisplayDecimals = 7 } });
        Check("01B-SETTINGS-01 invalid display precision is rejected", badPrecision.ErrorCode == "DisplayPrecision", badPrecision);
        await AssertNoAction(admin, company + "/Create");
        await AssertNoAction(admin, company + "/Delete");

        foreach (string culture in new[] { "vi-VN", "en-US" })
        {
            await CheckProductPage(admin, culture);
            var listed = await admin.Post(product + "/List", new { IncludeColumns = new[] { "UnitPriceText", "UnitPriceDisplay" } });
            Check("Product prices can be read from the normal list path", listed.Success, listed);
            var priced = listed.Value.GetProperty("Entities").EnumerateArray().Single(row => row.GetProperty("Id").GetInt32() == productId);
            string expected = culture == "vi-VN" ? "9.999.999.999.999,123 USD" : "9,999,999,999,999.123 USD";
            Check($"01B-SETTINGS-01 typed display honors {culture}, currency and precision without changing exact price",
                priced.GetProperty("UnitPriceDisplay").GetString() == expected && priced.GetProperty("UnitPriceText").GetString() == price);
        }
        await Delete(admin, product, productId);
        foreach (var (name, id) in named)
            await Delete(admin, "MasterData/" + name, id);
        await ExactDecimalBrowser.Run(address, password, token);
        if (Environment.GetEnvironmentVariable("MYWHMS_PURCHASING") == "1")
            await PurchaseSecurityMatrix.Run(admin, viewer, adminId, viewerId, configured.ConnectionString, token);
        await ExactDecimalBrowser.Run(address, password, token, "MYWHMS_PURCHASING_BROWSER_SCRIPT", adminId);
        await CommercialBrowserSql.Run(configured.ConnectionString, "purchasing", token);
        if (Environment.GetEnvironmentVariable("MYWHMS_SALES") == "1")
            await SalesSecurityMatrix.Run(admin, viewer, adminId, viewerId, configured.ConnectionString, token);
        await ExactDecimalBrowser.Run(address, password, token, "MYWHMS_SALES_BROWSER_SCRIPT", adminId);
        await CommercialBrowserSql.Run(configured.ConnectionString, "sales", token);
        if (Environment.GetEnvironmentVariable("MYWHMS_TRANSFERS") == "1")
            await TransferSecurityMatrix.Run(admin, viewer, adminId, viewerId);
        await ExactDecimalBrowser.Run(address, password, token, "MYWHMS_TRANSFERS_BROWSER_SCRIPT", adminId);
        if (Environment.GetEnvironmentVariable("MYWHMS_ADJUSTMENTS") == "1")
            await AdjustmentSecurityMatrix.Run(admin, viewer, adminId, viewerId);
        await ExactDecimalBrowser.Run(address, password, token, "MYWHMS_ADJUSTMENTS_BROWSER_SCRIPT", adminId);
        if (Environment.GetEnvironmentVariable("MYWHMS_COUNTS") == "1")
            await StockCountSecurityMatrix.Run(admin, viewer, adminId, viewerId);
        await ExactDecimalBrowser.Run(address, password, token, "MYWHMS_COUNTS_BROWSER_SCRIPT", adminId);
        if (Environment.GetEnvironmentVariable("MYWHMS_RETURNS") == "1")
        {
            var returns = await ReturnSecurityMatrix.Run(admin, viewer, adminId, viewerId);
            await ExactDecimalBrowser.Run(address, password, token, "MYWHMS_RETURNS_BROWSER_SCRIPT", adminId, returns);
        }
        if (Environment.GetEnvironmentVariable("MYWHMS_DOCUMENT_XLSX") == "1")
            await DocumentExcelMatrix.Run(admin, viewer, adminId, configured.ConnectionString, address, token);
        if (Environment.GetEnvironmentVariable("MYWHMS_REPORTS") == "1")
        {
            var reports = await WarehouseReportMatrix.Run(admin, viewer, adminId, viewerId, configured.ConnectionString, token);
            await ExactDecimalBrowser.Run(address, viewerPassword, token, "MYWHMS_REPORTS_BROWSER_SCRIPT", viewerId, reports);
        }
        if (Environment.GetEnvironmentVariable("MYWHMS_ATTACHMENTS") == "1")
        {
            var attachments = await WarehouseAttachmentMatrix.Run(admin, viewer, adminId, viewerId, configured.ConnectionString, token);
            await ExactDecimalBrowser.Run(address, viewerPassword, token, "MYWHMS_ATTACHMENTS_BROWSER_SCRIPT", viewerId, attachments);
#if PDF_ADMISSION_FIXTURE
            await PdfAdmissionFixture.Run(configured.ConnectionString, password, viewerPassword, viewerId, attachments.OwnerId, token);
#endif
        }
        if (Environment.GetEnvironmentVariable("MYWHMS_TODO") == "1")
        {
            var todo = await PersonalTodoMatrix.Run(admin, viewer, adminId, viewerId, configured.ConnectionString, token);
            await ExactDecimalBrowser.Run(address, viewerPassword, token, "MYWHMS_TODO_BROWSER_SCRIPT", viewerId, todo);
        }
        if (completeParity)
        {
            await MasterGridExcelMatrix.Run(admin, viewer, adminId, viewerId, configured.ConnectionString, address, password, token);
            await PersonalProfileMatrix.Run(admin, viewer, adminId, viewerId, configured.ConnectionString, address, viewerPassword, token);
        }
    }
    finally
    {
        if (!app.HasExited)
        {
            app.Kill(entireProcessTree: true);
            await app.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
    }
    return 0;
}
catch (Exception exception)
{
    // Assertions are fixed fixture text. Database and app errors can contain local configuration.
    Console.Error.WriteLine(exception switch
    {
        FixtureFailure failure => failure.Message,
        SqlException sql => $"SQL fixture failed with error {sql.Number}.",
        _ => $"HTTP acceptance fixture failed ({exception.GetType().Name})."
    });
    return 1;
}

static async Task<int> Create(Session session, string path, object entity)
{
    var result = await session.Post(path + "/Create", new { Entity = entity });
    Check($"{path} creates a fixture row", result.Success, result);
    return result.Value.GetProperty("EntityId").GetInt32();
}

static async Task Update(Session session, string path, int id, object entity)
{
    var result = await session.Post(path + "/Update", new { EntityId = id, Entity = entity });
    Check($"{path} updates a fixture row", result.Success, result);
}

static async Task<JsonElement> Retrieve(Session session, string path, int id)
{
    var result = await session.Post(path + "/Retrieve", new { EntityId = id });
    Check($"{path} retrieves a fixture row", result.Success, result);
    return result.Value.GetProperty("Entity");
}

static async Task AssertListed(Session session, string path, int id)
{
    var result = await session.Post(path + "/List", new { });
    Check($"{path} lists the fixture row", result.Success && result.Value.GetProperty("Entities").EnumerateArray()
        .Any(row => row.GetProperty("Id").GetInt32() == id), result);
}

static async Task Delete(Session session, string path, int id)
{
    var result = await session.Post(path + "/Delete", new { EntityId = id });
    Check($"{path} deletes a fixture row", result.Success, result);
    var after = await session.Post(path + "/Retrieve", new { EntityId = id });
    Check($"{path} no longer retrieves the deleted fixture", after.ErrorCode == "EntityNotFound", after);
}

static async Task AssertNoAction(Session session, string path)
{
    var result = await session.Post(path, new { EntityId = 1, Entity = new { } });
    Check($"{path} has no callable mutation", result.Status is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, result);
}

static async Task CheckProductPage(Session session, string culture)
{
    session.SetCulture(culture);
    using var page = await session.Get("/MasterData/Product");
    string html = await page.Content.ReadAsStringAsync();
    Check($"01B-SETTINGS-01 Product page renders in {culture}", page.IsSuccessStatusCode && html.Contains($"<html lang=\"{culture}\"", StringComparison.Ordinal));
    var modulePath = Regex.Match(html, "['\"](/esm/Modules/MasterData/Product/ProductPage\\.js[^'\"]*)['\"]").Groups[1].Value;
    Check("Product page references its generated grid module", modulePath.StartsWith("/esm/", StringComparison.Ordinal));
    using var module = await session.Get(WebUtility.HtmlDecode(modulePath));
    Check("Product grid module serves JavaScript", module.IsSuccessStatusCode &&
        module.Content.Headers.ContentType?.MediaType is "text/javascript" or "application/javascript");

    var localTextPath = Regex.Match(html, $"src=[\"']?([^\"' >]+/LocalText\\.Site\\.{culture}\\.Public[^\"' >]*)").Groups[1].Value;
    Check($"Product page references {culture} text bundle", localTextPath.StartsWith("/DynJS.axd/", StringComparison.Ordinal));
    using var text = await session.Get(WebUtility.HtmlDecode(localTextPath));
    string source = await text.Content.ReadAsStringAsync();
    const string prefix = "a(l);}))(";
    int start = source.IndexOf(prefix, StringComparison.Ordinal);
    int end = source.LastIndexOf(");", StringComparison.Ordinal);
    Check($"{culture} text bundle returns LocalText data", text.IsSuccessStatusCode && start >= 0 && end > start + prefix.Length);
    using var json = JsonDocument.Parse(source[(start + prefix.Length)..end]);
    string? label = json.RootElement.GetProperty("Db").GetProperty("MasterData").GetProperty("Product").GetProperty("Name").GetString();
    Check($"Product name label is localized for {culture}", culture == "en-US" ? label == "Name" : label?.StartsWith("Tên", StringComparison.Ordinal) == true);
}

static Process StartApp(string connection, Uri address)
{
    var start = new ProcessStartInfo(Environment.ProcessPath!)
    {
        UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
    };
    start.Environment.Clear();
    foreach (string name in new[] { "PATH", "TEMP", "TMP", "SYSTEMROOT", "WINDIR", "USERPROFILE", "LOCALAPPDATA", "APPDATA", "DOTNET_ROOT", "DOTNET_ROOT_X64" })
        if (Environment.GetEnvironmentVariable(name) is { } value)
            start.Environment[name] = value;
    foreach (string argument in new[] { "MyWHMS.Web.dll", "--urls", address.ToString() })
        start.ArgumentList.Add(argument);
    start.Environment["Data__Default__ConnectionString"] = connection;
    start.Environment["Data__Default__ProviderName"] = "Microsoft.Data.SqlClient";
    start.Environment["DOTNET_ENVIRONMENT"] = "Production";
    start.Environment["DataProtection__FolderPath"] = "master-data-test-keys";
    start.Environment["Logging__LogLevel__Default"] = "None";
    start.Environment["BackgroundJobs__Enabled"] = "false";
    bool attachmentBudget = Environment.GetEnvironmentVariable("MYWHMS_ATTACHMENTS") == "1";
    if (attachmentBudget)
    {
        start.Environment["WarehouseAttachments__Pdf__Pages"] = "2";
        start.Environment["WarehouseAttachments__Pdf__CrossReferenceEntries"] = "12";
        start.Environment["WarehouseAttachments__Pdf__CrossReferenceSections"] = "2";
        start.Environment["Logging__LogLevel__MyWHMS.Attachments.Endpoints.WarehouseAttachmentEndpoint"] = "Debug";
    }
    var process = Process.Start(start) ?? throw new FixtureFailure("Could not launch the isolated web application.");
    _ = attachmentBudget ? ReadPdfEvidence(process.StandardOutput) : process.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
    _ = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
    return process;
}

static async Task ReadPdfEvidence(StreamReader output)
{
    string? line;
    while ((line = await output.ReadLineAsync()) is not null)
        if (line.TrimStart().StartsWith("PDF validation", StringComparison.Ordinal))
            Console.WriteLine("F24-PDF-BUDGET worker " + line.Trim());
}

static async Task WaitForLogin(Process app, Session session)
{
    for (int attempt = 0; attempt < 100; attempt++)
    {
        if (app.HasExited)
            throw new FixtureFailure($"Isolated web application exited {app.ExitCode} before readiness.");
        try
        {
            using var response = await session.Get("/Account/Login");
            Check("native sign-in page returns HTTP 200", response.StatusCode == HttpStatusCode.OK);
            string html = await response.Content.ReadAsStringAsync();
            Check("01B-SETTINGS-01 Vietnamese is the default request culture", html.Contains("<html lang=\"vi-VN\"", StringComparison.Ordinal));
            return;
        }
        catch (HttpRequestException error) when (error.HttpRequestError == HttpRequestError.ConnectionError)
        {
            await Task.Delay(250);
        }
    }
    throw new FixtureFailure("Isolated web application did not become ready.");
}

static void Check(string name, bool passed, Reply? reply = null)
{
    if (!passed)
        throw new FixtureFailure($"FAIL {name}{(reply is null ? "" : $" (HTTP {(int)reply.Status}, code {reply.SafeErrorCode})")}");
    Console.WriteLine($"PASS {name}");
}

sealed class FixtureFailure(string message) : Exception(message);

sealed record Reply(HttpStatusCode Status, JsonElement Value)
{
    public bool Success => Status == HttpStatusCode.OK && Value.ValueKind == JsonValueKind.Object && !Value.TryGetProperty("Error", out _);
    public string? ErrorCode => Value.ValueKind == JsonValueKind.Object && Value.TryGetProperty("Error", out var error) &&
        error.TryGetProperty("Code", out var code) ? code.GetString() : null;
    public string SafeErrorCode => ErrorCode is { } code && Regex.IsMatch(code, @"\A[A-Za-z0-9_.-]{1,64}\z") ? code : "none";
}

sealed class Session(Uri address, CancellationToken token) : IDisposable
{
    readonly HttpClientHandler handler = new() { AllowAutoRedirect = false, UseProxy = false };
    HttpClient? client;
    string? initialAuthCookie;
    HttpClient Client => client ??= new HttpClient(handler) { BaseAddress = address, Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 4 * 1024 * 1024 };
    string? AuthCookie => handler.CookieContainer.GetCookies(address)[".AspNetAuth"]?.Value;
    public int LoginCalls { get; private set; }
    public bool SameInitialCookie => initialAuthCookie != null && AuthCookie == initialAuthCookie;

    public Task<HttpResponseMessage> Get(string path) => Client.GetAsync(path, token);
    public async Task<HttpResponseMessage> Get(string path, int expectedAccount)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-MyWHMS-Account", expectedAccount.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return await Client.SendAsync(request, token);
    }
    public void SetCulture(string culture) => handler.CookieContainer.Add(address, new Cookie("LanguagePreference", culture, "/"));

    public async Task SignIn(string loginPath, string username, string password)
    {
        LoginCalls++;
        using var page = await Get(loginPath);
        if (!page.IsSuccessStatusCode)
            throw new FixtureFailure("Native sign-in page is unavailable.");
        var result = await PostPath(loginPath, new { Username = username, Password = password });
        if (!result.Success || handler.CookieContainer.GetCookies(address)[".AspNetAuth"] is null)
            throw new FixtureFailure($"Fixture sign-in failed (HTTP {(int)result.Status}, code {result.SafeErrorCode}).");
        initialAuthCookie ??= AuthCookie;
        // A view response refreshes Serenity's antiforgery cookie for the authenticated identity.
        using var authenticated = await Get("/");
        if (!authenticated.IsSuccessStatusCode)
            throw new FixtureFailure($"Authenticated fixture page returned HTTP {(int)authenticated.StatusCode}.");
    }

    public Task<Reply> Post(string path, object body) => PostPath("/Services/" + path, body);

    public Task<HttpResponseMessage> PostResponse(string path, object body) => SendPost("/Services/" + path, body);

    public Task<HttpResponseMessage> PostForm(string path, MultipartFormDataContent content,
        CancellationToken requestCancellation = default) => SendPostContent("/Services/" + path, content, requestCancellation);

    async Task<Reply> PostPath(string path, object body)
    {
        using var response = await SendPost(path, body);
        JsonElement payload = default;
        if (response.Content.Headers.ContentType?.MediaType == "application/json")
            payload = await response.Content.ReadFromJsonAsync<JsonElement>(token);
        return new Reply(response.StatusCode, payload);
    }

    Task<HttpResponseMessage> SendPost(string path, object body) =>
        SendPostContent(path, JsonContent.Create(body, options: new JsonSerializerOptions()));

    async Task<HttpResponseMessage> SendPostContent(string path, HttpContent content, CancellationToken requestCancellation = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        if (handler.CookieContainer.GetCookies(address)["CSRF-TOKEN"]?.Value is not { Length: > 0 } csrf)
            throw new FixtureFailure("Native sign-in did not issue the antiforgery cookie.");
        request.Headers.Add("X-CSRF-TOKEN", Uri.UnescapeDataString(csrf));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token, requestCancellation);
        return await Client.SendAsync(request, cancellation.Token);
    }

    public void Dispose()
    {
        client?.Dispose();
        handler.Dispose();
    }
}
