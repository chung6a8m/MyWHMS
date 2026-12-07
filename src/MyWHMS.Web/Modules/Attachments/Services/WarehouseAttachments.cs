using System.Data;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Attachments;

public sealed class WarehouseAttachments(IRequestContext context)
{
    public const int MaxFileBytes = 10 * 1024 * 1024;

    private const string TextPrefix = "Site.WarehouseAttachments.Validation.";
    private const string UnavailableCode = "AttachmentUnavailable";
    private const string InvalidCode = "InvalidAttachment";
    private const string WordMediaType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const string ExcelMediaType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string ContentTypeNamespace = "http://schemas.openxmlformats.org/package/2006/content-types";

    private readonly WarehouseScope scope = new(context);

    public WarehouseAttachmentOwnerList Owners(IUnitOfWork unitOfWork, WarehouseAttachmentOwnerLookupRequest request)
    {
        var userId = scope.ReadQueryUserId(WarehousePermissionKeys.View);
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        if (request is null || request.Skip < 0 || request.Take < 0 || request.ContainsText is { Length: > 200 } ||
            request.ContainsText?.Any(char.IsControl) == true)
            throw Invalid();
        var definition = Definition(request.OwnerKind);

        const int pageLimit = 100;
        var take = request.Take == 0 ? pageLimit : Math.Min(pageLimit, request.Take);
        var owners = connection.Query<WarehouseAttachmentOwner>($"""
            WITH GrantedWarehouses AS ({WarehouseScope.ReadableWarehousesSql}), Candidates AS ({OwnerRows(definition, lockRows: false)}),
            AuthorizedOwners AS (
                SELECT candidate.Id, candidate.Number
                FROM Candidates AS candidate
                LEFT JOIN GrantedWarehouses AS granted ON granted.Id = candidate.WarehouseId
                GROUP BY candidate.Id, candidate.Number
                HAVING COUNT_BIG(*) = COUNT_BIG(granted.Id)
            )
            SELECT CONVERT(varchar(20), owner.Id) AS Id, owner.Number
            FROM AuthorizedOwners AS owner
            WHERE @Search IS NULL OR CHARINDEX(@Search, owner.Number) > 0
            ORDER BY owner.Number, owner.Id
            OFFSET @Skip ROWS FETCH NEXT @Fetch ROWS ONLY;
            """, new { ScopeUserId = userId, Search = request.ContainsText?.Trim(), request.Skip, Fetch = take + 1 }).ToArray();

        return new() { Owners = owners.Take(take).ToArray(), HasMore = owners.Length > take };
    }

    public WarehouseAttachmentList List(IUnitOfWork unitOfWork, WarehouseAttachmentOwnerRequest request)
    {
        var connection = Connection(unitOfWork, WarehousePermissionKeys.View);
        var definition = Definition(request?.OwnerKind);
        var ownerId = ParseOwnerId(request?.OwnerId);
        var ownerNumber = AuthorizeOwner(unitOfWork, connection, definition, ownerId, WarehousePermissionKeys.View);
        var files = connection.Query<AttachmentMetadata>("""
            SELECT Id, Name, MediaType, Size, UploadedAtUtc FROM dbo.WarehouseAttachment
            WHERE OwnerKind = @OwnerKind AND OwnerId = @ownerId
            ORDER BY UploadedAtUtc DESC, Id DESC;
            """, new { OwnerKind = definition.Kind, ownerId });

        return new() { OwnerNumber = ownerNumber, Files = [.. files.Select(View)] };
    }

    public WarehouseAttachmentView Upload(IUnitOfWork unitOfWork, string? ownerKind, string? ownerId, string? fileName, byte[] content)
    {
        var connection = Connection(unitOfWork, WarehousePermissionKeys.Update);
        var definition = Definition(ownerKind);
        var parsedOwnerId = ParseOwnerId(ownerId);
        _ = AuthorizeOwner(unitOfWork, connection, definition, parsedOwnerId, WarehousePermissionKeys.Update);
        var mediaType = ValidateFile(fileName, content);

        var saved = connection.Query<AttachmentMetadata>($"""
            INSERT dbo.WarehouseAttachment ({definition.AttachmentColumn}, Name, MediaType, Content)
            OUTPUT inserted.Id, inserted.Name, inserted.MediaType, inserted.Size, inserted.UploadedAtUtc
            VALUES (@parsedOwnerId, @fileName, @mediaType, @content);
            """, new { parsedOwnerId, fileName, mediaType, content }).Single();

        return View(saved);
    }

    public WarehouseAttachmentDownload Download(IUnitOfWork unitOfWork, string? id)
    {
        var connection = Connection(unitOfWork, WarehousePermissionKeys.View);
        var fileId = ParseFileId(id);
        AuthorizeFile(unitOfWork, connection, fileId, WarehousePermissionKeys.View);
        return connection.Query<WarehouseAttachmentDownload>("""
            SELECT Name, MediaType, Content FROM dbo.WarehouseAttachment WHERE Id = @fileId;
            """, new { fileId }).SingleOrDefault() ?? throw Unavailable();
    }

