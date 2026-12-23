namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public static class IntegrationEventTypes
{
    public const string PlatformSubscriptionPaymentVerified = "billing.v1.PlatformSubscriptionPaymentVerified";
    public const string AssociationAdminAccessPreparationRequested = "iam.v1.AssociationAdminAccessPreparationRequested";
    public const string AssociationAdminAccessActivationRequested = "iam.v1.AssociationAdminAccessActivationRequested";
    /// <summary>The setup was cancelled: the administrator account made for it gives its email back.</summary>
    public const string AssociationAdminAccountReleaseRequested = "iam.v1.AssociationAdminAccountReleaseRequested";
    public const string AssociationAdminAccessRevocationRequested = "iam.v1.AssociationAdminAccessRevocationRequested";
}
