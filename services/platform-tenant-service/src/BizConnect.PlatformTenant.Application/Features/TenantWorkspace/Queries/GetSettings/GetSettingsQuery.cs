using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetSettings;

public sealed record GetSettingsQuery(
    Guid TenantId) : IQuery<IReadOnlyList<TenantSettingResponse>>;