    public void Remove(IUnitOfWork unitOfWork, string? id)
    {
        var connection = Connection(unitOfWork, WarehousePermissionKeys.Delete);
        var fileId = ParseFileId(id);
        AuthorizeFile(unitOfWork, connection, fileId, WarehousePermissionKeys.Delete);
        if (connection.Execute("DELETE dbo.WarehouseAttachment WHERE Id = @fileId;", new { fileId }) != 1)
            throw Unavailable();
    }

    private IDbConnection Connection(IUnitOfWork unitOfWork, string permission)
    {
        context.Permissions.ValidatePermission(WarehousePermissionKeys.View, context.Localizer);
        if (permission != WarehousePermissionKeys.View)
            context.Permissions.ValidatePermission(permission, context.Localizer);
        return BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
    }

    private void AuthorizeFile(IUnitOfWork unitOfWork, IDbConnection connection, Guid fileId, string permission)
    {
        var owner = connection.Query<AttachmentBinding>("""
            SELECT OwnerKind, OwnerId FROM dbo.WarehouseAttachment WHERE Id = @fileId;
            """, new { fileId }).SingleOrDefault() ?? throw Unavailable();
        _ = AuthorizeOwner(unitOfWork, connection, Definition(owner.OwnerKind), owner.OwnerId, permission);
    }

    private string AuthorizeOwner(IUnitOfWork unitOfWork, IDbConnection connection, OwnerDefinition definition, long ownerId, string permission)
    {
        // Hold the current route/header and its warehouse-bearing lines through the file action.
        // This shares warehouse grant locks with ordinary business writes and keeps mutable drafts scoped.
        var rows = connection.Query<OwnerWarehouse>($"""
            SELECT owner.Number, owner.WarehouseId FROM ({OwnerRows(definition, lockRows: true)}) AS owner WHERE owner.Id = @ownerId;
            """, new { ownerId }).ToArray();

        if (rows.Length == 0)
            throw Unavailable();
        try
        {
            scope.RequireForWrite(unitOfWork, permission, rows.Select(row => row.WarehouseId).ToArray());
        }
        catch (ValidationError error) when (error.ErrorCode == "WarehouseScopeDenied")
        {
            throw Unavailable();
        }
        return rows[0].Number;
    }

    private static string OwnerRows(OwnerDefinition definition, bool lockRows)
    {
        var locks = lockRows ? "WITH (HOLDLOCK)" : "";
        if (definition.OrderTable is { } orderTable)
            return $"""
                SELECT header.DocumentId AS Id, header.Number, parent.WarehouseId
                FROM dbo.{definition.Kind} AS header {locks}
                INNER JOIN dbo.{orderTable} AS parent {locks} ON parent.Id = header.{orderTable}Id
                """;

        return definition.Kind switch
        {
            "WarehouseTransfer" => $"""
                SELECT header.Id, header.Number, route.WarehouseId FROM dbo.WarehouseTransfer AS header {locks}
                CROSS APPLY (VALUES (header.SourceWarehouseId), (header.DestinationWarehouseId)) AS route(WarehouseId)
                """,
            "StockAdjustment" => $"""
                SELECT DISTINCT header.DocumentId AS Id, header.Number, affected.WarehouseId
                FROM dbo.StockAdjustment AS header {locks}
                INNER JOIN dbo.InventoryDocumentLine AS line {locks} ON line.DocumentId = header.DocumentId
                CROSS APPLY (VALUES (line.WarehouseId), (header.ScrapWarehouseId)) AS affected(WarehouseId)
                WHERE affected.WarehouseId IS NOT NULL
                """,
            _ => $"""
                SELECT header.{definition.KeyColumn} AS Id, header.Number, header.WarehouseId FROM dbo.{definition.Kind} AS header {locks}
                """
        };
    }

    private OwnerDefinition Definition(string? kind) => kind switch
    {
        "PurchaseOrder" => new("PurchaseOrder"),
        "PurchaseReceipt" => new("PurchaseReceipt", OrderTable: "PurchaseOrder"),
        "SalesOrder" => new("SalesOrder"),
        "SalesDelivery" => new("SalesDelivery", OrderTable: "SalesOrder"),
        "CommercialReturn" => new("CommercialReturn", "DocumentId"),
        "WarehouseTransfer" => new("WarehouseTransfer"),
        "StockAdjustment" => new("StockAdjustment"),
        "StockCount" => new("StockCount"),
        _ => throw Unavailable()
    };

    private long ParseOwnerId(string? value) => long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
        ? id : throw Unavailable();

    private Guid ParseFileId(string? value) => Guid.TryParseExact(value, "D", out var id) && id != Guid.Empty ? id : throw Unavailable();

