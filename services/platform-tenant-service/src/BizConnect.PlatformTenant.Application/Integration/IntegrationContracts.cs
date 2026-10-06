namespace BizConnect.PlatformTenant.Application.Integration;

public static class IntegrationEventTypes
{
    public const string PlatformSubscriptionPaymentVerified =
        "billing.v1.PlatformSubscriptionPaymentVerified";

    public const string AssociationAdminAccessPreparationRequested =
        "iam.v1.AssociationAdminAccessPreparationRequested";

    public const string AssociationAdminAccessActivationRequested =
        "iam.v1.AssociationAdminAccessActivationRequested";
    public const string AssociationAdminAccessRevocationRequested =
        "iam.v1.AssociationAdminAccessRevocationRequested";
}

public sealed record PlatformSubscriptionPaymentVerified(
    Guid EventId,
    Guid InvoiceId,
    Guid TenantId,
    Guid SubscriptionId,
    DateTimeOffset VerifiedAt,
    DateTimeOffset OccurredAt,
    string? PaymentReference,
    string SourceEventType = IntegrationEventTypes.PlatformSubscriptionPaymentVerified,
    string SourceProducer = "BillingPayment",
    Guid? SourceAggregateId = null);

public sealed record AssociationAdminAccessCommand(
    Guid CommandId,
    Guid AccountId,
    Guid TenantId,
    long LifecycleVersion = 1);

public sealed record VerifiedPaymentResult(
    Guid EventId,
    Guid TenantId,
    Guid SubscriptionId,
    Guid BillingInvoiceId,
    string TenantStatus,
    string SubscriptionStatus,
    bool WasDuplicateEvent,
    bool WasAlreadyHandled);

public sealed record TenantActivationResult(
    Guid TenantId,
    Guid SubscriptionId,
    string TenantStatus,
    string SubscriptionStatus,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    DateTimeOffset? ProvisionedAt,
    DateTimeOffset? ActivatedAt,
    bool WasAlreadyActive);
