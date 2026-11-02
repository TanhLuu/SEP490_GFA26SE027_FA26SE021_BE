using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportMessages;
public sealed record AssociationSupportMessagesQuery(Guid tenant, Guid id, int page, int size) : IRequest<SupportMessagePage>;
