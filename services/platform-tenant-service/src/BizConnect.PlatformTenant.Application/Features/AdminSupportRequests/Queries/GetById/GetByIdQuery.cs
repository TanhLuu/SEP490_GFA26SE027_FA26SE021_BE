using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Queries.GetById;
public sealed record GetByIdQuery(Guid RequestId) : IQuery<SupportRequestResponse>;
