using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.EventPlanning;

namespace BizConnect.CommunityEvent.Application.External;

public interface IAiEventPlanningClient
{
    Task<EventPlanProposal> ProposeAsync(EventPlanningContext context, CancellationToken cancellationToken);
}

// No transport contract exists yet. Never substitute a fabricated production proposal.
public sealed class UnavailableAiEventPlanningClient : IAiEventPlanningClient
{
    public Task<EventPlanProposal> ProposeAsync(EventPlanningContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new ExternalDependencyUnavailableException();
    }
}
