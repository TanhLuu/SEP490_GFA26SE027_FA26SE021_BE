using MediatR;

using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeDocumentTypes;
public sealed record GetTenantChangeDocumentTypesQuery(Guid tenantId) : IRequest<IReadOnlyList<AssociationDocumentType>>;
