using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.SupportConversations.Commands.SupportConversationApply;
public sealed record SupportConversationApplyCommand(Guid? tenant, Guid request, string action, SupportReplyInput input) : IRequest<SupportRequestResponse>;
