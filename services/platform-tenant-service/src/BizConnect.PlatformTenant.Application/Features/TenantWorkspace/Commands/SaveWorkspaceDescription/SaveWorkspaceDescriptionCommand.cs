using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SaveWorkspaceDescription;
public sealed record SaveWorkspaceDescriptionCommand(Guid TenantId, string? Description, Guid Actor, DateTimeOffset Now, DateTimeOffset? Expected) : IRequest<TenantProfile>;
