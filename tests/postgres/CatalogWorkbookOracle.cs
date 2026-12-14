using System.Globalization;
using System.IO.Compression;
using System.Text.Json.Serialization;
using System.Xml;
using System.Xml.Linq;

namespace PostgresFixture;

// Independent ZIP/XML reader shared by native HTTP exports and Task8 downloads.
// No application exporter, formatter, floating point conversion or second parser.
internal static class CatalogWorkbookOracle
{
    public enum CellKind { Blank, Text, Number, Boolean }
    public sealed record Cell(int Row, int Column, string Address, CellKind Kind, string Text)
    {
        [JsonIgnore]
        public decimal Decimal => Kind == CellKind.Number
            ? decimal.Parse(Text, NumberStyles.Float, CultureInfo.InvariantCulture)
            : throw new InvalidOperationException("Expected a numeric workbook cell: " + Address);
    }
    public sealed record Sheet(string Name, IReadOnlyList<Cell> Cells, IReadOnlyList<int> RowCoordinates)
    {
        public Cell? At(int row, int column) => Cells.SingleOrDefault(x => x.Row == row && x.Column == column);
        public int[] Rows => RowCoordinates.Order().ToArray();
    }
    public sealed record Workbook(IReadOnlyList<Sheet> Sheets)
    {
        public Sheet SingleSheet => Sheets.Count == 1 ? Sheets[0] : throw new InvalidOperationException("Expected exactly one native export worksheet.");
    }
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace OfficeRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static Workbook Read(byte[] workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        using var zip = new ZipArchive(new MemoryStream(workbook, writable: false), ZipArchiveMode.Read);
        var names = zip.Entries.Select(x => x.FullName).ToArray();
        if (names.Distinct(StringComparer.Ordinal).Count() != names.Length || names.Any(x => x.Contains("externalLinks/", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Duplicate package names or external workbook links.");
        XDocument Xml(string name)
        {
            var entry = zip.GetEntry(name) ?? throw new InvalidDataException("Missing workbook part: " + name);
            using var stream = entry.Open();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        foreach (var relName in names.Where(x => x.EndsWith(".rels", StringComparison.Ordinal)))
            if (Xml(relName).Descendants(Rel + "Relationship").Any(x => (string?)x.Attribute("TargetMode") == "External"))
                throw new InvalidDataException("External workbook relationship.");
        var strings = zip.GetEntry("xl/sharedStrings.xml") == null ? [] : Xml("xl/sharedStrings.xml")
            .Descendants(Ns + "si").Select(x => string.Concat(x.Descendants(Ns + "t").Select(t => t.Value))).ToArray();
        var relationships = Xml("xl/_rels/workbook.xml.rels").Descendants(Rel + "Relationship")
            .ToDictionary(x => (string?)x.Attribute("Id") ?? throw new InvalidDataException("Missing relationship ID."),
                x => (string?)x.Attribute("Target") ?? throw new InvalidDataException("Missing relationship target."), StringComparer.Ordinal);
        List<Sheet> sheets = [];
        foreach (var sheet in Xml("xl/workbook.xml").Descendants(Ns + "sheet"))
        {
            var id = (string?)sheet.Attribute(OfficeRel + "id") ?? throw new InvalidDataException("Missing sheet relationship.");
            var target = relationships[id].Replace('\\', '/');
            var part = target.StartsWith('/') ? target[1..] : "xl/" + target;
            if (part.Split('/').Any(x => x is ".." or ".")) throw new InvalidDataException("Ambiguous workbook relationship.");
            var document = Xml(part);
            if (document.Descendants(Ns + "f").Any()) throw new InvalidDataException("Formulas are not allowed in the independent data export oracle.");
            List<Cell> cells = [];
            HashSet<int> rowCoordinates = [];
            HashSet<string> addresses = new(StringComparer.Ordinal);
            foreach (var row in document.Descendants(Ns + "sheetData").Elements(Ns + "row"))
            {
                if (!int.TryParse((string?)row.Attribute("r"), NumberStyles.None, CultureInfo.InvariantCulture, out var rowNumber) || rowNumber <= 0 || !rowCoordinates.Add(rowNumber))
                    throw new InvalidDataException("Invalid worksheet row coordinate.");
                foreach (var cell in row.Elements(Ns + "c"))
                {
                    var address = (string?)cell.Attribute("r") ?? throw new InvalidDataException("Missing cell coordinate.");
                    int column = 0, position = 0;
                    while (position < address.Length && address[position] is >= 'A' and <= 'Z')
                        column = checked(column * 26 + address[position++] - 'A' + 1);
                    if (column == 0 || !int.TryParse(address[position..], NumberStyles.None, CultureInfo.InvariantCulture, out var coordinateRow) ||
                        coordinateRow != rowNumber || !addresses.Add(address)) throw new InvalidDataException("Duplicate or invalid cell coordinate: " + address);
                    var type = (string?)cell.Attribute("t");
                    var value = cell.Element(Ns + "v")?.Value;
                    CellKind kind; string text;
                    if (type == "s")
                    {
                        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index < 0 || index >= strings.Length)
                            throw new InvalidDataException("Invalid shared-string index.");
                        kind = CellKind.Text; text = strings[index];
                    }
                    else if (type is "inlineStr" or "str")
                    {
                        kind = CellKind.Text;
                        text = type == "str" ? value ?? "" : string.Concat(cell.Descendants(Ns + "t").Select(x => x.Value));
                    }
                    else if (type == "b")
                    {
                        if (value is not ("0" or "1")) throw new InvalidDataException("Invalid boolean cell.");
                        kind = CellKind.Boolean; text = value;
                    }
                    else if (type is null or "n")
                    {
                        kind = value == null ? CellKind.Blank : CellKind.Number; text = value ?? "";
                        if (value != null && !decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                            throw new InvalidDataException("Invalid exact numeric cell: " + address);
                    }
                    else throw new InvalidDataException("Unsupported native data cell type: " + type);
                    cells.Add(new(rowNumber, column, address, kind, text));
                }
            }
            sheets.Add(new((string?)sheet.Attribute("name") ?? throw new InvalidDataException("Missing worksheet name."), cells.AsReadOnly(), rowCoordinates.Order().ToArray()));
        }
        if (sheets.Count == 0 || sheets.Select(x => x.Name).Distinct(StringComparer.Ordinal).Count() != sheets.Count)
            throw new InvalidDataException("Missing or duplicate worksheets.");
        return new(sheets.AsReadOnly());
    }
}
