using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportGet;
public sealed record AssociationSupportGetQuery(Guid tenant, Guid id) : IRequest<SupportRequestResponse>;
