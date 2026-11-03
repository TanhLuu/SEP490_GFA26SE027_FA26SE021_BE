using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegalBadge;
public sealed record GetAssociationLegalBadgeQuery(Guid tenantId) : IRequest<AssociationLegalBadge>;
