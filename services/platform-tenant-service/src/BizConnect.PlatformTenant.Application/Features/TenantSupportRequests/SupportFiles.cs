using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
public static class SupportFiles
{
    public const int MaxFiles = 3;
    public const int MaxBytes = 2097152;
    public static IReadOnlyList<SupportAttachmentFile> NormalizeMany(IReadOnlyList<SupportAttachmentFile> files)
    {
        if (files.Count > MaxFiles)
            throw new ApplicationValidationException("Each request accepts at most 3 files.");
        return files.Select(Normalize).ToArray();
    }

    public static SupportAttachmentFile Normalize(SupportAttachmentFile file)
    {
        if (file.Content.Length is < 12 or > MaxBytes || string.IsNullOrWhiteSpace(file.FileName) || file.FileName.Length > 200 || file.FileName.Any(char.IsControl))
            throw new ApplicationValidationException("File must be at most 2 MB and have a valid name.");
        var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(name))
            throw new ApplicationValidationException("File name is required.");
        var mediaType = file.ContentType.ToLowerInvariant();
        var content = file.Content;
        var valid = mediaType switch
        {
            "image/png" => content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/jpeg" => content[0] == 255 && content[1] == 216 && content[2] == 255,
            "image/webp" => content.AsSpan(0, 4).SequenceEqual("RIFF"u8) && content.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
        if (!valid)
            throw new ApplicationValidationException("Only PNG, JPEG and WebP images up to 2 MB are accepted.");
        return new(name, mediaType, content);
    }
}
