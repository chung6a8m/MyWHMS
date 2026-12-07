using System.Buffers.Binary;
using ImageMagick;

namespace MyWHMS.Attachments;

internal static class AttachmentFileContent
{
    private const long MaxImagePixels = 20_000_000;
    private const int MaxImageDimension = 16_384;
    private const int MaxPngMetadataChunks = 64;
    private const int MaxPngMetadataChunkBytes = 1024 * 1024;
    private static readonly uint[] CrcTable = BuildCrcTable();

    internal static string? GetMediaType(string extension, byte[] data) => extension.ToLowerInvariant() switch
    {
        ".pdf" when AttachmentPdf.IsValid(data) => "application/pdf",
        ".png" when HasPngChunks(data) && DecodesImage(data, MagickFormat.Png) => "image/png",
        ".jpg" or ".jpeg" when HasJpegFrame(data) && DecodesImage(data, MagickFormat.Jpeg) => "image/jpeg",
        ".docx" when AttachmentOfficePackage.IsValid(data, workbook: false) => AttachmentOfficePackage.WordMediaType,
        ".xlsx" when AttachmentOfficePackage.IsValid(data, workbook: true) => AttachmentOfficePackage.ExcelMediaType,
        _ => null
    };

    private static bool HasPngChunks(ReadOnlySpan<byte> data)
    {
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (!data.StartsWith(signature))
            return false;

        data = data[signature.Length..];
        bool first = true, imageData = false, afterImageData = false;
        while (data.Length >= 12)
        {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(data);
            if (length > data.Length - 12)
                return false;
            int size = (int)length;
            var chunk = data.Slice(4, size + 4);
            var type = chunk[..4];
            if (first != type.SequenceEqual("IHDR"u8) || first && size != 13 ||
                ~UpdateCrc(uint.MaxValue, chunk) != BinaryPrimitives.ReadUInt32BigEndian(data[(size + 8)..]))
                return false;
            if (first && !AcceptableImageSize(BinaryPrimitives.ReadUInt32BigEndian(chunk[4..]),
                BinaryPrimitives.ReadUInt32BigEndian(chunk[8..])))
                return false;
            // The static PNG decoder ignores animation frames. Reject those chunks instead of validating only a poster frame.
            if (type.SequenceEqual("acTL"u8) || type.SequenceEqual("fcTL"u8) || type.SequenceEqual("fdAT"u8))
                return false;

            if (type.SequenceEqual("IEND"u8))
                return imageData && size == 0 && data.Length == 12;

            bool isData = type.SequenceEqual("IDAT"u8);
            if (afterImageData && isData)
                return false;
            afterImageData |= imageData && !isData;
            imageData |= isData;
            first = false;
            data = data[(size + 12)..];
        }
        return false;
    }

    private static bool HasJpegFrame(ReadOnlySpan<byte> data)
    {
        if (!data.StartsWith<byte>([0xff, 0xd8]) || !data.EndsWith<byte>([0xff, 0xd9]))
            return false;
        data = data[2..^2];
        while (data.Length >= 4 && data[0] == 0xff)
        {
            int marker = 1;
            while (marker < data.Length && data[marker] == 0xff)
                marker++;
            if (marker + 2 >= data.Length)
                return false;
            byte type = data[marker];
            if (type is 0 or 0x01 or >= 0xd0 and <= 0xda)
                return false;
            data = data[(marker + 1)..];
            int segmentLength = BinaryPrimitives.ReadUInt16BigEndian(data);
            if (segmentLength < 2 || segmentLength > data.Length)
                return false;
            if (type is 0xc0 or 0xc1 or 0xc2)
                return segmentLength >= 11 && data[7] is >= 1 and <= 4 && segmentLength == 8 + data[7] * 3 &&
                    AcceptableImageSize(BinaryPrimitives.ReadUInt16BigEndian(data[5..]), BinaryPrimitives.ReadUInt16BigEndian(data[3..]));

            data = data[segmentLength..];
        }
        return false;
    }

    private static bool AcceptableImageSize(long width, long height) =>
        width is > 0 and <= MaxImageDimension && height is > 0 and <= MaxImageDimension && width * height <= MaxImagePixels;

    private static bool DecodesImage(byte[] data, MagickFormat expectedFormat)
    {
        try
        {
            using var image = new MagickImage();
            bool warned = false;
            image.Warning += (_, _) => warned = true;
            var settings = new MagickReadSettings { Format = expectedFormat };
            if (expectedFormat == MagickFormat.Png)
            {
                settings.SetDefine(MagickFormat.Png, "chunk-cache-max", MaxPngMetadataChunks);
                settings.SetDefine(MagickFormat.Png, "chunk-malloc-max", MaxPngMetadataChunkBytes);
            }
            image.Read(data.AsSpan(), settings);
            return !warned && image.Format == expectedFormat && AcceptableImageSize(image.Width, image.Height);
        }
        catch (MagickException)
        {
            return false;
        }
    }

    internal static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (byte value in bytes)
            crc = CrcTable[(crc ^ value) & 0xff] ^ (crc >> 8);
        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        const uint polynomial = 0xedb88320;
        var table = new uint[256];
        for (uint value = 0; value < table.Length; value++)
        {
            uint crc = value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : polynomial);
            table[value] = crc;
        }
        return table;
    }
}
