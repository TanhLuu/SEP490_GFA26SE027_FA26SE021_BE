using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplyAssociationSupportAction;
public sealed record ApplyAssociationSupportActionCommand(Guid tenant, Guid id, string action, SupportReplyInput input) : IRequest<SupportRequestResponse>;
