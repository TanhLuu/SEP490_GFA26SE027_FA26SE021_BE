using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegal;
public sealed record GetAssociationLegalQuery(Guid tenantId) : IRequest<AssociationLegalView>;
