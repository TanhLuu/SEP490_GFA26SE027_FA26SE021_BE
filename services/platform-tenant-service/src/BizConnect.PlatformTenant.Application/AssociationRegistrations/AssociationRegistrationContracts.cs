using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.AssociationRegistrations;

// Read-only operational state; an ESTABLISHED allocation does not mean the tenant is ACTIVE.
public sealed record AssociationActivationResponse(
    Guid TenantId,
    TenantStatus TenantStatus,
    TenantSubscriptionStatus? InitialSubscriptionStatus);

public sealed record RequestedPlanVersionResponse(
    Guid PlanVersionId,
    Guid PlanId,
    string PlanCode,
    string PlanName,
    int VersionNo,
    decimal PriceAmount,
    BillingPeriod BillingPeriod,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo);

public sealed record AssociationRegistrationHistoryResponse(
    Guid AssociationRegistrationHistoryId,
    string? FromStatus,
    string ToStatus,
    string? Reason,
    Guid? ChangedByAccountId,
    DateTimeOffset ChangedAt);

public sealed record AssociationRegistrationResponse(
    Guid AssociationRegistrationId,
    Guid SubmittedByAccountId,
    string LegalName,
    string? ShortName,
    string ContactEmail,
    string? ContactPhone,
    string? AddressText,
    string RepresentativeName,
    string RepresentativeEmail,
    RequestedPlanVersionResponse? RequestedPlanVersion,
    AssociationRegistrationStatus Status,
    Guid? ApprovedTenantId,
    DateTimeOffset? EstablishedAt,
    Guid? EstablishedByAccountId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version,
    IReadOnlyCollection<AssociationRegistrationHistoryResponse> History,
    AssociationActivationResponse? Activation = null);

public sealed record AssociationRegistrationListItemResponse(
    Guid AssociationRegistrationId,
    Guid SubmittedByAccountId,
    string LegalName,
    string? ShortName,
    AssociationRegistrationStatus Status,
    RequestedPlanVersionResponse? RequestedPlanVersion,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version,
    AssociationActivationResponse? Activation = null);

public sealed record PagedResponse<T>(
    IReadOnlyCollection<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
