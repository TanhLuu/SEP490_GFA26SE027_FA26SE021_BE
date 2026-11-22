using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplySupportConversationAction;
public sealed record ApplySupportConversationActionCommand(Guid? tenant, Guid request, string action, SupportReplyInput input) : IRequest<SupportRequestResponse>;
