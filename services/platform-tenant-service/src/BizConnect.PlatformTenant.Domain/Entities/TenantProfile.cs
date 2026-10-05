using BizConnect.PlatformTenant.Domain.Common;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantProfile
{
    private TenantProfile()
    {
    }

    private TenantProfile(
        Guid tenantId,
        string displayName,
        string? shortName,
        string? description,
        string? websiteUrl,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt)
    {
        TenantId = tenantId;
        DisplayName = displayName;
        ShortName = shortName;
        Description = description;
        WebsiteUrl = websiteUrl;
        ContactEmail = contactEmail;
        ContactPhone = contactPhone;
        AddressText = addressText;
        UpdatedAt = updatedAt;
    }

    public Guid TenantId { get; private set; }

    public string DisplayName { get; private set; } = string.Empty;

    public string? ShortName { get; private set; }

    public string? Description { get; private set; }

    public string? WebsiteUrl { get; private set; }

    public string? ContactEmail { get; private set; }

    public string? ContactPhone { get; private set; }

    public string? AddressText { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Tenant Tenant { get; private set; } = null!;

    public static TenantProfile CreateInitial(
        Guid tenantId,
        string? displayName,
        string? shortName,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        return new TenantProfile(
            tenantId,
            Guard.Required(displayName, 255, nameof(DisplayName)),
            Guard.Optional(shortName, 100, nameof(ShortName)),
            description: null,
            websiteUrl: null,
            Guard.Optional(contactEmail, 320, nameof(ContactEmail)),
            Guard.Optional(contactPhone, 30, nameof(ContactPhone)),
            Guard.Optional(addressText),
            updatedAt.ToUniversalTime());
    }

    public void Update(
        string? displayName,
        string? shortName,
        string? description,
        string? websiteUrl,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt)
    {
        DisplayName = Guard.Required(displayName, 255, nameof(DisplayName));
        ShortName = Guard.Optional(shortName, 100, nameof(ShortName));
        Description = Guard.Optional(description);
        WebsiteUrl = Guard.Optional(websiteUrl, 500, nameof(WebsiteUrl));
        ContactEmail = Guard.Optional(contactEmail, 320, nameof(ContactEmail));
        ContactPhone = Guard.Optional(contactPhone, 30, nameof(ContactPhone));
        AddressText = Guard.Optional(addressText);
        UpdatedAt = updatedAt.ToUniversalTime();
    }
}
