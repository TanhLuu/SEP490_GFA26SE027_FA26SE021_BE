using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.CleanupSupportAttachments;
public sealed record CleanupSupportAttachmentsCommand(DateTimeOffset Now) : IRequest<int>;
