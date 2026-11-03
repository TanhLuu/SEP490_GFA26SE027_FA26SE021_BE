using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
public sealed record AssociationRegistrationListItemResponse(Guid AssociationRegistrationId, Guid SubmittedByAccountId, string LegalName, string? ShortName, AssociationRegistrationStatus Status, RequestedPlanVersionResponse? RequestedPlanVersion, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version, AssociationActivationResponse? Activation = null);