    private string ValidateFile(string? name, byte[] content)
    {
        if (name is not { Length: > 0 and <= 180 } || name != name.Trim() || name[0] == '.' ||
            IsUnsafeName(name) || content is not { Length: > 0 and <= MaxFileBytes })
            throw Invalid();

        ReadOnlySpan<byte> data = content;
        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".pdf" when IsPdf(data) => "application/pdf",
            ".png" when IsPng(data) => "image/png",
            ".jpg" or ".jpeg" when IsJpeg(data) => "image/jpeg",
            ".docx" when IsOfficePackage(content, "word/document.xml", WordMediaType + ".main+xml") => WordMediaType,
            ".xlsx" when IsOfficePackage(content, "xl/workbook.xml", ExcelMediaType + ".main+xml") => ExcelMediaType,
            _ => throw Invalid()
        };
    }

    private static bool IsUnsafeName(string name)
    {
        foreach (var rune in name.EnumerateRunes())
            if (rune == Rune.ReplacementChar || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format or
                UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator ||
                rune.Value is '/' or '\\' or ':' or '<' or '>' or '"' or '|' or '?' or '*')
                return true;

        var firstDot = name.IndexOf('.');
        var stem = (firstDot < 0 ? name : name[..firstDot]).TrimEnd().ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" || name[^1] == '.' ||
            (stem is { Length: 4 } && stem[..3] is ("COM" or "LPT") && stem[3] is (>= '1' and <= '9' or '¹' or '²' or '³'));
    }

    private static bool IsPdf(ReadOnlySpan<byte> content)
    {
        if (content.Length < 14 || !content.StartsWith("%PDF-"u8) || content[6] != (byte)'.' ||
            !(content[5] == (byte)'1' && content[7] is >= (byte)'0' and <= (byte)'7' ||
              content[5] == (byte)'2' && content[7] == (byte)'0') || content[8] is not ((byte)'\r' or (byte)'\n'))
            return false;

        var end = content.Length;
        while (end > 0 && content[end - 1] is 0 or 9 or 10 or 12 or 13 or 32)
            end--;
        return content[..end].EndsWith("%%EOF"u8);
    }

    private static bool IsPng(ReadOnlySpan<byte> data) => data.Length >= 45 &&
        data.StartsWith<byte>([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]) &&
        data.EndsWith<byte>([0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130]);

    private static bool IsJpeg(ReadOnlySpan<byte> data) => data.Length >= 12 && data.StartsWith<byte>([255, 216, 255]) &&
        data.EndsWith<byte>([255, 217]);

    private static bool IsOfficePackage(byte[] content, string mainPart, string mainType)
    {
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            if (zip.Entries.Count > 2048 || zip.GetEntry("_rels/.rels") is not { Length: > 0 } || zip.GetEntry(mainPart) is not { Length: > 0 })
                return false;

            long expandedBytes = 0;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in zip.Entries)
            {
                var name = entry.FullName;
                if (entry.Length < 0 || entry.Length > 64 * 1024 * 1024 - expandedBytes ||
                    !names.Add(name) || name.StartsWith('/') || name.Contains('\\') || name.Contains(':') ||
                    name.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) || name.Split('/').Any(part => part is "." or ".."))
                    return false;
                expandedBytes += entry.Length;
            }

            if (zip.GetEntry("[Content_Types].xml") is not { Length: > 0 and <= 1024 * 1024 } manifest)
                return false;

            using var manifestStream = manifest.Open();
            using var reader = XmlReader.Create(manifestStream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 1024 * 1024
            });
            var validMainPart = false;
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element || reader.NamespaceURI != ContentTypeNamespace ||
                    reader.GetAttribute("ContentType") is not { } type)
                    continue;
                if (type.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) || type.Contains("vba", StringComparison.OrdinalIgnoreCase))
                    return false;
                if (reader.LocalName == "Override" && reader.GetAttribute("PartName") == "/" + mainPart && type == mainType)
                    validMainPart = true;
            }
            return validMainPart;
        }
        catch (Exception error) when (error is InvalidDataException or XmlException)
        {
            return false;
        }
    }

    private static WarehouseAttachmentView View(AttachmentMetadata file) => new()
    {
        Id = file.Id.ToString("D"), Name = file.Name, MediaType = file.MediaType, Size = file.Size,
        UploadedUtc = file.UploadedAtUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture)
    };

    private ValidationError Invalid() => new(InvalidCode,
        context.Localizer.TryGet(TextPrefix + InvalidCode) ?? "Choose a supported file up to 10 MiB with a plain file name.");

    private ValidationError Unavailable() => new(UnavailableCode,
        context.Localizer.TryGet(TextPrefix + UnavailableCode) ?? "The attachment or its owning record is unavailable.");

    private sealed record OwnerDefinition(string Kind, string KeyColumn = "Id", string? OrderTable = null)
    {
        internal string AttachmentColumn => Kind + "Id";
    }

    private sealed record OwnerWarehouse(string Number, int WarehouseId);
    private sealed record AttachmentBinding(string OwnerKind, long OwnerId);
    private sealed record AttachmentMetadata(Guid Id, string Name, string MediaType, int Size, DateTime UploadedAtUtc);
}
