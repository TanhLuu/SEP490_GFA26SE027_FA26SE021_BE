

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantBranding
{
    public Guid TenantId { get; set; }
    public string? LogoObjectKey { get; set; }
    public string? FaviconObjectKey { get; set; }
    public string? LogoContentType { get; set; }
    public string? LogoChecksum { get; set; }
    public int? LogoSize { get; set; }
    public string? FaviconContentType { get; set; }
    public string? FaviconChecksum { get; set; }
    public int? FaviconSize { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SecondaryColor { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Tenant Tenant { get; set; } = null!;
}
