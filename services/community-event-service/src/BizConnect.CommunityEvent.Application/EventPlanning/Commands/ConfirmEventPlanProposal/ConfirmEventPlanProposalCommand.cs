using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.EventPlanning.Commands.ConfirmEventPlanProposal;

public sealed record ConfirmEventPlanProposalCommand(Guid Tenant, ConfirmEventPlanProposalRequest Request) : IRequest<EventDto>
{
    public override string ToString() => "ConfirmEventPlanProposalCommand { [REDACTED] }";
}

public sealed class ConfirmEventPlanProposalCommandHandler(ICommunityAccessAuthorizer access, EventDraftCreator creator)
    : IRequestHandler<ConfirmEventPlanProposalCommand, EventDto>
{
    public Task<EventDto> Handle(ConfirmEventPlanProposalCommand message, CancellationToken ct)
    {
        access.EnsureTenantPermission(message.Tenant, CommunityPermissions.EVENT_AI_PLAN);
        ArgumentNullException.ThrowIfNull(message.Request);
        return creator.CreateAsync(message.Tenant, message.Request.Event, ct);
    }
}
