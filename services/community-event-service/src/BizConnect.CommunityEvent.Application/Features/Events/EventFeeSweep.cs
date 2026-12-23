namespace BizConnect.CommunityEvent.Application.Features.Events;

public static class EventFeeSweep
{
    /// <summary>This many unanswered questions in a row mean Billing itself is down: the rest waits for the next sweep.</summary>
    public const int MaxUnanswered = 3;
}
