using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetTenantSupportRequest;
public sealed record GetTenantSupportRequestQuery(Guid TenantId, Guid RequestId) : IQuery<SupportRequestResponse>;
