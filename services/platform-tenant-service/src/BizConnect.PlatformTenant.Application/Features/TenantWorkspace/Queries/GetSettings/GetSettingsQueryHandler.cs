using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetSettings;

public sealed class GetSettingsQueryHandler(ITenantWorkspaceService service)
    : IRequestHandler<GetSettingsQuery, IReadOnlyList<TenantSettingResponse>>
{
    public Task<IReadOnlyList<TenantSettingResponse>> Handle(GetSettingsQuery request, CancellationToken cancellationToken) =>
        service.GetSettingsAsync(request.TenantId, cancellationToken);
}
