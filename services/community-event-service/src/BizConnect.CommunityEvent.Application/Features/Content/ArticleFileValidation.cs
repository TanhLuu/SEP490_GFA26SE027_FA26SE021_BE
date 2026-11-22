using System.Buffers.Binary;
using System.IO.Compression;

namespace BizConnect.CommunityEvent.Application.Features.Content;
public static class ArticleFileValidation
{
    public static bool SafeDocument(byte[] bytes, string entry)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            return zip.Entries.Count <= 1000 && zip.GetEntry("[Content_Types].xml")is not null && zip.GetEntry(entry)is not null && zip.Entries.Sum(x => x.Length) <= 64L * 1024 * 1024 && !zip.Entries.Any(x => x.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception error)when (error is InvalidDataException or IOException or OverflowException)
        {
            return false;
        }
    }

    public static bool SafeImage(byte[] bytes, string type)
    {
        static bool Size(long width, long height) => width is> 0 and <= 8000 && height is> 0 and <= 8000 && width * height <= 32000000;
        if (type == "image/png")
            return bytes.Length >= 24 && bytes.AsSpan(12, 4).SequenceEqual("IHDR"u8) && Size(BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16, 4)), BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20, 4)));
        if (type == "image/jpeg")
        {
            var cursor = 2;
            while (cursor + 4 < bytes.Length)
            {
                if (bytes[cursor++] != 255)
                    return false;
                while (cursor < bytes.Length && bytes[cursor] == 255)
                    cursor++;
                if (cursor + 2 >= bytes.Length)
                    return false;
                var marker = bytes[cursor++];
                if (marker is 216 or 217 or 1 || marker is >= 208 and <= 215)
                    continue;
                var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(cursor, 2));
                if (length < 2 || cursor + length > bytes.Length)
                    return false;
                if (marker is 192 or 193 or 194 or 195 or 197 or 198 or 199 or 201 or 202 or 203 or 205 or 206 or 207)
                    return length >= 7 && Size(BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(cursor + 5, 2)), BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(cursor + 3, 2)));
                cursor += length;
            }

            return false;
        }

        if (type == "image/webp" && bytes.Length >= 30)
        {
            if (bytes.AsSpan(12, 4).SequenceEqual("VP8X"u8))
                return Size(1 + bytes[24] + (bytes[25] << 8) + (bytes[26] << 16), 1 + bytes[27] + (bytes[28] << 8) + (bytes[29] << 16));
            if (bytes.AsSpan(12, 4).SequenceEqual("VP8 "u8) && bytes.AsSpan(23, 3).SequenceEqual(new byte[] { 157, 1, 42 }))
                return Size(BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(26, 2)) & 16383, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(28, 2)) & 16383);
            if (bytes.AsSpan(12, 4).SequenceEqual("VP8L"u8) && bytes[20] == 47)
                return Size(1 + bytes[21] + ((bytes[22] & 63) << 8), 1 + (bytes[22] >> 6) + (bytes[23] << 2) + ((bytes[24] & 15) << 10));
        }

        return false;
    }
}
