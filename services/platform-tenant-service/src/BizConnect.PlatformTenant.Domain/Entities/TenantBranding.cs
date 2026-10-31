using BizConnect.PlatformTenant.Domain.Common;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantBranding
{
    private TenantBranding()
    {
    }

    public Guid TenantId { get; private set; }

    public string? LogoObjectKey { get; private set; }

    public string? FaviconObjectKey { get; private set; }

    public string? LogoContentType { get; private set; }
    public string? LogoChecksum { get; private set; }
    public int? LogoSize { get; private set; }
    public string? FaviconContentType { get; private set; }
    public string? FaviconChecksum { get; private set; }
    public int? FaviconSize { get; private set; }

    public string? PrimaryColor { get; private set; }

    public string? SecondaryColor { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Tenant Tenant { get; private set; } = null!;

    public static TenantBranding Create(
        Guid tenantId,
        string? logoObjectKey,
        string? faviconObjectKey,
        string? primaryColor,
        string? secondaryColor,
        DateTimeOffset updatedAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        return new TenantBranding
        {
            TenantId = tenantId,
            LogoObjectKey = Guard.Optional(logoObjectKey, 500, nameof(LogoObjectKey)),
            FaviconObjectKey = Guard.Optional(faviconObjectKey, 500, nameof(FaviconObjectKey)),
            PrimaryColor = Guard.Optional(primaryColor, 20, nameof(PrimaryColor)),
            SecondaryColor = Guard.Optional(secondaryColor, 20, nameof(SecondaryColor)),
            UpdatedAt = ProfileValidation.Timestamp(updatedAt)
        };
    }

    public void Update(
        string? logoObjectKey,
        string? faviconObjectKey,
        string? primaryColor,
        string? secondaryColor,
        DateTimeOffset updatedAt)
    {
        LogoObjectKey = Guard.Optional(logoObjectKey, 500, nameof(LogoObjectKey));
        FaviconObjectKey = Guard.Optional(faviconObjectKey, 500, nameof(FaviconObjectKey));
        PrimaryColor = Guard.Optional(primaryColor, 20, nameof(PrimaryColor));
        SecondaryColor = Guard.Optional(secondaryColor, 20, nameof(SecondaryColor));
        UpdatedAt = ProfileValidation.NextTimestamp(UpdatedAt, updatedAt);
    }

    public void SetImage(bool favicon, string? key, string? contentType, string? checksum, int? size, DateTimeOffset now)
    {
        if (favicon)
        {
            FaviconObjectKey = Guard.Optional(key, 500, nameof(FaviconObjectKey));
            FaviconContentType = contentType;
            FaviconChecksum = checksum;
            FaviconSize = size;
        }
        else
        {
            LogoObjectKey = Guard.Optional(key, 500, nameof(LogoObjectKey));
            LogoContentType = contentType;
            LogoChecksum = checksum;
            LogoSize = size;
        }
        UpdatedAt = ProfileValidation.NextTimestamp(UpdatedAt, now);
    }
}
