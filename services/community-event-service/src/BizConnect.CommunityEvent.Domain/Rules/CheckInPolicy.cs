using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class CheckInPolicy
{
    public static bool Eligible(Event e, EventRegistration r) => r.EventId == e.EventId && r.Status == EventRegistrationStatus.CONFIRMED && e.Status is EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED;
    public static bool InWindow(Event e, DateTimeOffset time) => e.StartsAt <= time && time <= e.EndsAt;
    public static bool Accepts(Event e, EventRegistration r, DateTimeOffset time) => Eligible(e, r) && InWindow(e, time);
}
