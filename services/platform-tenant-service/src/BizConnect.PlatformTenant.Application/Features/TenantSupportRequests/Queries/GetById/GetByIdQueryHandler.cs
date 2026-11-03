using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.GetById;
public sealed class GetByIdQueryHandler(ISupportRequestStore repository, ITenantAccessAuthorizer access) : IRequestHandler<GetByIdQuery, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(GetByIdQuery message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        Guid id = message.RequestId;
        CancellationToken ct = token;
        access.EnsureTenantAccess(tenantId, TenantPermissions.SupportRead);
        return await repository.GetTenantRequestAsync(tenantId, id, ct) ?? throw new NotFoundException("Support request was not found.");
    }
}
