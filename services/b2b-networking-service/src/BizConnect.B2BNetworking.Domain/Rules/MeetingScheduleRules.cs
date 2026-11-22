using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MeetingScheduleRules
{
    public static MeetingType Schedule(string type, string? location, string? url, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        if (start <= now || start >= end) throw new MeetingRuleViolation("INVALID_MEETING_SCHEDULE");
        if (!DomainEnum.TryParse<MeetingType>(type, out var meetingType)) throw new MeetingRuleViolation("INVALID_MEETING_TYPE");
        Schedule(meetingType, location, url, start, end, now);
        return meetingType;
    }

    public static void Schedule(MeetingType type, string? location, string? url, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        if (start <= now || start >= end) throw new MeetingRuleViolation("INVALID_MEETING_SCHEDULE");
        if (location?.Length > 2000) throw new MeetingRuleViolation("MEETING_LOCATION_TOO_LONG");
        if (type == MeetingType.ONLINE && (string.IsNullOrWhiteSpace(url) || url.Length > 1000 ||
            !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo)))
            throw new MeetingRuleViolation("INVALID_MEETING_URL");
        if (type == MeetingType.OFFLINE && (string.IsNullOrWhiteSpace(location) || url is not null))
            throw new MeetingRuleViolation("INVALID_OFFLINE_MEETING_LOCATION");
    }
}
