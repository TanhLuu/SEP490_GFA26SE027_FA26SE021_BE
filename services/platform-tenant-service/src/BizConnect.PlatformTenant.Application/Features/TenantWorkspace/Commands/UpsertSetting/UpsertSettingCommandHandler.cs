using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpsertSetting;

public sealed class UpsertSettingCommandHandler(ITenantWorkspaceService service)
    : IRequestHandler<UpsertSettingCommand, TenantSettingResponse>
{
    public Task<TenantSettingResponse> Handle(UpsertSettingCommand request, CancellationToken cancellationToken) =>
        service.UpsertSettingAsync(request.TenantId, request.Key, request.Request, cancellationToken);
}
