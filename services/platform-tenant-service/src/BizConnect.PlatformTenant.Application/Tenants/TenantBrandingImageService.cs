using System.Buffers.Binary;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.Storage;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record TenantBrandingImage(byte[] Content, string ContentType, string Checksum);

/// <summary>Immutable image objects; the locked branding row owns their references and audit history.</summary>
public sealed class TenantBrandingImageService(ITenantWorkspaceRepository repository, ITenantAccessAuthorizer access,
    ITenantOperationalGate gate, ICurrentAccount account, IPrivateFileStorage storage, TimeProvider clock,
    ILogger<TenantBrandingImageService> logger)
{
    public const int LogoMaximumBytes = 2 * 1024 * 1024, FaviconMaximumBytes = 512 * 1024;

    public async Task<TenantBrandingResponse> UploadAsync(Guid tenantId, bool favicon, byte[] content,
        DateTimeOffset? expectedUpdatedAt, CancellationToken ct)
    {
        await AuthorizeWriteAsync(tenantId, ct);
        if (expectedUpdatedAt is null)
            throw new ApplicationValidationException("Vui lòng tải lại nhận diện hiệp hội trước khi lưu ảnh.", "BRANDING_VERSION_REQUIRED");
        var type = ContentType(content, favicon);
        var kind = Kind(favicon);
        StoredPrivateFile stored;
        try { stored = await storage.PutAsync(kind, tenantId, Guid.NewGuid(), content, ct); }
        catch (IOException error) { throw new ServiceUnavailableException("Không thể lưu ảnh. Vui lòng thử lại sau.", error); }
        (TenantBranding Branding, string? PreviousKey) result;
        try
        {
            result = await repository.SetBrandingImageAsync(tenantId, favicon, stored.ObjectKey, type,
                stored.ChecksumSha256, stored.Size, account.AccountId!.Value, clock.GetUtcNow(), expectedUpdatedAt, ct);
        }
        catch
        {
            // A failed commit response can be ambiguous. Never remove an object the DB may already reference.
            try
            {
                var current = await repository.GetBrandingAsync(tenantId, CancellationToken.None);
                if ((favicon ? current?.FaviconObjectKey : current?.LogoObjectKey) != stored.ObjectKey)
                    await CleanupAsync(kind, tenantId, stored.ObjectKey);
            }
            catch (Exception error) { logger.LogWarning(error, "Retaining branding object after an uncertain database write for tenant {TenantId}.", tenantId); }
            throw;
        }
        // Never turn a committed update into a reported failure because old-object cleanup failed.
        await CleanupAsync(kind, tenantId, result.PreviousKey);
        return TenantBrandingResponse.From(result.Branding);
    }

    public async Task<TenantBrandingResponse> DeleteAsync(Guid tenantId, bool favicon,
        DateTimeOffset? expectedUpdatedAt, CancellationToken ct)
    {
        await AuthorizeWriteAsync(tenantId, ct);
        var result = await repository.SetBrandingImageAsync(tenantId, favicon, null, null, null, null,
            account.AccountId!.Value, clock.GetUtcNow(), expectedUpdatedAt, ct);
        await CleanupAsync(Kind(favicon), tenantId, result.PreviousKey);
        return TenantBrandingResponse.From(result.Branding);
    }

    public async Task<TenantBrandingImage> ReadAsync(Guid tenantId, bool favicon, CancellationToken ct)
    {
        access.EnsureTenantAccess(tenantId, TenantPermissions.BrandingRead);
        return await ReadAsync(await repository.GetBrandingAsync(tenantId, ct), favicon, ct);
    }

    public async Task<TenantBrandingImage> ReadPublicAsync(string subdomain, bool favicon, CancellationToken ct)
    {
        var label = subdomain.Trim().ToLowerInvariant();
        return await ReadAsync(await repository.GetPublicBrandingAsync(label, ct), favicon, ct);
    }

    private async Task<TenantBrandingImage> ReadAsync(TenantBranding? branding, bool favicon, CancellationToken ct)
    {
        var key = favicon ? branding?.FaviconObjectKey : branding?.LogoObjectKey;
        var checksum = favicon ? branding?.FaviconChecksum : branding?.LogoChecksum;
        var type = favicon ? branding?.FaviconContentType : branding?.LogoContentType;
        var size = favicon ? branding?.FaviconSize : branding?.LogoSize;
        if (branding is null || key is null || checksum is null || type is null || size is null)
            throw new NotFoundException("Hiệp hội chưa có ảnh này hoặc không còn hoạt động.");
        try
        {
            return new(await storage.ReadAsync(Kind(favicon), branding.TenantId, key, checksum, size.Value, ct), type, checksum);
        }
        catch (PrivateFileException)
        {
            throw new NotFoundException("Không tìm thấy ảnh hiệp hội.");
        }
    }

    private async Task AuthorizeWriteAsync(Guid tenantId, CancellationToken ct)
    {
        try
        {
            access.EnsureTenantAccess(tenantId, TenantPermissions.BrandingUpdate);
            if (account.AccountId is null) throw new ForbiddenException("Vui lòng đăng nhập để cập nhật ảnh hiệp hội.");
            await gate.EnsureAsync(tenantId, clock.GetUtcNow(), ct);
        }
        catch (ForbiddenException) { throw new ForbiddenException("Bạn không có quyền cập nhật ảnh hoặc gói hiệp hội không còn hiệu lực."); }
        catch (ConflictException) { throw new ConflictException("Hiệp hội đang bị đình chỉ hoặc không còn hoạt động.", "BRANDING_TENANT_NOT_ACTIVE"); }
        catch (NotFoundException) { throw new NotFoundException("Không tìm thấy hiệp hội."); }
    }

    private static string Kind(bool favicon) => favicon ? "tenant-favicon" : "tenant-logo";

    private async Task CleanupAsync(string kind, Guid tenantId, string? key)
    {
        if (key is null) return;
        try { await storage.DeleteAsync(kind, tenantId, key, CancellationToken.None); }
        catch (Exception error) { logger.LogWarning(error, "Could not clean up replaced branding image for tenant {TenantId}.", tenantId); }
    }

    public static string ContentType(byte[] bytes, bool favicon)
    {
        var maximum = favicon ? FaviconMaximumBytes : LogoMaximumBytes;
        if (bytes.Length is 0 || bytes.Length > maximum)
            throw new ApplicationValidationException(favicon ? "Favicon phải có dung lượng từ 1 byte đến 512 KB."
                : "Logo phải có dung lượng từ 1 byte đến 2 MB.", "BRANDING_IMAGE_SIZE_INVALID");
        var data = bytes.AsSpan();
        if (data.Length >= 33 && data[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
            && data.Slice(12, 4).SequenceEqual("IHDR"u8)
            && BinaryPrimitives.ReadUInt32BigEndian(data.Slice(16, 4)) > 0
            && BinaryPrimitives.ReadUInt32BigEndian(data.Slice(20, 4)) > 0) return "image/png";
        if (!favicon && data.Length >= 4 && data[0] == 255 && data[1] == 216 && data[2] == 255) return "image/jpeg";
        if (!favicon && data.Length >= 20 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8)
            && (data.Slice(12, 4).SequenceEqual("VP8 "u8) || data.Slice(12, 4).SequenceEqual("VP8L"u8)
                || data.Slice(12, 4).SequenceEqual("VP8X"u8))
            && BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4)) == data.Length - 8) return "image/webp";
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
            if (valid) return "image/x-icon";
        }
        throw new ApplicationValidationException(favicon ? "Favicon chỉ nhận ảnh PNG hoặc ICO hợp lệ. Không hỗ trợ SVG."
            : "Logo chỉ nhận ảnh PNG, JPEG hoặc WebP hợp lệ. Không hỗ trợ SVG.", "BRANDING_IMAGE_TYPE_INVALID");
    }
}
