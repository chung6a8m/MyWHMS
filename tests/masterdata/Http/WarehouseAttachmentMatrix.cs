using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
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
    private const string Receipt = "Purchasing/PurchaseReceipt";
    private const string Sales = "Sales/SalesOrder";
    private const string Delivery = "Sales/SalesDelivery";
    private const string Return = "Returns/CommercialReturn";
    private const string Transfer = "Transfers/WarehouseTransfer";
    private const string Adjustment = "Adjustments/StockAdjustment";
    private const string Count = "StockCounts/StockCount";
    private const string PurchaseKind = "PurchaseOrder";
    private const string TransferKind = "WarehouseTransfer";
    private const string Date = "2026-12-07";
    private const string MissingFile = "ffffffff-ffff-4fff-8fff-ffffffffffff";
    private const string MissingOwner = "9223372036854775807";
    private const string PngName = "mẫu hàng.png";
    private static readonly byte[] Png = AttachmentFileFixtures.Png;
    internal static readonly byte[] Pdf = CreatePdf();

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
        int routeWarehouse = await Create("MasterData/Warehouse", new { Name = "05R second route warehouse" });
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
            SourceWarehouseId = visible, DestinationWarehouseId = routeWarehouse, DocumentDate = Date,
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
        await using var sql = new SqlConnection(database);
        await sql.OpenAsync(token);
        var beforeRejections = await AttachmentFingerprint();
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
        await Deny(Upload(actor, other, "private.pdf", "application/pdf", "%PDF-1.4\n%%EOF\n"u8.ToArray()),
            "AttachmentUnavailable", "scope denial precedes PDF validation for an inaccessible order");
        QualificationCheck("previously denied uploads preserve all attachment metadata and BLOB fingerprints",
            beforeRejections == await AttachmentFingerprint());
        await RejectMalformed("header-only.pdf", "application/pdf", "%PDF-1.4\n%%EOF\n"u8.ToArray());
        await RejectMalformed("invalid-xref.pdf", "application/pdf", Encoding.ASCII.GetBytes(
            Encoding.ASCII.GetString(Pdf).Replace("startxref\n" + PdfStartXref(), "startxref\n0", StringComparison.Ordinal)));
        await RejectMalformed("missing-page-tree.pdf", "application/pdf", CreatePdf(missingPage: true));
        // Small valid PDF structures exercise independently lowered server budgets.
        await RejectMalformed("classic-entry-budget.pdf", "application/pdf", CreatePdf(extraObjects: 9));
        await RejectMalformed("incremental-section-budget.pdf", "application/pdf", CreatePdf(revisions: 3));
        await RejectMalformed("page-tree-budget.pdf", "application/pdf", CreatePdf(pageCount: 3));
        await RejectMalformed("bad-crc.png", "image/png", Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jM2kAAAAASUVORK5CYII="));
        await RejectMalformed("truncated.png", "image/png", [.. Png[..45], .. Png[^12..]]);
        await RejectMalformed("over-pixel-budget.png", "image/png", AttachmentFileFixtures.OversizedPng());
        await RejectMalformed("over-metadata-budget.png", "image/png", AttachmentFileFixtures.OversizedPngMetadata());
        await RejectMalformed("incomplete-animation.png", "image/png", AttachmentFileFixtures.PngWithAnimationMarker());
        await RejectMalformed("markers-only.jpg", "image/jpeg", [255, 216, 255, 224, 0, 6, 74, 70, 73, 70, 255, 217]);
        await RejectMalformed("truncated.jpg", "image/jpeg", [.. AttachmentFileFixtures.Jpeg[..^25], 255, 217]);
        foreach (var test in new[] { "malformed-document", "wrong-root", "malformed-relationships", "wrong-target", "external-document", "embedded", "crc", "expanded" })
            await RejectMalformed(test + ".docx", AttachmentFileFixtures.Word, AttachmentFileFixtures.OfficeFile(workbook: false, test));
        await RejectMalformed("invalid-sheet.xlsx", AttachmentFileFixtures.Excel, AttachmentFileFixtures.OfficeFile(workbook: true, "invalid-sheet"));
        foreach (var test in new[] { "missing-sheet-name", "missing-sheet-id", "empty-sheet-name", "invalid-sheet-name", "invalid-sheet-id",
            "zero-sheet-id", "oversized-sheet-id", "overflow-sheet-id", "duplicate-sheet-id", "duplicate-sheet-name" })
            await RejectMalformed(test + ".xlsx", AttachmentFileFixtures.Excel, AttachmentFileFixtures.OfficeFile(workbook: true, test));
        var workbookBytes = AttachmentFileFixtures.OfficeFile(workbook: true);
        await RejectMalformed("truncated-archive.xlsx", AttachmentFileFixtures.Excel, workbookBytes[..^10]);
        await RejectMalformed("renamed-docx.xlsx", AttachmentFileFixtures.Excel, AttachmentFileFixtures.OfficeFile(workbook: false));
        var received = Require(await actor.Post(Path + "/List", new { purchase.OwnerKind, OwnerId = purchase.Id }), "retrieve the permitted attachment list");
        Check("blocked uploads add no rows and do not change the original file metadata", received.GetProperty("OwnerNumber").GetString() == purchase.Number &&
            Items(received, "Files") is [var file] && file.GetProperty("Id").GetString() == id && file.GetProperty("Name").GetString() == PngName);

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
        await RoundTrip(purchase, "pdf-after-budget-rejection.pdf", "application/pdf", CreatePdf(pageCount: 2, revisions: 2));
        int secondGrant = await AddGrant(actorId, routeWarehouse);
        Check("adding the second warehouse makes the same transfer owner selectable", (await Owners(TransferKind, transfer.Number)) is [var joined] &&
            joined.GetProperty("Id").GetString() == transfer.Id);
        var permitted = Require(await actor.Post(Path + "/List", new { transfer.OwnerKind, OwnerId = transfer.Id }), "list attachments in both scopes");
        Check("scope in both warehouses reveals the authentic transfer and PDF only", permitted.GetProperty("OwnerNumber").GetString() == transfer.Number &&
            Items(permitted, "Files") is [var listed] && listed.GetProperty("Id").GetString() == transferId);
        await Download(transferId, Pdf, "application/pdf", "transfer-proof.pdf");
        Check("PDF round trip exercises an attachment larger than 8 KiB", Pdf.Length > 8 * 1024);

        var receipt = await ReceiptOwner(purchase);
        var (sale, delivery) = await SalesOwners();
        var returnOwner = await NewOwner(Return, "CommercialReturn", new
        {
            Kind = "PurchaseReturn", SourceId = receipt.Id, DocumentDate = Date,
            Lines = new[] { new { SourceLineId = "1", UnitMeasureId = unit, Quantity = "1" } }
        });
        var adjustment = await NewOwner(Adjustment, "StockAdjustment", new
        {
            Kind = 1, DocumentDate = Date, Reason = "05R attachment owner",
            Lines = new[] { new { WarehouseId = visible, ProductId = product, UnitMeasureId = unit, Quantity = "1", BaseUnitCost = "0" },
                new { WarehouseId = routeWarehouse, ProductId = product, UnitMeasureId = unit, Quantity = "2", BaseUnitCost = "0" } }
        });
        var scrap = await NewOwner(Adjustment, "StockAdjustment", new
        {
            Kind = 3, DocumentDate = Date, ScrapWarehouseId = visible,
            Lines = new[] { new { ProductId = product, UnitMeasureId = unit, Quantity = "1" } }
        });
        var count = await NewOwner(Count, "StockCount", new
        {
            WarehouseId = visible, DocumentDate = Date,
            Lines = new[] { new { ProductId = product, UnitMeasureId = unit, CountedQuantity = "0" } }
        });
        await RoundTrip(purchase, "order.png", "image/png", Png);
        await RoundTrip(receipt, "receipt.jpg", "image/jpeg", AttachmentFileFixtures.Jpeg);
        await RoundTrip(sale, "sale.docx", AttachmentFileFixtures.Word, AttachmentFileFixtures.OfficeFile(workbook: false));
        await RoundTrip(delivery, "delivery.xlsx", AttachmentFileFixtures.Excel, workbookBytes);
        await RoundTrip(delivery, "distinct-sheets.xlsx", AttachmentFileFixtures.Excel,
            AttachmentFileFixtures.OfficeFile(workbook: true, "distinct-sheets"));
        await RoundTrip(returnOwner, "return.pdf", "application/pdf", CreatePdf(xrefStream: true));
        await RoundTrip(transfer, "two-warehouse-transfer.jpeg", "image/jpeg", AttachmentFileFixtures.Jpeg);
        await RoundTrip(adjustment, "two-warehouse-adjustment.png", "image/png", Png);
        await RoundTrip(scrap, "scrap.png", "image/png", Png);
        await RoundTrip(count, "count.png", "image/png", Png);

        Require(await admin.Post(Grant + "/Delete", new { EntityId = secondGrant }), "revoke second scope during the existing actor session");
        Check("same-session revocation removes the transfer from source selection", (await Owners(TransferKind, transfer.Number)).Length == 0);
        await CompareUnavailable("List", new { transfer.OwnerKind, OwnerId = transfer.Id }, new { transfer.OwnerKind, OwnerId = MissingOwner });
        await CompareUnavailable("Remove", new { Id = transferId }, new { Id = MissingFile });
        await MissingDownload(transferId);
        await Deny(Upload(actor, transfer, "revoked.png", "image/png", Png), "AttachmentUnavailable", "live scope revocation denies subsequent upload");
        await Deny(Upload(actor, adjustment, "revoked-adjustment.png", "image/png", Png), "AttachmentUnavailable",
            "live scope revocation denies a multi-warehouse adjustment upload");
        await CompareUnavailable("List", new { adjustment.OwnerKind, OwnerId = adjustment.Id }, new { adjustment.OwnerKind, OwnerId = MissingOwner });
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
        await AddGrant(actorId, routeWarehouse);
        await Permissions("View", "Update", "Delete", "MasterData:Read");
        return new(purchase.OwnerKind, purchase.Id, purchase.Number, hiddenId, Convert.ToBase64String(Png),
            [Dialog(Purchase, purchase), Dialog(Receipt, receipt), Dialog(Sales, sale), Dialog(Delivery, delivery),
                Dialog(Return, returnOwner), Dialog(Transfer, transfer), Dialog(Adjustment, adjustment),
                Dialog(Adjustment, scrap), Dialog(Count, count)]);

        static BrowserOwner Dialog(string route, Owner owner) => new(route, owner.OwnerKind, owner.Id, owner.Number);
        Task<int> AddGrant(int userId, int? warehouseId) => Create(Grant, new { UserId = userId, WarehouseId = warehouseId, AllWarehouses = warehouseId is null });
        async Task<int> Create(string route, object entity) => Require(await admin.Post(route + "/Create", new { Entity = entity }),
            "create " + route).GetProperty("EntityId").GetInt32();
        async Task Permissions(params string[] entries) => Require(await admin.Post("Administration/UserPermission/Update", new
        {
            UserId = actorId, Permissions = entries.Select(permission => new
            { PermissionKey = permission.Contains(':') ? permission : "Warehouse:" + permission, Granted = true }).ToArray()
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
            var header = kind == "CommercialReturn" ? detail : detail.GetProperty("Entity");
            return new(kind, ownerId, header.GetProperty("Number").GetString()!);
        }
        async Task<Owner> NewOwner(string route, string kind, object request) =>
            await OwnerOf(route, kind, Require(await admin.Post(route + "/Create", request), "create " + kind + " attachment owner")
                .GetProperty("Id").GetString()!);
        async Task<(string Id, string Revision)> Confirm(string route, string documentId, string revision)
        {
            var response = Require(await admin.Post(route + "/Confirm", new { Id = documentId, Revision = revision }), "confirm " + route);
            return (documentId, response.GetProperty("Revision").GetString()!);
        }
        async Task<Owner> ReceiptOwner(Owner order)
        {
            var entity = Require(await admin.Post(Purchase + "/Retrieve", new { order.Id }), "read attachment order revision")
                .GetProperty("Entity");
            await Confirm(Purchase, order.Id, entity.GetProperty("Revision").GetString()!);
            var draft = Require(await admin.Post(Receipt + "/Create", new
            {
                PurchaseOrderId = order.Id, DocumentDate = Date,
                Lines = new[] { new { LineId = "1", PurchaseOrderLineId = "1", UnitMeasureId = unit, Quantity = "1" } }
            }), "create linked receipt attachment owner");
            var (receiptId, revision) = await Confirm(Receipt, draft.GetProperty("Id").GetString()!, draft.GetProperty("Revision").GetString()!);
            Require(await admin.Post(Receipt + "/Post", new { Id = receiptId, Revision = revision, OperationId = Guid.NewGuid() }),
                "post receipt to establish a commercial return source");
            return await OwnerOf(Receipt, "PurchaseReceipt", receiptId);
        }
        async Task<(Owner, Owner)> SalesOwners()
        {
            int customerGroup = await Create("MasterData/CustomerGroup", new { Name = "05R attachment customers" });
            int customerCategory = await Create("MasterData/CustomerCategory", new { Name = "05R attachment customer categories" });
            int customer = await Create("MasterData/Customer", new
            {
                Name = "05R attachment customer", CustomerGroupId = customerGroup, CustomerCategoryId = customerCategory,
                Street = "Fixture street", City = "Fixture City", State = "Fixture State", ZipCode = "01234",
                PhoneNumber = "0123456789", EmailAddress = "whms-05r@example.test"
            });
            var order = Require(await admin.Post(Sales + "/Create", new
            {
                WarehouseId = visible, CustomerId = customer, OrderDate = Date,
                Lines = new[] { new { LineId = "1", ProductId = product, UnitMeasureId = unit, Quantity = "1", UnitPrice = "1" } }
            }), "create sales order attachment owner");
            var (orderId, _) = await Confirm(Sales, order.GetProperty("Id").GetString()!, order.GetProperty("Revision").GetString()!);
            var shipment = await NewOwner(Delivery, "SalesDelivery", new
            {
                SalesOrderId = orderId, DocumentDate = Date,
                Lines = new[] { new { LineId = "1", SalesOrderLineId = "1", UnitMeasureId = unit, Quantity = "1" } }
            });
            return (await OwnerOf(Sales, "SalesOrder", orderId), shipment);
        }
        async Task RejectMalformed(string name, string media, byte[] bytes)
        {
            var original = await AttachmentFingerprint();
            var start = System.Diagnostics.Stopwatch.StartNew();
            var response = await Upload(actor, purchase, name, media, bytes);
            start.Stop();
            QualificationCheck("reject " + name + " as InvalidAttachment", response.ErrorCode == "InvalidAttachment", response);
            QualificationCheck(name + " creates no durable metadata or BLOB", original == await AttachmentFingerprint());
            if (name.EndsWith("-budget.pdf", StringComparison.Ordinal))
                Console.WriteLine($"F24-PDF-BUDGET {name} rejected in {start.ElapsedMilliseconds} ms with {bytes.Length} input bytes.");
        }
        async Task<string> AttachmentFingerprint()
        {
            using var command = new SqlCommand("""
                SELECT (
                    SELECT Id, OwnerKind, OwnerId, Name, MediaType, Size, UploadedAtUtc,
                        CONVERT(varchar(64), HASHBYTES('SHA2_256', Content), 2) AS BlobSha256
                    FROM dbo.WarehouseAttachment
                    ORDER BY Id
                    FOR JSON PATH
                );
                """, sql);
            return (string?)await command.ExecuteScalarAsync(token) ?? "";
        }
        async Task RoundTrip(Owner target, string name, string media, byte[] bytes)
        {
            QualificationCheck(target.OwnerKind + " appears in scoped owner selection", (await Owners(target.OwnerKind, target.Number))
                .Any(choice => choice.GetProperty("Id").GetString() == target.Id));
            var attachment = Require(await Upload(actor, target, name, "application/octet-stream", bytes),
                "attach validated bytes to " + target.OwnerKind);
            var attachmentId = attachment.GetProperty("Id").GetString()!;
            var list = Require(await actor.Post(Path + "/List", new { target.OwnerKind, OwnerId = target.Id }), "list " + target.OwnerKind);
            QualificationCheck(target.OwnerKind + " lists persisted " + media, list.GetProperty("OwnerNumber").GetString() == target.Number &&
                Items(list, "Files").Any(file => file.GetProperty("Id").GetString() == attachmentId &&
                    file.GetProperty("MediaType").GetString() == media && file.GetProperty("Size").GetInt32() == bytes.Length));
            await Download(attachmentId, bytes, media, name);
            using var binding = new SqlCommand("""
                SELECT OwnerKind, OwnerId, Content FROM dbo.WarehouseAttachment WHERE Id = @id;
                """, sql);
            binding.Parameters.AddWithValue("@id", Guid.Parse(attachmentId));
            await using (var row = await binding.ExecuteReaderAsync(token))
                QualificationCheck(target.OwnerKind + " persists exact bytes under the expected owner",
                    await row.ReadAsync(token) && row.GetString(0) == target.OwnerKind &&
                    row.GetInt64(1) == long.Parse(target.Id, CultureInfo.InvariantCulture) &&
                    row.GetFieldValue<byte[]>(2).SequenceEqual(bytes) && !await row.ReadAsync(token));
            Require(await actor.Post(Path + "/Remove", new { Id = attachmentId }), "remove " + target.OwnerKind + " attachment");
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

    private static string PdfStartXref() => Encoding.ASCII.GetString(Pdf).Split("startxref\n")[1].Split('\n')[0];

    private static byte[] CreatePdf(bool xrefStream = false, bool missingPage = false, int extraObjects = 0, int revisions = 1, int pageCount = 1)
    {
        using var output = new MemoryStream();
        void Write(string text) => output.Write(Encoding.ASCII.GetBytes(text));
        var offsets = new List<long>();
        void WriteObject(string content)
        {
            offsets.Add(output.Position);
            Write(FormattableString.Invariant($"{offsets.Count} 0 obj\n{content}\nendobj\n"));
        }
        Write(xrefStream ? "%PDF-1.5\n" : "%PDF-1.4\n");
        WriteObject("<< /Type /Catalog /Pages 2 0 R >>");
        string children = missingPage ? "" : string.Join(' ', Enumerable.Range(3, pageCount).Select(i => FormattableString.Invariant($"{i} 0 R")));
        WriteObject(FormattableString.Invariant($"<< /Type /Pages /Kids [{children}] /Count {pageCount} >>"));
        for (int page = 0; page < pageCount; page++)
            WriteObject(FormattableString.Invariant($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << >> /Contents {pageCount + 3} 0 R >>"));
        var contents = string.Concat(Enumerable.Repeat("% 05C PDF round-trip padding before the page drawing commands\n", 165)) + "q\nQ\n";
        WriteObject(FormattableString.Invariant($"<< /Length {contents.Length} >>\nstream\n{contents}endstream"));
        for (int i = 0; i < extraObjects; i++)
            WriteObject("<< /Title (Fixture information) >>");
        long xref = output.Position;
        if (xrefStream)
        {
            offsets.Add(xref);
            const int recordBytes = 7;
            var data = new byte[(offsets.Count + 1) * recordBytes];
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(5), ushort.MaxValue);
            for (int i = 0; i < offsets.Count; i++)
            {
                int start = (i + 1) * recordBytes;
                data[start] = 1;
                BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(start + 1), checked((int)offsets[i]));
            }
            using var compressed = new MemoryStream();
            using (var zip = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
                zip.Write(data);
            Write(FormattableString.Invariant($"{offsets.Count} 0 obj\n<< /Type /XRef /Root 1 0 R /Size {offsets.Count + 1} /W [1 4 2] /Filter /FlateDecode /Length {compressed.Length} >>\nstream\n"));
            output.Write(compressed.ToArray());
            Write("\nendstream\nendobj\n");
        }
        else
        {
            Write(FormattableString.Invariant($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n"));
            foreach (long offset in offsets)
                Write(FormattableString.Invariant($"{offset:0000000000} 00000 n \n"));
            Write(FormattableString.Invariant($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\n"));
        }
        Write(FormattableString.Invariant($"startxref\n{xref}\n%%EOF\n"));
        for (int revision = 1; revision < revisions; revision++)
        {
            WriteObject("<< /Title (Updated fixture information) >>");
            long previous = xref;
            xref = output.Position;
            Write(FormattableString.Invariant($"xref\n{offsets.Count} 1\n{offsets[^1]:0000000000} 00000 n \ntrailer\n<< /Size {offsets.Count + 1} /Root 1 0 R /Info {offsets.Count} 0 R /Prev {previous} >>\nstartxref\n{xref}\n%%EOF\n"));
        }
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

    private static void QualificationCheck(string label, bool passed, Reply? reply = null)
    {
        if (!passed)
            throw new FixtureFailure($"FAIL 05R-FILE {label}{(reply is null ? "" : $" (HTTP {(int)reply.Status}, code {reply.SafeErrorCode})")}");
        Console.WriteLine("PASS 05R-FILE " + label);
    }

    internal sealed record BrowserFixture(string OwnerKind, string OwnerId, string OwnerNumber, string HiddenFileId, string Image,
        BrowserOwner[] OwnerDialogs);
    internal sealed record BrowserOwner(string Route, string Kind, string Id, string Number);
    private sealed record Owner(string OwnerKind, string Id, string Number);
}
