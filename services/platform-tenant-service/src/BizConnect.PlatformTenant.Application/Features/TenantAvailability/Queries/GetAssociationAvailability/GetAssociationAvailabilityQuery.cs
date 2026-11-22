using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetAssociationAvailability;
public sealed record GetAssociationAvailabilityQuery(Guid TenantId) : IRequest<AssociationAvailabilityView?>;
