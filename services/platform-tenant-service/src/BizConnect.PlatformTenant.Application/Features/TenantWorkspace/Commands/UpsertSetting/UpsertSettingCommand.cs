using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpsertSetting;

public sealed record UpsertSettingCommand(
    Guid TenantId,
    string Key,
    UpsertTenantSettingRequest Request) : ICommand<TenantSettingResponse>;
