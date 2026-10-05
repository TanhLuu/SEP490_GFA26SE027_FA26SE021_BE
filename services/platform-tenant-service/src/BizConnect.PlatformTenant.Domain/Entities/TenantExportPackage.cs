using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantExportPackage
{
    private TenantExportPackage()
    {
    }

    public Guid ExportPackageId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid RequestedByAccountId { get; private set; }
    public TenantExportPackageStatus Status { get; private set; }
    public string? ObjectKey { get; private set; }
    public string? ManifestChecksumSha256 { get; private set; }
    public long? RecordCount { get; private set; }
    public DateTimeOffset? GeneratedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Tenant Tenant { get; private set; } = null!;

    public static TenantExportPackage Request(
        Guid tenantId,
        Guid requestedByAccountId,
        DateTimeOffset createdAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        Guard.NotEmpty(requestedByAccountId, nameof(RequestedByAccountId));
        return new TenantExportPackage
        {
            ExportPackageId = Guid.NewGuid(),
            TenantId = tenantId,
            RequestedByAccountId = requestedByAccountId,
            Status = TenantExportPackageStatus.REQUESTED,
            CreatedAt = createdAt.ToUniversalTime()
        };
    }

    public bool StartGenerating()
    {
        if (Status == TenantExportPackageStatus.GENERATING)
        {
            return false;
        }

        EnsureStatus(TenantExportPackageStatus.REQUESTED, "start generating");
        Status = TenantExportPackageStatus.GENERATING;
        return true;
    }

    public void MarkReady(
        string? objectKey,
        string? manifestChecksumSha256,
        long recordCount,
        DateTimeOffset generatedAt,
        DateTimeOffset expiresAt)
    {
        EnsureStatus(TenantExportPackageStatus.GENERATING, "mark ready");
        var generated = generatedAt.ToUniversalTime();
        var expires = expiresAt.ToUniversalTime();
        if (recordCount < 0 || expires <= generated)
        {
            throw new DomainValidationException(
                "RecordCount must be non-negative and ExpiresAt must follow GeneratedAt.");
        }

        var checksum = Guard.Required(
            manifestChecksumSha256,
            64,
            nameof(ManifestChecksumSha256));
        if (checksum.Length != 64 || !checksum.All(Uri.IsHexDigit))
        {
            throw new DomainValidationException(
                "ManifestChecksumSha256 must contain exactly 64 hexadecimal characters.");
        }

        ObjectKey = Guard.Required(objectKey, 500, nameof(ObjectKey));
        ManifestChecksumSha256 = checksum.ToLowerInvariant();
        RecordCount = recordCount;
        GeneratedAt = generated;
        ExpiresAt = expires;
        Status = TenantExportPackageStatus.READY;
    }

    public bool MarkDownloaded()
    {
        if (Status == TenantExportPackageStatus.DOWNLOADED)
        {
            return false;
        }

        EnsureStatus(TenantExportPackageStatus.READY, "mark downloaded");
        Status = TenantExportPackageStatus.DOWNLOADED;
        return true;
    }

    public void MarkFailed()
    {
        if (Status is not (TenantExportPackageStatus.REQUESTED
            or TenantExportPackageStatus.GENERATING))
        {
            throw new DomainValidationException(
                $"Export cannot fail while status is {Status}.");
        }

        Status = TenantExportPackageStatus.FAILED;
    }

    public bool Expire(DateTimeOffset now)
    {
        if (Status == TenantExportPackageStatus.EXPIRED)
        {
            return false;
        }

        if (Status is not (TenantExportPackageStatus.READY
            or TenantExportPackageStatus.DOWNLOADED)
            || !ExpiresAt.HasValue
            || now.ToUniversalTime() < ExpiresAt.Value)
        {
            throw new DomainValidationException("Export package is not eligible to expire.");
        }

        Status = TenantExportPackageStatus.EXPIRED;
        return true;
    }

    private void EnsureStatus(TenantExportPackageStatus required, string operation)
    {
        if (Status != required)
        {
            throw new DomainValidationException(
                $"Export package cannot {operation} while status is {Status}.");
        }
    }
}
