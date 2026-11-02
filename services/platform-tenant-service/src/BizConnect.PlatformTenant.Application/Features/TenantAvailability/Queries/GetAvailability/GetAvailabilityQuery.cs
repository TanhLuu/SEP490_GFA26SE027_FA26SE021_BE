using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetAvailability;
public sealed record GetAvailabilityQuery(Guid TenantId) : IRequest<AssociationAvailabilityView?>;
