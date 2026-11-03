using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAdminAssociationLegal;
public sealed record GetAdminAssociationLegalQuery(Guid tenantId) : IRequest<AssociationLegalView>;
