using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

internal static class AttachmentFileFixtures
{
    internal const string Word = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    internal const string Excel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string Relationships = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string Office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string WordXml = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string ExcelXml = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    // An RGB PNG with independently generated zlib data and chunk CRCs.
    internal static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNQCl0FAAG+ASLLfU1FAAAAAElFTkSuQmCC");

    // An 8x8 JPEG encoded using System.Drawing's native Windows JPEG encoder.
    internal static readonly byte[] Jpeg = Convert.FromBase64String(
        "/9j/4AAQSkZJRgABAQEAYABgAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUVDA8XGBYUGBIUFRT/" +
        "2wBDAQMEBAUEBQkFBQkUDQsNFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBT/wAARCAAIAAgDASIAAhEBAxEB/" +
        "8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2Jy" +
        "ggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5" +
        "usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcF" +
        "BAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVm" +
        "Z2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/" +
        "9oADAMBAAIRAxEAPwD8rZ55LmaSaaRpZZGLvI5JZmJySSepNFFFG2iElbRH/9k=");

    internal static byte[] OfficeFile(bool workbook, string? invalid = null)
    {
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            var main = workbook ? "xl/workbook.xml" : "word/document.xml";
            var media = workbook ? Excel : Word;
            bool secondSheet = workbook && invalid is ("duplicate-sheet-id" or "duplicate-sheet-name" or "distinct-sheets");
            Write("[Content_Types].xml", $"""
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Override PartName="/{main}" ContentType="{media}.main+xml"/>
                  {(workbook ? $"""<Override PartName="/xl/worksheets/sheet1.xml" ContentType="{Excel[..^6]}.worksheet+xml"/>""" : "")}
                  {(secondSheet ? $"""<Override PartName="/xl/worksheets/sheet2.xml" ContentType="{Excel[..^6]}.worksheet+xml"/>""" : "")}
                  {(invalid == "embedded" ? """<Override PartName="/word/embeddings/attachment.bin" ContentType="application/vnd.openxmlformats-officedocument.oleObject"/>""" : "")}
                  {(invalid == "expanded" ? """<Default Extension="bin" ContentType="application/octet-stream"/>""" : "")}
                </Types>
                """);
            Write("_rels/.rels", invalid switch
            {
                "malformed-relationships" => "<Relationships>",
                "wrong-target" => Relationship("rId1", "officeDocument", "missing.xml"),
                "external-document" => Relationship("rId1", "officeDocument", "https://example.test/test.xml", "External"),
                _ => Relationship("rId1", "officeDocument", main)
            });
            if (workbook)
            {
                string name = invalid switch
                {
                    "missing-sheet-name" => "",
                    "empty-sheet-name" => "name=\"\"",
                    "invalid-sheet-name" => "name=\"Warehouse:Store\"",
                    _ => "name=\"Warehouse\""
                };
                string sheetId = invalid switch
                {
                    "missing-sheet-id" => "",
                    "invalid-sheet-id" => "sheetId=\"1.5\"",
                    "zero-sheet-id" => "sheetId=\"0\"",
                    "oversized-sheet-id" => "sheetId=\"65535\"",
                    "overflow-sheet-id" => "sheetId=\"4294967296\"",
                    _ => "sheetId=\"1\""
                };
                var secondName = invalid == "duplicate-sheet-name" ? "WAREHOUSE" : "Kho Hà Nội";
                var secondId = invalid == "duplicate-sheet-id" ? "01" : "65534";
                Write(main, $"""
                    <workbook xmlns="{ExcelXml}" xmlns:r="{Office}">
                      <sheets>
                        <sheet {name} {sheetId} r:id="rId1"/>
                        {(secondSheet ? $"""<sheet name="{secondName}" sheetId="{secondId}" r:id="rId2"/>""" : "")}
                      </sheets>
                    </workbook>
                    """);
                Write("xl/_rels/workbook.xml.rels", $"""
                    <Relationships xmlns="{Relationships}">
                      {RelationshipElement("rId1", "worksheet", "worksheets/sheet1.xml")}
                      {(secondSheet ? RelationshipElement("rId2", "worksheet", "worksheets/sheet2.xml") : "")}
                    </Relationships>
                    """);
                var sheet = $"""
                    <worksheet xmlns="{ExcelXml}">
                      <sheetData><row r="1"><c r="A1" t="inlineStr"><is><t>Fixture</t></is></c></row></sheetData>
                    </worksheet>
                    """;
                Write("xl/worksheets/sheet1.xml", invalid == "invalid-sheet" ? $"""<workbook xmlns="{ExcelXml}"/>""" : sheet);
                if (secondSheet)
                    Write("xl/worksheets/sheet2.xml", sheet);
            }
            else
            {
                Write(main, invalid switch
                {
                    "malformed-document" => $"""<w:document xmlns:w="{WordXml}"><w:body>""",
                    "wrong-root" => $"""<w:settings xmlns:w="{WordXml}"/>""",
                    _ => $"""
                         <w:document xmlns:w="{WordXml}">
                           <w:body><w:p><w:r><w:t>Fixture</w:t></w:r></w:p><w:sectPr/></w:body>
                         </w:document>
                         """
                });
            }

            if (invalid == "embedded")
                Write("word/embeddings/attachment.bin", "fixture");
            if (invalid == "expanded")
            {
                using var part = zip.CreateEntry("word/resource.bin").Open();
                var block = new byte[64 * 1024];
                for (int i = 0; i < 1024; i++)
                    part.Write(block);
            }

            void Write(string name, string value)
            {
                using var stream = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();
                stream.Write(Encoding.UTF8.GetBytes(value));
            }
        }

