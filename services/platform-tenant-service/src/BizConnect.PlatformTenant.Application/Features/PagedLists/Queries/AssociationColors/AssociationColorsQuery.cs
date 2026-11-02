using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationColors;
public sealed record AssociationColorsQuery(Guid TenantId) : IQuery<AssociationColorsResponse>;
