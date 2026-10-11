using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationColors;

public sealed record AssociationColorsQuery(Guid TenantId) : IQuery<AssociationColorsResponse>;
