using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants;
public static class TenantOnboardingRules
{
    internal static TenantProfileResponse MapProfile(TenantProfile profile) => new(profile.DisplayName, profile.ShortName, profile.Description, profile.ContactEmail, profile.ContactPhone, profile.AddressText, profile.UpdatedAt, // Loaded with its tenant, so the subdomain comes from the same row.
 profile.Tenant?.Subdomain);
    internal static TenantBrandingResponse MapBranding(TenantBranding branding) => TenantBrandingResponse.From(branding);
    internal static TenantSubscriptionResponse MapSubscription(TenantSubscription subscription) => new(subscription.SubscriptionId, subscription.PlanVersionId, subscription.Status, subscription.StartsAt, subscription.EndsAt, subscription.BillingInvoiceId, subscription.CreatedAt, subscription.UpdatedAt, subscription.Version);
    internal static TenantStatusHistoryResponse MapHistory(TenantStatusHistory history) => new(history.HistoryId, history.FromStatus, history.ToStatus, history.ChangedByAccountId, history.ChangedAt, history.Reason);
}
