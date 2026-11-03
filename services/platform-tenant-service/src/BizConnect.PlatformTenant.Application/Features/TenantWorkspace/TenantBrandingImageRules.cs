using System.Buffers.Binary;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.Storage;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
public static class TenantBrandingImageRules
{
    public const int LogoMaximumBytes = 2 * 1024 * 1024, FaviconMaximumBytes = 512 * 1024;
    internal static string Kind(bool favicon) => favicon ? "tenant-favicon" : "tenant-logo";
    public static string ContentType(byte[] bytes, bool favicon)
    {
        var maximum = favicon ? FaviconMaximumBytes : LogoMaximumBytes;
        if (bytes.Length is 0 || bytes.Length > maximum)
            throw new ApplicationValidationException(favicon ? "Favicon pháº£i cÃ³ dung lÆ°á»£ng tá»« 1 byte Ä‘áº¿n 512 KB." : "Logo pháº£i cÃ³ dung lÆ°á»£ng tá»« 1 byte Ä‘áº¿n 2 MB.", "BRANDING_IMAGE_SIZE_INVALID");
        var data = bytes.AsSpan();
        if (data.Length >= 33 && data[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) && data.Slice(12, 4).SequenceEqual("IHDR"u8) && BinaryPrimitives.ReadUInt32BigEndian(data.Slice(16, 4)) > 0 && BinaryPrimitives.ReadUInt32BigEndian(data.Slice(20, 4)) > 0)
            return "image/png";
        if (!favicon && data.Length >= 4 && data[0] == 255 && data[1] == 216 && data[2] == 255)
            return "image/jpeg";
        if (!favicon && data.Length >= 20 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8) && (data.Slice(12, 4).SequenceEqual("VP8 "u8) || data.Slice(12, 4).SequenceEqual("VP8L"u8) || data.Slice(12, 4).SequenceEqual("VP8X"u8)) && BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4)) == data.Length - 8)
            return "image/webp";
        if (favicon && data.Length >= 22 && data[..4].SequenceEqual(new byte[] { 0, 0, 1, 0 }))
        {
            var count = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4, 2));
            var valid = count > 0 && 6L + count * 16L <= data.Length;
            for (var i = 0; valid && i < count; i++)
            {
                var entry = data.Slice(6 + i * 16, 16);
                var length = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(8, 4));
                var offset = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(12, 4));
                valid = length > 0 && offset >= 6L + count * 16L && (long)offset + length <= data.Length;
            }

            if (valid)
                return "image/x-icon";
        }

        throw new ApplicationValidationException(favicon ? "Favicon chá»‰ nháº­n áº£nh PNG hoáº·c ICO há»£p lá»‡. KhÃ´ng há»— trá»£ SVG." : "Logo chá»‰ nháº­n áº£nh PNG, JPEG hoáº·c WebP há»£p lá»‡. KhÃ´ng há»— trá»£ SVG.", "BRANDING_IMAGE_TYPE_INVALID");
    }
}
