using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.EventPlanning;

public static class EventPlanningValidation
{
    public static EventPlanningContext BuildContext(Guid tenant, EventPlanningRequest input)
    {
        ArgumentNullException.ThrowIfNull(input);
        Text(input.Goal, 2000);
        if (input.Format is not null) Text(input.Format, 100);
        Period(input.PreferredStartsAt, input.PreferredEndsAt);
        if (input.ExpectedAttendees is <= 0) throw new ArgumentException("Invalid expected attendees.");
        Strings(input.Constraints ?? [], 20, 500);
        return new(tenant, input with
        {
            Goal = input.Goal.Trim(),
            Format = input.Format?.Trim(),
            PreferredStartsAt = input.PreferredStartsAt?.ToUniversalTime(),
            PreferredEndsAt = input.PreferredEndsAt?.ToUniversalTime(),
            Constraints = (input.Constraints ?? []).Select(x => x.Trim()).ToArray()
        });
    }

    public static EventPlanProposal ValidateProposal(EventPlanProposal proposal)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(proposal);
            Text(proposal.Title, 250);
            Text(proposal.Description, 10000);
            Strings(proposal.Topics, 20, 500);
            Strings(proposal.TargetAudience, 20, 500);
            Strings(proposal.Checklist, 50, 1000);
            Strings(proposal.Risks, 20, 1000);
            if (proposal.Agenda is null || proposal.Agenda.Count > 50) throw new ArgumentException("Invalid agenda.");
            foreach (var item in proposal.Agenda)
            {
                ArgumentNullException.ThrowIfNull(item);
                Text(item.Title, 250);
                if (item.Description is not null) Text(item.Description, 2000);
                Period(item.StartsAt, item.EndsAt);
            }
            return proposal;
        }
        catch (ArgumentException) { throw new ExternalDependencyUnavailableException(); }
    }

    private static void Text(string? text, int limit)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > limit) throw new ArgumentException("Invalid planning text.");
    }
    private static void Strings(IReadOnlyList<string>? values, int count, int length)
    {
        if (values is null || values.Count > count) throw new ArgumentException("Invalid planning collection.");
        foreach (var value in values) Text(value, length);
    }
    private static void Period(DateTimeOffset? start, DateTimeOffset? end)
    {
        if (start.HasValue != end.HasValue || (start.HasValue && start >= end)) throw new ArgumentException("Invalid planning period.");
    }
}
