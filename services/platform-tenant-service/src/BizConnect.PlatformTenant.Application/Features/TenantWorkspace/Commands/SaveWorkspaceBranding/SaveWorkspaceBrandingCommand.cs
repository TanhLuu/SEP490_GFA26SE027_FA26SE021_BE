using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SaveWorkspaceBranding;
public sealed record SaveWorkspaceBrandingCommand(Guid TenantId, string? Logo, string? Favicon, string? Primary, string? Secondary, Guid Actor, DateTimeOffset Now, DateTimeOffset? Expected) : IRequest<TenantBranding>;