        var result = bytes.ToArray();
        if (invalid == "crc")
        {
            // Keep the package and XML readable and alter one documented central directory CRC.
            int end = result.Length - 22;
            int offset = BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(end + 16));
            result[offset + 16] ^= 1;
        }
        return result;
    }

    internal static byte[] OversizedPng()
    {
        var result = Png.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(16), 8000);
        BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(20), 8000);
        // The valid CRC keeps this fixture focused on dimensions.
        BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(29), 0x89933aa3);
        return result;
    }

    internal static byte[] OversizedPngMetadata()
    {
        using var payload = new MemoryStream();
        payload.Write("Comment\0\0"u8);
        using (var compressed = new ZLibStream(payload, CompressionLevel.Optimal, leaveOpen: true))
        {
            var block = new byte[16 * 1024];
            Array.Fill(block, (byte)'x');
            for (int i = 0; i < 64; i++)
                compressed.Write(block);
            compressed.WriteByte((byte)'x');
        }
        return PngWithChunk("zTXt"u8, payload.ToArray());
    }

    internal static byte[] PngWithAnimationMarker() => PngWithChunk("acTL"u8, [0, 0, 0, 1, 0, 0, 0, 0]);

    private static byte[] PngWithChunk(ReadOnlySpan<byte> type, byte[] payload)
    {
        var chunk = new byte[payload.Length + 12];
        BinaryPrimitives.WriteInt32BigEndian(chunk, payload.Length);
        type.CopyTo(chunk.AsSpan(4));
        payload.CopyTo(chunk, 8);
        uint crc = uint.MaxValue;
        foreach (byte value in chunk.AsSpan(4, payload.Length + 4))
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0u);
        }
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(payload.Length + 8), ~crc);
        return [.. Png[..33], .. chunk, .. Png[33..]];
    }

    private static string Relationship(string id, string type, string target, string? mode = null) => $"""
        <Relationships xmlns="{Relationships}">
          {RelationshipElement(id, type, target, mode)}
        </Relationships>
        """;

    private static string RelationshipElement(string id, string type, string target, string? mode = null) =>
        $"""<Relationship Id="{id}" Type="{Office}/{type}" Target="{target}" {(mode is null ? "" : $"""TargetMode="{mode}" """)}/>""";
}
