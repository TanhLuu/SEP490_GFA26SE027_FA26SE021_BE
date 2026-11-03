using BizConnect.B2BNetworking.Application.Common;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace BizConnect.B2BNetworking.Application.Features.Messaging;

/// The extension and actual file structure must agree. Caller MIME types are never authoritative.
public static class MessageAttachmentPolicy
{
    public static string ContentType(string fileName, byte[] content)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var valid = extension switch
        {
            ".png" => Png(content),
            ".jpg" or ".jpeg" => content.Length > 4 && content.AsSpan(0, 3).SequenceEqual(new byte[] { 255, 216, 255 })
                && content.AsSpan(Math.Max(0, content.Length - 64)).IndexOf(new byte[] { 255, 217 }) >= 0,
            ".webp" => content.Length >= 20 && content.AsSpan(0, 4).SequenceEqual("RIFF"u8)
                && content.AsSpan(8, 4).SequenceEqual("WEBP"u8)
                && BinaryPrimitives.ReadUInt32LittleEndian(content.AsSpan(4, 4)) == content.Length - 8
                && (content.AsSpan(12, 4).SequenceEqual("VP8 "u8) || content.AsSpan(12, 4).SequenceEqual("VP8L"u8)
                    || content.AsSpan(12, 4).SequenceEqual("VP8X"u8)),
            ".pdf" => content.Length > 10 && content.AsSpan(0, 5).SequenceEqual("%PDF-"u8)
                && content.AsSpan(Math.Max(0, content.Length - 1024)).IndexOf("%%EOF"u8) >= 0,
            ".docx" => WordPackage(content),
            ".doc" => WordBinary(content),
            _ => throw new RequestFailure(400, "MESSAGE_ATTACHMENT_TYPE_NOT_ALLOWED")
        };
        if (!valid) throw new RequestFailure(400, "MESSAGE_ATTACHMENT_CONTENT_INVALID");
        return extension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            _ => "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
        };
    }

    private static bool Png(byte[] content)
    {
        if (content.Length < 33 || !content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
            || !content.AsSpan(12, 4).SequenceEqual("IHDR"u8)) return false;
        var width = BinaryPrimitives.ReadUInt32BigEndian(content.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadUInt32BigEndian(content.AsSpan(20, 4));
        return width > 0 && height > 0 && (ulong)width * height <= 40_000_000
            && content.AsSpan(Math.Max(0, content.Length - 16)).IndexOf("IEND"u8) >= 0;
    }

    private static bool WordBinary(byte[] content)
    {
        if (content.Length < 512 || !content.AsSpan(0, 8).SequenceEqual(new byte[] { 208, 207, 17, 224, 161, 177, 26, 225 })) return false;
        var sectorShift = BinaryPrimitives.ReadUInt16LittleEndian(content.AsSpan(30, 2));
        if (sectorShift is not (9 or 12)) return false;
        var wordName = Encoding.Unicode.GetBytes("WordDocument\0");
        // CFB directory entries are 128 bytes; a spreadsheet's compound-file signature alone is insufficient.
        for (var offset = 1 << sectorShift; offset + 128 <= content.Length; offset += 128)
            if (content.AsSpan(offset, wordName.Length).SequenceEqual(wordName)
                && BinaryPrimitives.ReadUInt16LittleEndian(content.AsSpan(offset + 64, 2)) == wordName.Length
                && content[offset + 66] == 2) return true;
        return false;
    }

    private static bool WordPackage(byte[] content)
    {
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            if (zip.Entries.Count > 2048 || zip.GetEntry("word/document.xml") is not { } document
                || zip.GetEntry("[Content_Types].xml") is not { } types || types.Length > 256 * 1024
                || zip.Entries.Any(x => x.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase))) return false;
            if (zip.Entries.Sum(x => x.Length) > 40 * 1024 * 1024 || document.Length > 20 * 1024 * 1024) return false;
            using var input = types.Open();
            using var reader = XmlReader.Create(input, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 256 * 1024
            });
            while (reader.Read())
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "Override"
                    && reader.GetAttribute("PartName") == "/word/document.xml"
                    && reader.GetAttribute("ContentType") == "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml") return true;
            return false;
        }
        catch (Exception error) when (error is InvalidDataException or XmlException or IOException or OverflowException)
        { return false; }
    }
}
