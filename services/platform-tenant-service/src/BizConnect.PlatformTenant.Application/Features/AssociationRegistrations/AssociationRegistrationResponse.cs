using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
public sealed record AssociationRegistrationResponse(Guid AssociationRegistrationId, Guid SubmittedByAccountId, string LegalName, string? ShortName, string ContactEmail, string? ContactPhone, string? AddressText, string RepresentativeName, string RepresentativeEmail, RequestedPlanVersionResponse? RequestedPlanVersion, AssociationRegistrationStatus Status, Guid? ApprovedTenantId, DateTimeOffset? EstablishedAt, Guid? EstablishedByAccountId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version, IReadOnlyCollection<AssociationRegistrationHistoryResponse> History, AssociationActivationResponse? Activation = null);
