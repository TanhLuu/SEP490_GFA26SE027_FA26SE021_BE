using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SetWorkspaceImage;
public sealed record SetWorkspaceImageCommand(Guid TenantId, bool Favicon, string? Key, string? ContentType, string? Checksum, int? Size, Guid Actor, DateTimeOffset Now, DateTimeOffset? Expected) : IRequest<(TenantBranding Branding, string? PreviousKey)>;
