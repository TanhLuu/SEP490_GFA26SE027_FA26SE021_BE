using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.EventPlanning;

public sealed record EventPlanningRequest(string Goal, string? Format = null,
    DateTimeOffset? PreferredStartsAt = null, DateTimeOffset? PreferredEndsAt = null,
    int? ExpectedAttendees = null, IReadOnlyList<string>? Constraints = null)
{
    public override string ToString() => "EventPlanningRequest { [REDACTED] }";
}

public sealed record EventPlanningContext(Guid TenantId, EventPlanningRequest Input)
{
    public override string ToString() => "EventPlanningContext { [REDACTED] }";
}

public sealed record EventPlanAgendaItem(string Title, string? Description = null,
    DateTimeOffset? StartsAt = null, DateTimeOffset? EndsAt = null)
{
    public override string ToString() => "EventPlanAgendaItem { [REDACTED] }";
}

public sealed record EventPlanProposal(string Title, string Description, IReadOnlyList<string> Topics,
    IReadOnlyList<EventPlanAgendaItem> Agenda, IReadOnlyList<string> TargetAudience,
    IReadOnlyList<string> Checklist, IReadOnlyList<string> Risks)
{
    public override string ToString() => "EventPlanProposal { [REDACTED] }";
}

// Human-reviewed canonical fields only; advisory fields have no persistence representation.
public sealed record ConfirmEventPlanProposalRequest(EventConfiguration Event)
{
    public override string ToString() => "ConfirmEventPlanProposalRequest { [REDACTED] }";
}
