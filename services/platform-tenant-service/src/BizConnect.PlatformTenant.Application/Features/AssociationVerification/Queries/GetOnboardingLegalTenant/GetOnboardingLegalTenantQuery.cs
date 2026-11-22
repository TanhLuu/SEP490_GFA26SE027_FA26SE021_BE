using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetOnboardingLegalTenant;
public sealed record GetOnboardingLegalTenantQuery(Guid registrationId) : IRequest<Guid>;
