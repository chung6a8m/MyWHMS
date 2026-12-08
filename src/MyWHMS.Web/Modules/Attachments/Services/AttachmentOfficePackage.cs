using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.IO.Packaging;
using System.Text.RegularExpressions;
using System.Xml;

namespace MyWHMS.Attachments;

internal static class AttachmentOfficePackage
{
    internal const string WordMediaType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    internal const string ExcelMediaType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string StrictRelationships = "http://purl.oclc.org/ooxml/officeDocument/relationships";
    private const int MaxEntries = 2048;
    private const int MaxRelationships = 8192;
    private const int MaxExpandedBytes = 64 * 1024 * 1024;
    private const int MaxMetadataBytes = 1024 * 1024;
    private const int MaxXmlDepth = 128;
    private const int MaxSheetNameLength = 31;
    private const uint MaxSheetId = 65_534;
    private static readonly Uri PackageRoot = new("/", UriKind.Relative);

    internal static bool IsValid(byte[] bytes, bool workbook)
    {
        if (!bytes.AsSpan().StartsWith("PK\x03\x04"u8))
            return false;
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            if (!ReadZip(stream, out var files))
                return false;
            stream.Position = 0;
            using var package = Package.Open(stream, FileMode.Open, FileAccess.Read);
            int remainingRelationships = MaxRelationships;
            if (!CheckRelationships(package, PackageRoot, package.GetRelationships(), ref remainingRelationships, out var roots))
                return false;
            var documents = roots.Where(IsDocumentRelationship).ToArray();
            if (documents.Length != 1 || documents[0].TargetMode != TargetMode.Internal)
                return false;
            var documentPart = package.GetPart(Resolve(documents[0], PackageRoot));
            if (documentPart.ContentType != (workbook ? ExcelMediaType : WordMediaType) + ".main+xml")
                return false;

            foreach (string file in files)
            {
                if (file == "[Content_Types].xml")
                    continue;
                var uri = PackUriHelper.CreatePartUri(new Uri("/" + file, UriKind.Relative));
                if (!package.PartExists(uri))
                    return false;
                var part = package.GetPart(uri);
                if (Disallowed(part.ContentType) || IsXml(part.ContentType) && !CheckXml(part))
                    return false;
                if (PackUriHelper.IsRelationshipPartUri(uri))
                {
                    var source = PackUriHelper.GetSourcePartUriFromRelationshipPartUri(uri);
                    if (source != PackageRoot && !package.PartExists(source))
                        return false;
                    continue;
                }

                if (!CheckRelationships(package, uri, part.GetRelationships(), ref remainingRelationships, out _))
                    return false;
            }

            return workbook ? CheckWorkbook(package, documentPart) :
                HasSingleDirectChild(documentPart, "document", "body", "wordprocessingml");
        }
        catch (Exception error) when (error is IOException or InvalidDataException or XmlException or
            ArgumentException or FormatException or InvalidOperationException or NotSupportedException)
        {
            // ZIP, OPC and XML readers reject malformed user input via their format/IO exceptions.
            return false;
        }
    }

    private static bool ReadZip(Stream stream, out HashSet<string> files)
    {
        files = new(StringComparer.OrdinalIgnoreCase);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count > MaxEntries ||
            archive.GetEntry("[Content_Types].xml") is not { Length: > 0 and <= MaxMetadataBytes } ||
            archive.GetEntry("_rels/.rels") is not { Length: > 0 and <= MaxMetadataBytes })
            return false;

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Span<byte> block = stackalloc byte[16384];
        long remaining = MaxExpandedBytes;
        foreach (var entry in archive.Entries)
        {
            string name = Uri.UnescapeDataString(entry.FullName);
            bool directory = name.EndsWith('/');
            if (entry.IsEncrypted || (entry.ExternalAttributes >> 16 & 0xf000) == 0xa000 ||
                name.Length is 0 or > 512 || name.IndexOfAny(['\\', ':', '#', '?', '%']) >= 0 ||
                name.Any(char.IsControl) || name.TrimEnd('/').Split('/').Any(segment => segment is "" or "." or "..") ||
                !names.Add(name) || Disallowed(name) || directory && entry.Length != 0 ||
                entry.Length < 0 || entry.Length > remaining ||
                name.EndsWith(".rels", StringComparison.OrdinalIgnoreCase) && entry.Length > MaxMetadataBytes)
                return false;
            remaining -= entry.Length;

            using var part = entry.Open();
            uint crc = uint.MaxValue;
            long actual = 0;
            int count;
            while ((count = part.Read(block)) != 0)
            {
                actual += count;
                if (actual > entry.Length)
                    return false;
                crc = AttachmentFileContent.UpdateCrc(crc, block[..count]);
            }
            if (actual != entry.Length || ~crc != entry.Crc32)
                return false;
            if ((name.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)) && !CheckXml(entry.Open()))
                return false;
            if (!directory)
                files.Add(entry.FullName);
        }
        return true;
    }

    private static bool CheckRelationships(Package package, Uri source, IEnumerable<PackageRelationship> relationships,
        ref int remaining, out List<PackageRelationship> verified)
    {
        verified = [];
        foreach (var relationship in relationships)
        {
            if (--remaining < 0 || Disallowed(relationship.RelationshipType))
                return false;
            if (relationship.TargetMode == TargetMode.External)
            {
                if (!IsOfficeRelationship(relationship, "hyperlink") || !relationship.TargetUri.IsAbsoluteUri ||
                    relationship.TargetUri.Scheme is not ("http" or "https" or "mailto"))
                    return false;
            }
            else
            {
                var target = Resolve(relationship, source);
                if (PackUriHelper.IsRelationshipPartUri(target) || !package.PartExists(target))
                    return false;
            }
            verified.Add(relationship);
        }
        return true;
    }

    private static Uri Resolve(PackageRelationship relationship, Uri source) =>
        PackUriHelper.ResolvePartUri(source, relationship.TargetUri);

    private static bool IsOfficeRelationship(PackageRelationship relationship, string kind) =>
        relationship.RelationshipType == Relationships + "/" + kind ||
        relationship.RelationshipType == StrictRelationships + "/" + kind;

    private static bool IsDocumentRelationship(PackageRelationship relationship) => IsOfficeRelationship(relationship, "officeDocument");

    private static bool IsXml(string contentType) => contentType.EndsWith("/xml", StringComparison.OrdinalIgnoreCase) ||
        contentType.EndsWith("+xml", StringComparison.OrdinalIgnoreCase);

    private static bool Disallowed(string value) =>
        value.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("activeX", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("oleObject", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("externalLink", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("javascript", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("/embeddings/", StringComparison.OrdinalIgnoreCase) ||
        value.EndsWith("/package", StringComparison.OrdinalIgnoreCase);

    private static XmlReader ReadXml(PackagePart part) => ReadXml(part.GetStream(FileMode.Open, FileAccess.Read));

    private static XmlReader ReadXml(Stream stream) => XmlReader.Create(stream, new()
    {
        CloseInput = true,
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxExpandedBytes
    });

    private static bool CheckXml(PackagePart part) => CheckXml(part.GetStream(FileMode.Open, FileAccess.Read));

    private static bool CheckXml(Stream stream)
    {
        using var xml = ReadXml(stream);
        while (xml.Read())
            if (xml.Depth > MaxXmlDepth)
                return false;
        return true;
    }

    private static bool HasSingleDirectChild(PackagePart part, string root, string child, string vocabulary)
    {
        using var xml = ReadXml(part);
        xml.MoveToContent();
        var ns = xml.NamespaceURI;
        if (!Vocabulary(ns, vocabulary) || !xml.IsStartElement(root, ns))
            return false;

        int count = 0;
        while (xml.Read())
            if (xml.Depth == 1 && xml.IsStartElement(child, ns))
                count++;
        return count == 1;
    }

    private static bool CheckWorkbook(Package package, PackagePart workbook)
    {
        using var xml = ReadXml(workbook);
        xml.MoveToContent();
        var ns = xml.NamespaceURI;
        if (!Vocabulary(ns, "spreadsheetml") || !xml.IsStartElement("workbook", ns))
            return false;

        var relationshipIds = new HashSet<string>(StringComparer.Ordinal);
        var sheetIds = new HashSet<uint>();
        var sheetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var targetUris = new HashSet<Uri>();
        bool inSheets = false;
        int collections = 0;
        while (xml.Read())
        {
            if (xml.Depth == 1)
            {
                inSheets = xml.IsStartElement("sheets", ns);
                if (inSheets)
                    collections++;
            }
            if (!inSheets || xml.Depth != 2 || !xml.IsStartElement("sheet", ns))
                continue;

            var name = ReadSheetName(xml);
            if (name is null || !sheetNames.Add(name) ||
                !uint.TryParse(xml.GetAttribute("sheetId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint sheetId) ||
                sheetId is < 1 or > MaxSheetId || !sheetIds.Add(sheetId))
                return false;
            var id = xml.GetAttribute("id", Relationships) ?? xml.GetAttribute("id", StrictRelationships);
            if (string.IsNullOrEmpty(id) || !relationshipIds.Add(id) || !workbook.RelationshipExists(id))
                return false;
            var relationship = workbook.GetRelationship(id);
            if (relationship.TargetMode != TargetMode.Internal)
                return false;
            var target = Resolve(relationship, workbook.Uri);
            if (!targetUris.Add(target))
                return false;
            var sheet = package.GetPart(target);
            if (IsOfficeRelationship(relationship, "worksheet"))
            {
                if (sheet.ContentType != "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml" ||
                    !HasSingleDirectChild(sheet, "worksheet", "sheetData", "spreadsheetml"))
                    return false;
            }
            else if (!IsOfficeRelationship(relationship, "chartsheet") ||
                sheet.ContentType != "application/vnd.openxmlformats-officedocument.spreadsheetml.chartsheet+xml" ||
                !HasSingleDirectChild(sheet, "chartsheet", "drawing", "spreadsheetml"))
                return false;
        }
        return collections == 1 && sheetIds.Count > 0;
    }

    private static string? ReadSheetName(XmlReader xml)
    {
        var value = xml.GetAttribute("name");
        if (value is null || value.Length is 0 or > MaxSheetNameLength * 7)
            return null;

        // SpreadsheetML strings can escape one UTF-16 code unit with seven characters.
        var name = Regex.Replace(value, "_x([0-9a-fA-F]{4})_", static match =>
            ((char)ushort.Parse(match.Groups[1].ValueSpan, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)).ToString(),
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
        if (name.Length > MaxSheetNameLength || string.IsNullOrWhiteSpace(name) || name[0] == '\'' || name[^1] == '\'' ||
            name.IndexOfAny(['/', '\\', '?', '*', ':', '[', ']']) >= 0 || name.Any(char.IsControl))
            return null;
        return XmlConvert.VerifyXmlChars(name);
    }

    private static bool Vocabulary(string ns, string name) =>
        ns == "http://schemas.openxmlformats.org/" + name + "/2006/main" ||
        ns == "http://purl.oclc.org/ooxml/" + name + "/main";
}
