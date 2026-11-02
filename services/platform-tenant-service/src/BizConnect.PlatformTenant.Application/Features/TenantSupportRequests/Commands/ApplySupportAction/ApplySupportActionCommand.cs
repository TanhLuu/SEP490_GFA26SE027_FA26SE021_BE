using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.ApplySupportAction;
public sealed record ApplySupportActionCommand(Guid? TenantId, Guid RequestId, Guid Actor, string Role, string Action, SupportReplyInput Input, DateTimeOffset Now) : IRequest<SupportRequestResponse>;
