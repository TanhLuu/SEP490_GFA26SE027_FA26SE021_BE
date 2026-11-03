

using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class TenantProfileRules
{
    private static TenantProfile New(
        Guid tenantId,
        string displayName,
        string? shortName,
        string? description,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt)
    {
        var created = new TenantProfile();
        created.InitializeNew(tenantId, displayName, shortName, description, contactEmail, contactPhone, addressText, updatedAt);
        return created;
    }
    private static void InitializeNew(this TenantProfile tenantProfile, 
        Guid tenantId,
        string displayName,
        string? shortName,
        string? description,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt)
    {
        tenantProfile.TenantId = tenantId;
        tenantProfile.DisplayName = displayName;
        tenantProfile.ShortName = shortName;
        tenantProfile.Description = description;
        tenantProfile.ContactEmail = contactEmail;
        tenantProfile.ContactPhone = contactPhone;
        tenantProfile.AddressText = addressText;
        tenantProfile.UpdatedAt = updatedAt;
    }
    public static TenantProfile CreateInitial(
        Guid tenantId,
        string? displayName,
        string? shortName,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantProfile.TenantId));
        return TenantProfileRules.New(
            tenantId,
            ProfileValidation.Text(displayName, 255, nameof(TenantProfile.DisplayName), required: true)!,
            ProfileValidation.Text(shortName, 100, nameof(TenantProfile.ShortName)),
            description: null,
            ProfileValidation.Email(contactEmail),
            ProfileValidation.Phone(contactPhone),
            ProfileValidation.Text(addressText, 500, nameof(TenantProfile.AddressText)),
            ProfileValidation.Timestamp(updatedAt));
    }
    public static void Update(this TenantProfile tenantProfile, 
        string? displayName,
        string? shortName,
        string? description,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt)
    {
        tenantProfile.DisplayName = ProfileValidation.Text(displayName, 255, nameof(tenantProfile.DisplayName), required: true)!;
        tenantProfile.ShortName = ProfileValidation.Text(shortName, 100, nameof(tenantProfile.ShortName));
        tenantProfile.Description = ProfileValidation.Text(description, 4000, nameof(tenantProfile.Description), multiline: true);
        tenantProfile.ContactEmail = ProfileValidation.Email(contactEmail);
        tenantProfile.ContactPhone = ProfileValidation.Phone(contactPhone);
        tenantProfile.AddressText = ProfileValidation.Text(addressText, 500, nameof(tenantProfile.AddressText));
        tenantProfile.UpdatedAt = ProfileValidation.NextTimestamp(tenantProfile.UpdatedAt, updatedAt);
    }
    /// <summary>The description is the only value an association changes freely; the rest needs platform approval.</summary>
    public static void UpdateDescription(this TenantProfile tenantProfile, string? description, DateTimeOffset updatedAt)
    {
        tenantProfile.Description = ProfileValidation.Text(description, 4000, nameof(tenantProfile.Description), multiline: true);
        tenantProfile.UpdatedAt = ProfileValidation.NextTimestamp(tenantProfile.UpdatedAt, updatedAt);
    }
}
