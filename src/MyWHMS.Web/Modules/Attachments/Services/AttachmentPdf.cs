using System.Buffers.Text;
using System.IO;
using System.IO.Compression;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Exceptions;
using UglyToad.PdfPig.Filters;
using UglyToad.PdfPig.Tokens;

namespace MyWHMS.Attachments;

internal static class AttachmentPdf
{
    private const int MaxExpandedBytes = 16 * 1024 * 1024;

    internal enum Outcome { Accepted, InvalidStructure, CrossReferenceEntries, CrossReferenceSections, Pages }

    internal static Outcome Validate(byte[] content, AttachmentPdfLimits limits)
    {
        if (!TryGetXref(content, out int xref))
            return Outcome.InvalidStructure;
        try
        {
            var filters = new StructuralFilters(new BoundedFlate(), limits);
            using var document = PdfDocument.Open(content, new ParsingOptions
            {
                UseLenientParsing = false,
                MaxStackDepth = 64,
                // Only structural streams are decoded. Page content is not rendered or executed.
                FilterProvider = filters
            });
            var table = document.Structure.CrossReferenceTable;
            // PdfPig retains parts in lookup order, from the declared startxref through /Prev.
            if (!filters.Valid || document.IsEncrypted || table.Parts.Count == 0 || table.Parts[0].Offset != xref ||
                table.ObjectOffsets.Count == 0 || document.NumberOfPages == 0)
                return Outcome.InvalidStructure;
            if (table.Parts.Count > limits.CrossReferenceSections)
                return Outcome.CrossReferenceSections;
            if (table.Parts.Sum(part => (long)part.ObjectOffsets.Count) > limits.CrossReferenceEntries)
                return Outcome.CrossReferenceEntries;
            return document.NumberOfPages > limits.Pages ? Outcome.Pages : Outcome.Accepted;
        }
        catch (Exception error) when (error is PdfDocumentFormatException or PdfDocumentEncryptedException or
            IOException or InvalidDataException or ArgumentException or InvalidOperationException or
            InvalidCastException or OverflowException or IndexOutOfRangeException or KeyNotFoundException or NotSupportedException)
        {
            return Outcome.InvalidStructure;
        }
    }

    private static bool TryGetXref(ReadOnlySpan<byte> bytes, out int offset)
    {
        offset = 0;
        if (bytes.Length < 14 || !bytes.StartsWith("%PDF-"u8) || bytes[6] != (byte)'.' ||
            !(bytes[5] == (byte)'1' && bytes[7] is >= (byte)'0' and <= (byte)'7' ||
              bytes[5] == (byte)'2' && bytes[7] == (byte)'0') || bytes[8] is not ((byte)'\r' or (byte)'\n'))
            return false;

        var trimmed = TrimWhitespace(bytes);
        if (!trimmed.EndsWith("%%EOF"u8))
            return false;
        var trailer = TrimWhitespace(trimmed[..^5]);
        int start = trailer.LastIndexOf("startxref"u8);
        if (start < 1 || !Whitespace(trailer[start - 1]) || start + 9 >= trailer.Length || !Whitespace(trailer[start + 9]))
            return false;
        var value = TrimWhitespace(trailer[(start + 9)..]);
        if (value.IsEmpty || value[0] is < (byte)'0' or > (byte)'9' ||
            !Utf8Parser.TryParse(value, out offset, out int numberLength) || numberLength != value.Length || offset < 9 || offset >= start)
            return false;

        var target = bytes[offset..start];
        if (target.Length > 4 && target.StartsWith("xref"u8) && Whitespace(target[4]))
            return true;

        // PDF 1.5 and later may point at an indirect cross-reference stream instead of a table.
        return Utf8Parser.TryParse(target, out int objectNumber, out int objectLength) && objectNumber > 0 &&
            objectLength < target.Length && Whitespace(target[objectLength]) &&
            HasGenerationAndObjectKeyword(TrimWhitespace(target[objectLength..]));
    }

    private static bool HasGenerationAndObjectKeyword(ReadOnlySpan<byte> target)
    {
        if (!Utf8Parser.TryParse(target, out int generation, out int length) || generation < 0 ||
            length >= target.Length || !Whitespace(target[length]))
            return false;
        var keyword = TrimWhitespace(target[length..]);
        return keyword.Length > 3 && keyword.StartsWith("obj"u8) &&
            (Whitespace(keyword[3]) || keyword[3] == (byte)'<');
    }

    private static ReadOnlySpan<byte> TrimWhitespace(ReadOnlySpan<byte> value)
    {
        int start = 0, end = value.Length;
        while (start < end && Whitespace(value[start]))
            start++;
        while (end > start && Whitespace(value[end - 1]))
            end--;
        return value[start..end];
    }

    private static bool Whitespace(byte value) => value is 0 or 9 or 10 or 12 or 13 or 32;

