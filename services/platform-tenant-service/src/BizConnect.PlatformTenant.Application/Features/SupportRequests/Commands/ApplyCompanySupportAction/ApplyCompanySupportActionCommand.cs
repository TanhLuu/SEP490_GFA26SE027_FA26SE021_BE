using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplyCompanySupportAction;
public sealed record ApplyCompanySupportActionCommand(Guid companyId, Guid requestId, string action, SupportReplyInput input) : IRequest<SupportRequestResponse>;
