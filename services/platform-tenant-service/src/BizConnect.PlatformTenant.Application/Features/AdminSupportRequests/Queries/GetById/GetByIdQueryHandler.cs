using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Queries.GetById;
public sealed class GetByIdQueryHandler(ISupportRequestStore repository, ICurrentAccount account) : IRequestHandler<GetByIdQuery, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(GetByIdQuery message, CancellationToken token)
    {
        Guid id = message.RequestId;
        CancellationToken ct = token;
        if (!account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
        return await repository.GetByIdAsync(id, ct) ?? throw new NotFoundException("Support request was not found.");
    }
}
