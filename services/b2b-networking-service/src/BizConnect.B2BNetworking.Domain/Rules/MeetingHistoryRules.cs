using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MeetingHistoryRules
{
    public static MeetingHistory Record(Guid meeting, string type, string? details, Guid? account, DateTimeOffset now)
    {
        if (meeting == Guid.Empty || type is not ("CREATED" or "RESCHEDULED" or "CONFIRMED" or "CANCELLED" or "COMPLETED" or "DECLINED" or "EXPIRED") || details?.Length > 1000)
            throw new MeetingRuleViolation("INVALID_MEETING_HISTORY");
        return new()
        {
            MeetingHistoryId = Guid.NewGuid(),
            MeetingId = meeting,
            EventType = type,
            Details = details,
            ChangedByAccountId = account,
            OccurredAt = now.ToUniversalTime()
        };
    }
}
