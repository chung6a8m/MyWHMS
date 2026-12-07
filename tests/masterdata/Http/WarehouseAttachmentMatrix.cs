using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

internal static class WarehouseAttachmentMatrix
{
    private const string Path = "Attachments/WarehouseAttachment";
    private const string Grant = "WarehouseSecurity/UserWarehouseGrant";
    private const string Purchase = "Purchasing/PurchaseOrder";
    private const string Transfer = "Transfers/WarehouseTransfer";
    private const string PurchaseKind = "PurchaseOrder";
    private const string TransferKind = "WarehouseTransfer";
    private const string Date = "2026-12-07";
    private const string MissingFile = "ffffffff-ffff-4fff-8fff-ffffffffffff";
    private const string MissingOwner = "9223372036854775807";
    private const string PngName = "mẫu hàng.png";
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jM2kAAAAASUVORK5CYII=");
    private static readonly byte[] Pdf = CreatePdf();

    internal static async Task<BrowserFixture> Run(Session admin, Session actor, int adminId, int actorId, string database, CancellationToken token)
    {
        var choices = await admin.Post(Path + "/Owners", new { OwnerKind = "PurchaseOrder" });
        Check("record-bound attachment owner selection exposes an authenticated endpoint", choices.Success &&
            choices.Value.TryGetProperty("Owners", out var owners) && owners.ValueKind == JsonValueKind.Array, choices);
        var grants = Require(await admin.Post(Grant + "/List", new { }), "read grants before the warehouse fixture");
        foreach (var row in Items(grants, "Entities").Where(row => row.GetProperty("UserId").GetInt32() == actorId))
            Require(await admin.Post(Grant + "/Delete", new { EntityId = row.GetProperty("Id").GetInt32() }), "clear previous fixture grants");
        if (!Items(grants, "Entities").Any(row => row.GetProperty("UserId").GetInt32() == adminId && row.GetProperty("AllWarehouses").GetBoolean()))
            await AddGrant(adminId, null);

        int visible = await Create("MasterData/Warehouse", new { Name = "05C visible attachment warehouse" });
        int hidden = await Create("MasterData/Warehouse", new { Name = "05C hidden attachment warehouse" });
        int firstGrant = await AddGrant(actorId, visible);
        int unit = await Create("MasterData/UnitMeasure", new { Name = "05C attachment each" });
        int group = await Create("MasterData/ProductGroup", new { Name = "05C attachment products" });
        int product = await Create("MasterData/Product", new { Name = "05C attachment product", BaseUnitMeasureId = unit,
            ProductGroupId = group, UnitPriceText = "1", Physical = true });
        int vendorGroup = await Create("MasterData/VendorGroup", new { Name = "05C vendors" });
        int vendorCategory = await Create("MasterData/VendorCategory", new { Name = "05C vendor categories" });
        int vendor = await Create("MasterData/Vendor", new { Name = "05C vendor", VendorGroupId = vendorGroup, VendorCategoryId = vendorCategory,
            Street = "Fixture Street", City = "Fixture City", State = "Fixture State", ZipCode = "01234", PhoneNumber = "0123456789",
            EmailAddress = "whms-05c@example.test" });
        var purchase = await Order(visible);
        var other = await Order(hidden);
        var transferDoc = Require(await admin.Post(Transfer + "/Create", new
        {
            SourceWarehouseId = visible, DestinationWarehouseId = hidden, DocumentDate = Date,
            Lines = new[] { new { ProductId = product, UnitMeasureId = unit, Quantity = "1" } }
        }), "create transfer owner with two warehouses");
        var transfer = await OwnerOf(Transfer, TransferKind, transferDoc.GetProperty("Id").GetString()!);

        var hiddenFile = Require(await Upload(admin, other, "hidden-route.png", "image/png", Png), "administrator attaches to the other order");
        var transferFile = Require(await Upload(admin, transfer, "transfer-proof.pdf", "application/pdf", Pdf), "administrator attaches to the transfer");
        var hiddenId = hiddenFile.GetProperty("Id").GetString()!;
        var transferId = transferFile.GetProperty("Id").GetString()!;

        await Permissions("Update", "Delete");
        await Deny(actor.Post(Path + "/Owners", new { OwnerKind = PurchaseKind }), "AccessDenied", "owner selection requires View");
        await Deny(actor.Post(Path + "/List", new { purchase.OwnerKind, OwnerId = purchase.Id }), "AccessDenied", "file list requires View");
        await Deny(Upload(actor, purchase, PngName, "image/png", Png), "AccessDenied", "Update alone cannot upload without View");
        await Deny(actor.Post(Path + "/Remove", new { Id = hiddenId }), "AccessDenied", "Delete alone cannot remove without View");

        await Permissions("View");
        var available = await Owners(PurchaseKind, purchase.Number);
        Check("scoped owner search returns only the permitted purchase order", available is [var choice] &&
            choice.GetProperty("Id").GetString() == purchase.Id && choice.GetProperty("Number").GetString() == purchase.Number);
        Check("owner lookup never reveals the hidden order or a one-sided transfer", (await Owners(PurchaseKind, other.Number)).Length == 0 &&
            (await Owners(TransferKind, transfer.Number)).Length == 0);
        await Deny(Upload(actor, purchase, PngName, "image/png", Png), "AccessDenied", "View alone cannot upload");
        await CompareUnavailable("List", new { other.OwnerKind, OwnerId = other.Id }, new { other.OwnerKind, OwnerId = MissingOwner });
        await CompareUnavailable("List", new { transfer.OwnerKind, OwnerId = transfer.Id }, new { transfer.OwnerKind, OwnerId = MissingOwner });
        await MissingDownload(hiddenId);
        await MissingDownload(transferId);

        await Permissions("View", "Update");
        var uploaded = Require(await Upload(actor, purchase, PngName, "image/png", Png), "upload the real one-pixel PNG with a localized name");
        var id = uploaded.GetProperty("Id").GetString()!;
        Check("attachment response exposes an opaque ID, exact display name, type, size and a UTC upload time",
            Guid.TryParse(id, out _) && uploaded.GetProperty("Name").GetString() == PngName && uploaded.GetProperty("MediaType").GetString() == "image/png" &&
            uploaded.GetProperty("Size").GetInt32() == Png.Length && DateTimeOffset.TryParse(uploaded.GetProperty("UploadedUtc").GetString(),
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var utc) && utc.Offset == TimeSpan.Zero);
        await Download(id, Png, "image/png", PngName);
        await Deny(actor.Post(Path + "/Remove", new { Id = id }), "AccessDenied", "View and Update cannot remove without Delete");
        foreach (string unsafeName in new[] { "../escape.png", @"nested\escape.png", "C:escape.png" })
            await Deny(Upload(actor, purchase, unsafeName, "image/png", Png), "InvalidAttachment", "reject path-like client names");
        await Deny(Upload(actor, purchase, "unsafe.svg", "image/svg+xml", Encoding.ASCII.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'/>")),
            "InvalidAttachment", "reject active or unsupported file types");
        await Deny(Upload(actor, purchase, "renamed.pdf", "application/pdf", Png), "InvalidAttachment", "reject signature/extension mismatch despite claimed MIME type");
        await Deny(Upload(actor, purchase, "empty.png", "image/png", []), "InvalidAttachment", "reject empty upload");
        await Deny(Upload(actor, purchase, "incomplete.pdf", "application/pdf", Encoding.ASCII.GetBytes("%PDF-1.4\n<missing trailer>")),
            "InvalidAttachment", "reject truncated PDF ending");
        var oversized = new byte[10 * 1024 * 1024 + 1];
        Png.CopyTo(oversized, 0);
        var tooBig = await Upload(actor, purchase, "oversized.png", "image/png", oversized);
        Check("reject body one byte over the configured 10 MiB file limit", !tooBig.Success &&
            (tooBig.Status == HttpStatusCode.RequestEntityTooLarge || tooBig.ErrorCode == "InvalidAttachment"), tooBig);
        await Deny(Upload(actor, other, "private.png", "image/png", Png), "AttachmentUnavailable", "reject upload onto an out-of-scope order");
        await Deny(Upload(actor, transfer, "not-both.png", "image/png", Png), "AttachmentUnavailable", "reject upload onto a one-sided transfer");
        var received = Require(await actor.Post(Path + "/List", new { purchase.OwnerKind, OwnerId = purchase.Id }), "retrieve the permitted attachment list");
        Check("blocked uploads add no rows and do not change the original file metadata", received.GetProperty("OwnerNumber").GetString() == purchase.Number &&
            Items(received, "Files") is [var file] && file.GetProperty("Id").GetString() == id && file.GetProperty("Name").GetString() == PngName);

        await using var sql = new SqlConnection(database);
        await sql.OpenAsync(token);
        using var persisted = new SqlCommand("""
            SELECT OwnerKind, OwnerId, PurchaseOrderId, Name, MediaType, Size, Content FROM dbo.WarehouseAttachment WHERE Id = @id;
            """, sql);
        persisted.Parameters.AddWithValue("@id", Guid.Parse(id));
        await using (var reader = await persisted.ExecuteReaderAsync(token))
        {
            long owner = long.Parse(purchase.Id, CultureInfo.InvariantCulture);
            Check("independent SQL ties the exact uploaded bytes to the genuine purchase order FK",
                await reader.ReadAsync(token) && reader.GetString(0) == PurchaseKind && reader.GetInt64(1) == owner && reader.GetInt64(2) == owner &&
                reader.GetString(3) == PngName && reader.GetString(4) == "image/png" && reader.GetInt32(5) == Png.Length &&
                reader.GetFieldValue<byte[]>(6).SequenceEqual(Png) && !await reader.ReadAsync(token));
        }

        await Permissions("View", "Update", "Delete");
        int secondGrant = await AddGrant(actorId, hidden);
        Check("adding the second warehouse makes the same transfer owner selectable", (await Owners(TransferKind, transfer.Number)) is [var joined] &&
            joined.GetProperty("Id").GetString() == transfer.Id);
        var permitted = Require(await actor.Post(Path + "/List", new { transfer.OwnerKind, OwnerId = transfer.Id }), "list attachments in both scopes");
        Check("scope in both warehouses reveals the authentic transfer and PDF only", permitted.GetProperty("OwnerNumber").GetString() == transfer.Number &&
            Items(permitted, "Files") is [var listed] && listed.GetProperty("Id").GetString() == transferId);
        await Download(transferId, Pdf, "application/pdf", "transfer-proof.pdf");
        Check("PDF round trip exercises an attachment larger than 8 KiB", Pdf.Length > 8 * 1024);
        Require(await admin.Post(Grant + "/Delete", new { EntityId = secondGrant }), "revoke second scope during the existing actor session");
        Check("same-session revocation removes the transfer from source selection", (await Owners(TransferKind, transfer.Number)).Length == 0);
        await CompareUnavailable("List", new { transfer.OwnerKind, OwnerId = transfer.Id }, new { transfer.OwnerKind, OwnerId = MissingOwner });
        await CompareUnavailable("Remove", new { Id = transferId }, new { Id = MissingFile });
        await MissingDownload(transferId);
        await Deny(Upload(actor, transfer, "revoked.png", "image/png", Png), "AttachmentUnavailable", "live scope revocation denies subsequent upload");
        Require(await admin.Post(Path + "/Remove", new { Id = transferId }), "authorized administrator confirms the denied delete did not alter the file");

        await Permissions("Update", "Delete");
        using (var noView = await actor.Get(DownloadPath(id)))
            Check("Download requires View even when the active account has the owner warehouse grant", !noView.IsSuccessStatusCode);
        await Permissions("View", "Update", "Delete");
        Require(await actor.Post(Path + "/Remove", new { Id = id }), "remove permitted attachment with Delete");
        await MissingDownload(id);
        Check("removed attachment has no row or bytes in its persisted record", await persisted.ExecuteScalarAsync(token) is null);
        Require(await admin.Post(Grant + "/Delete", new { EntityId = firstGrant }), "revoke the final scope on the same identity");
        Check("warehouse capability without a grant cannot enumerate any owner", (await Owners(PurchaseKind, purchase.Number)).Length == 0);
        await AddGrant(actorId, visible);
        return new(purchase.OwnerKind, purchase.Id, purchase.Number, hiddenId, Convert.ToBase64String(Png));

        Task<int> AddGrant(int userId, int? warehouseId) => Create(Grant, new { UserId = userId, WarehouseId = warehouseId, AllWarehouses = warehouseId is null });
        async Task<int> Create(string route, object entity) => Require(await admin.Post(route + "/Create", new { Entity = entity }),
            "create " + route).GetProperty("EntityId").GetInt32();
        async Task Permissions(params string[] entries) => Require(await admin.Post("Administration/UserPermission/Update", new
        {
            UserId = actorId, Permissions = entries.Select(permission => new { PermissionKey = "Warehouse:" + permission, Granted = true }).ToArray()
        }), "replace native warehouse permissions in the same actor session");
        async Task<Owner> Order(int location)
        {
            var order = Require(await admin.Post(Purchase + "/Create", new
            {
                WarehouseId = location, VendorId = vendor, OrderDate = Date,
                Lines = new[] { new { LineId = "1", ProductId = product, UnitMeasureId = unit, Quantity = "1", UnitPrice = "1" } }
            }), "create purchase order owner");
            return await OwnerOf(Purchase, PurchaseKind, order.GetProperty("Id").GetString()!);
        }
        async Task<Owner> OwnerOf(string route, string kind, string ownerId)
        {
            var detail = Require(await admin.Post(route + "/Retrieve", new { Id = ownerId }), "read real owning record");
            return new(kind, ownerId, detail.GetProperty("Entity").GetProperty("Number").GetString()!);
        }
        async Task<JsonElement[]> Owners(string kind, string number) => Items(Require(await actor.Post(Path + "/Owners", new
        { OwnerKind = kind, ContainsText = number, Take = 5 }), "look up scoped attachment owners"), "Owners");
        async Task<Reply> Upload(Session session, Owner target, string name, string media, byte[] bytes)
        {
            using var form = new MultipartFormDataContent();
            using var filePart = new ByteArrayContent(bytes);
            filePart.Headers.ContentType = new MediaTypeHeaderValue(media);
            form.Add(new StringContent(target.OwnerKind), "OwnerKind");
            form.Add(new StringContent(target.Id), "OwnerId");
            form.Add(filePart, "File", name);
            using var response = await session.PostForm(Path + "/Upload", form);
            var body = response.Content.Headers.ContentType?.MediaType == "application/json" ?
                await response.Content.ReadFromJsonAsync<JsonElement>(token) : default;
            return new(response.StatusCode, body);
        }
        async Task Download(string fileId, byte[] expected, string type, string fileName)
        {
            using var response = await actor.Get(DownloadPath(fileId));
            var disposition = response.Content.Headers.ContentDisposition;
            string? name = disposition?.FileNameStar ?? disposition?.FileName?.Trim('"');
            Check("authenticated download forces attachment disposition, original filename, safe type and no-store",
                response.IsSuccessStatusCode && disposition?.DispositionType == "attachment" && name == fileName &&
                response.Content.Headers.ContentType?.MediaType == type && response.Headers.CacheControl?.NoStore == true &&
                response.Headers.TryGetValues("X-Content-Type-Options", out var options) && options.Contains("nosniff"));
            Check("download bytes match the file uploaded through HTTP", (await response.Content.ReadAsByteArrayAsync(token)).SequenceEqual(expected));
        }
        async Task MissingDownload(string inaccessible)
        {
            using var hiddenResponse = await actor.Get(DownloadPath(inaccessible));
            using var missingResponse = await actor.Get(DownloadPath(MissingFile));
            Check("direct inaccessible download is indistinguishable from an unknown ID and emits no attachment",
                hiddenResponse.StatusCode == HttpStatusCode.NotFound && missingResponse.StatusCode == hiddenResponse.StatusCode &&
                hiddenResponse.Content.Headers.ContentDisposition is null && missingResponse.Content.Headers.ContentDisposition is null &&
                (await hiddenResponse.Content.ReadAsStringAsync(token)) == (await missingResponse.Content.ReadAsStringAsync(token)));
        }
        async Task CompareUnavailable(string action, object hiddenRequest, object missingRequest)
        {
            var inaccessible = await actor.Post(Path + "/" + action, hiddenRequest);
            var missing = await actor.Post(Path + "/" + action, missingRequest);
            Check(action + " conceals an out-of-scope owner/file with the exact unknown-record error", inaccessible.ErrorCode == "AttachmentUnavailable" &&
                missing.ErrorCode == inaccessible.ErrorCode && missing.Status == inaccessible.Status &&
                inaccessible.Value.GetProperty("Error").GetRawText() == missing.Value.GetProperty("Error").GetRawText(), inaccessible);
        }
    }

    private static string DownloadPath(string id) => $"/Services/{Path}/Download?id={Uri.EscapeDataString(id)}";

    private static byte[] CreatePdf()
    {
        using var output = new MemoryStream();
        void Write(string text) => output.Write(Encoding.ASCII.GetBytes(text));
        var offsets = new List<long>();
        void WriteObject(string content)
        {
            offsets.Add(output.Position);
            Write(FormattableString.Invariant($"{offsets.Count} 0 obj\n{content}\nendobj\n"));
        }
        Write("%PDF-1.4\n");
        WriteObject("<< /Type /Catalog /Pages 2 0 R >>");
        WriteObject("<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        WriteObject("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << >> /Contents 4 0 R >>");
        var contents = string.Concat(Enumerable.Repeat("% 05C PDF round-trip padding before the page drawing commands\n", 165)) + "q\nQ\n";
        WriteObject(FormattableString.Invariant($"<< /Length {contents.Length} >>\nstream\n{contents}endstream"));
        long xref = output.Position;
        Write(FormattableString.Invariant($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n"));
        foreach (long offset in offsets)
            Write(FormattableString.Invariant($"{offset:0000000000} 00000 n \n"));
        Write(FormattableString.Invariant($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n"));
        return output.ToArray();
    }

    private static async Task Deny(Task<Reply> request, string code, string assertion)
    {
        var result = await request;
        Check(assertion, result.ErrorCode == code, result);
    }

    private static JsonElement[] Items(JsonElement value, string property) => value.GetProperty(property).EnumerateArray().ToArray();

    private static JsonElement Require(Reply reply, string action)
    {
        Check(action, reply.Success, reply);
        return reply.Value;
    }

    private static void Check(string label, bool passed, Reply? reply = null)
    {
        if (!passed)
            throw new FixtureFailure($"FAIL 05C-FILE-01 {label}{(reply is null ? "" : $" (HTTP {(int)reply.Status}, code {reply.SafeErrorCode})")}");
        Console.WriteLine("PASS 05C-FILE-01 " + label);
    }

    internal sealed record BrowserFixture(string OwnerKind, string OwnerId, string OwnerNumber, string HiddenFileId, string Image);
    private sealed record Owner(string OwnerKind, string Id, string Number);
}
