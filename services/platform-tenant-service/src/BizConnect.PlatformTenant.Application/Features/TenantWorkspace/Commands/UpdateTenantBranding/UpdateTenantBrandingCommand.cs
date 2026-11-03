using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.Tenants;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateTenantBranding;
public sealed record UpdateTenantBrandingCommand(Guid TenantId, UpdateTenantBrandingRequest Request) : ICommand<TenantBrandingResponse>;
