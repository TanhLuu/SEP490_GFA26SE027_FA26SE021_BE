using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.External;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.EventPlanning.Commands.RequestEventPlanProposal;

public sealed record RequestEventPlanProposalCommand(Guid Tenant, EventPlanningRequest Request) : IRequest<EventPlanProposal>
{
    public override string ToString() => "RequestEventPlanProposalCommand { [REDACTED] }";
}

public sealed class RequestEventPlanProposalCommandHandler(ICommunityAccessAuthorizer access, IAiEventPlanningClient ai)
    : IRequestHandler<RequestEventPlanProposalCommand, EventPlanProposal>
{
    public async Task<EventPlanProposal> Handle(RequestEventPlanProposalCommand message, CancellationToken ct)
    {
        access.EnsureTenantPermission(message.Tenant, CommunityPermissions.EVENT_AI_PLAN);
        var context = EventPlanningValidation.BuildContext(message.Tenant, message.Request);
        ct.ThrowIfCancellationRequested();
        try
        {
            var proposal = await ai.ProposeAsync(context, ct);
            ct.ThrowIfCancellationRequested();
            return EventPlanningValidation.ValidateProposal(proposal);
        }
        catch (TimeoutException) { throw new ExternalDependencyUnavailableException(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new ExternalDependencyUnavailableException(); }
    }
}
