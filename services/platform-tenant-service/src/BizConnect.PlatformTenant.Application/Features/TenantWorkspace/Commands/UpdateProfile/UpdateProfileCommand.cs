using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateProfile;

public sealed record UpdateProfileCommand(
    Guid TenantId,
    UpdateTenantProfileRequest Request) : ICommand<TenantProfileResponse>;