    private static int CheckedInt(IToken token, int minimum, int limit)
    {
        if (token is NumericToken number && number.Double >= minimum && number.Double <= limit &&
            number.Double == Math.Truncate(number.Double))
            return number.Int;
        throw new InvalidDataException("Invalid PDF structural stream parameters.");
    }

    private sealed class StructuralFilters(BoundedFlate flate, AttachmentPdfLimits limits) : BaseFilterProvider(new Dictionary<string, IFilter>
    {
        ["FlateDecode"] = flate,
        ["Fl"] = flate
    }), IFilterProvider
    {
        private int remainingXrefEntries = limits.CrossReferenceEntries;
        private int remainingXrefSections = limits.CrossReferenceSections;
        internal bool Valid { get; private set; } = true;

        IReadOnlyList<IFilter> IFilterProvider.GetFilters(DictionaryToken dictionary)
        {
            try
            {
                if (dictionary.TryGet<NameToken>(NameToken.Type, out var type) && type == NameToken.Xref)
                    CheckXref(dictionary);
                if (type == NameToken.ObjStm)
                {
                    _ = CheckedInt(dictionary.Data["N"], 1, limits.CrossReferenceEntries);
                    _ = CheckedInt(dictionary.Data["First"], 1, MaxExpandedBytes);
                }
                return base.GetFilters(dictionary);
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException or KeyNotFoundException)
            {
                Valid = false;
                throw;
            }
        }

        private void CheckXref(DictionaryToken dictionary)
        {
            if (--remainingXrefSections < 0 || !dictionary.TryGet<ArrayToken>(NameToken.W, out var widths) || widths.Length != 3 ||
                widths.Data.Sum(width => CheckedInt(width, 0, 8)) == 0 ||
                !dictionary.TryGet(NameToken.Size, out var sizeToken))
                throw new InvalidDataException("Invalid PDF cross-reference stream.");

            int size = CheckedInt(sizeToken, 1, limits.CrossReferenceEntries);
            int entries = size;
            if (dictionary.TryGet(NameToken.Index, out var indexToken))
            {
                if (indexToken is not ArrayToken index || index.Length == 0 || index.Length % 2 != 0 ||
                    index.Length > limits.CrossReferenceEntries)
                    throw new InvalidDataException("Invalid PDF cross-reference stream index.");
                entries = 0;
                for (int item = 0; item < index.Length; item += 2)
                {
                    int first = CheckedInt(index.Data[item], 0, size - 1);
                    int count = CheckedInt(index.Data[item + 1], 1, size - first);
                    if (count > limits.CrossReferenceEntries - entries)
                        throw new InvalidDataException("PDF cross-reference entry count exceeds the limit.");
                    entries += count;
                }
            }
            if (entries > remainingXrefEntries)
                throw new InvalidDataException("PDF cross-reference entry count exceeds the limit.");
            remainingXrefEntries -= entries;
        }
    }

    private sealed class BoundedFlate : IFilter
    {
        private int remaining = MaxExpandedBytes;

        public bool IsSupported => true;

        public Memory<byte> Decode(Memory<byte> input, DictionaryToken dictionary, IFilterProvider provider, int index)
        {
            var parameters = DecodeParameterResolver.GetFilterParameters(dictionary, index);
            int predictor = Parameter(parameters, NameToken.Predictor, 1, 15);
            int columns = Parameter(parameters, NameToken.Columns, 1, 8192);
            int colors = Parameter(parameters, NameToken.Colors, 1, 32);
            int bits = Parameter(parameters, NameToken.BitsPerComponent, 8, 16);
            if (predictor is (> 2 and < 10) || bits is not (1 or 2 or 4 or 8 or 16))
                throw new InvalidDataException("Unsupported PDF stream predictor.");

            using var bytes = new MemoryStream(input.ToArray(), writable: false);
            using var zlib = new ZLibStream(bytes, CompressionMode.Decompress);
            using var output = new MemoryStream();
            Span<byte> block = stackalloc byte[16384];
            int count;
            while ((count = zlib.Read(block)) != 0)
            {
                if (count > remaining)
                    throw new InvalidDataException("PDF structural stream expansion exceeds the limit.");
                remaining -= count;
                output.Write(block[..count]);
            }
            if (output.Length == 0)
                throw new InvalidDataException("Empty PDF structural stream.");
            if (predictor == 1)
                return output.ToArray();

            int rowLength = (columns * colors * bits + 7) / 8 + (predictor >= 10 ? 1 : 0);
            if (output.Length % rowLength != 0)
                throw new InvalidDataException("Incomplete PDF structural stream row.");
            // The library applies the prediction algorithm after the expansion and row size have been checked.
            return new FlateFilter().Decode(input, dictionary, provider, index);
        }

        private static int Parameter(DictionaryToken parameters, NameToken key, int defaultValue, int limit)
            => parameters.TryGet(key, out var token) ? CheckedInt(token, 1, limit) : defaultValue;
    }
}
