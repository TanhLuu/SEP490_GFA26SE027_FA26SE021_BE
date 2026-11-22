namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public static class IntegrationEventTypes
{
    public const string PlatformSubscriptionPaymentVerified = "billing.v1.PlatformSubscriptionPaymentVerified";
    public const string AssociationAdminAccessPreparationRequested = "iam.v1.AssociationAdminAccessPreparationRequested";
    public const string AssociationAdminAccessActivationRequested = "iam.v1.AssociationAdminAccessActivationRequested";
    public const string AssociationAdminAccessRevocationRequested = "iam.v1.AssociationAdminAccessRevocationRequested";
}
