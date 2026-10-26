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
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt)
    {
        TenantId = tenantId;
        DisplayName = displayName;
        ShortName = shortName;
        Description = description;
        ContactEmail = contactEmail;
        ContactPhone = contactPhone;
        AddressText = addressText;
        UpdatedAt = updatedAt;
    }

    public Guid TenantId { get; private set; }

    public string DisplayName { get; private set; } = string.Empty;

    public string? ShortName { get; private set; }

    public string? Description { get; private set; }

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
            ProfileValidation.Text(displayName, 255, nameof(DisplayName), required: true)!,
            ProfileValidation.Text(shortName, 100, nameof(ShortName)),
            description: null,
            ProfileValidation.Email(contactEmail),
            ProfileValidation.Phone(contactPhone),
            ProfileValidation.Text(addressText, 500, nameof(AddressText)),
            ProfileValidation.Timestamp(updatedAt));
    }

    public void Update(
        string? displayName,
        string? shortName,
        string? description,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt)
    {
        DisplayName = ProfileValidation.Text(displayName, 255, nameof(DisplayName), required: true)!;
        ShortName = ProfileValidation.Text(shortName, 100, nameof(ShortName));
        Description = ProfileValidation.Text(description, 4000, nameof(Description), multiline: true);
        ContactEmail = ProfileValidation.Email(contactEmail);
        ContactPhone = ProfileValidation.Phone(contactPhone);
        AddressText = ProfileValidation.Text(addressText, 500, nameof(AddressText));
        UpdatedAt = ProfileValidation.NextTimestamp(UpdatedAt, updatedAt);
    }

    /// <summary>The description is the only value an association changes freely; the rest needs platform approval.</summary>
    public void UpdateDescription(string? description, DateTimeOffset updatedAt)
    {
        Description = ProfileValidation.Text(description, 4000, nameof(Description), multiline: true);
        UpdatedAt = ProfileValidation.NextTimestamp(UpdatedAt, updatedAt);
    }
}
