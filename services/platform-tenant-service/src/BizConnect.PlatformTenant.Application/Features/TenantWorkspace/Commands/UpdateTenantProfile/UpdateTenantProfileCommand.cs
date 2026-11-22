using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.Tenants;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateTenantProfile;
public sealed record UpdateTenantProfileCommand(Guid TenantId, UpdateTenantProfileRequest Request) : ICommand<TenantProfileResponse>;
