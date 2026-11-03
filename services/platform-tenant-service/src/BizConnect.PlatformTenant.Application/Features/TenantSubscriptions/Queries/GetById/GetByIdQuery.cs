using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetById;
public sealed record GetByIdQuery(Guid TenantId, Guid SubscriptionId) : IQuery<SubscriptionResponse>;
