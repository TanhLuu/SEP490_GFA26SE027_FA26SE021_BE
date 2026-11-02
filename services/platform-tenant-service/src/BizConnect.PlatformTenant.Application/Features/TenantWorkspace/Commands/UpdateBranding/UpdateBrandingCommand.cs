using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateBranding;
public sealed record UpdateBrandingCommand(Guid TenantId, UpdateTenantBrandingRequest Request) : ICommand<TenantBrandingResponse>;
