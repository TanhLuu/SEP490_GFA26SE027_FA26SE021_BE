using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetAssociationColors;
public sealed record GetAssociationColorsQuery(Guid TenantId) : IQuery<AssociationColorsResponse>;
