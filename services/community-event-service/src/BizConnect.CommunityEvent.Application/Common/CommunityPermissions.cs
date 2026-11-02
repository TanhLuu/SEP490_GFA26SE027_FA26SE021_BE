using System.Collections.Frozen;

namespace BizConnect.CommunityEvent.Application.Common;
public static class CommunityPermissions
{
    public const string CONTENT_READ = "COMMUNITY_CONTENT_READ";
    public const string CONTENT_MANAGE = "COMMUNITY_CONTENT_MANAGE";
    public const string SURVEY_READ = "COMMUNITY_SURVEY_READ";
    public const string SURVEY_MANAGE = "COMMUNITY_SURVEY_MANAGE";
    public const string SURVEY_RESPOND = "COMMUNITY_SURVEY_RESPOND";
    public const string VOTING_READ = "COMMUNITY_VOTING_READ";
    public const string VOTING_MANAGE = "COMMUNITY_VOTING_MANAGE";
    public const string VOTING_CAST = "COMMUNITY_VOTING_CAST";
    public const string EVENT_READ = "COMMUNITY_EVENT_READ";
    public const string EVENT_MANAGE = "COMMUNITY_EVENT_MANAGE";
    public const string EVENT_REGISTER = "COMMUNITY_EVENT_REGISTER";
    public const string EVENT_CHECKIN = "COMMUNITY_EVENT_CHECKIN";
    public const string EVENT_ATTENDANCE_READ = "COMMUNITY_EVENT_ATTENDANCE_READ";
    public static readonly IReadOnlySet<string> All = new[]
    {
        CONTENT_READ,
        CONTENT_MANAGE,
        SURVEY_READ,
        SURVEY_MANAGE,
        SURVEY_RESPOND,
        VOTING_READ,
        VOTING_MANAGE,
        VOTING_CAST,
        EVENT_READ,
        EVENT_MANAGE,
        EVENT_REGISTER,
        EVENT_CHECKIN,
        EVENT_ATTENDANCE_READ
    }.ToFrozenSet(StringComparer.Ordinal);
    public static readonly IReadOnlySet<string> AdminBaseline = new[]
    {
        CONTENT_READ,
        CONTENT_MANAGE,
        SURVEY_READ,
        SURVEY_MANAGE,
        VOTING_READ,
        VOTING_MANAGE,
        EVENT_READ,
        EVENT_MANAGE,
        EVENT_CHECKIN,
        EVENT_ATTENDANCE_READ
    }.ToFrozenSet(StringComparer.Ordinal);
}
