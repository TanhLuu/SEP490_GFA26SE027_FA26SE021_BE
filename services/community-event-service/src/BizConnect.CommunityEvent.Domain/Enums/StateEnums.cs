using System.Text.Json.Serialization;

namespace BizConnect.CommunityEvent.Domain.Enums;
// Also protects nested SerializeToElement payloads created before a broker envelope.
public sealed class CommunityStringEnumConverter<T>() : JsonStringEnumConverter<T>(null, false)
    where T : struct, Enum;
[JsonConverter(typeof(CommunityStringEnumConverter<ArticleStatus>))]
public enum ArticleStatus
{
    DRAFT,
    PUBLISHED,
    ARCHIVED
}

[JsonConverter(typeof(CommunityStringEnumConverter<ContentVisibility>))]
public enum ContentVisibility
{
    PUBLIC,
    MEMBERS_ONLY
}

[JsonConverter(typeof(CommunityStringEnumConverter<NoticePriority>))]
public enum NoticePriority
{
    NORMAL,
    IMPORTANT
}

/// <summary>Who receives an association notice: every member, members of chosen packages, or members whose membership ends soon.</summary>
[JsonConverter(typeof(CommunityStringEnumConverter<NoticeAudienceType>))]
public enum NoticeAudienceType
{
    ALL_MEMBERS,
    MEMBERSHIP_PACKAGE,
    EXPIRING_MEMBERS
}

/// <summary>SENDING while recipients are resolved and notified page by page; SENT once every page is delivered.</summary>
[JsonConverter(typeof(CommunityStringEnumConverter<NoticeStatus>))]
public enum NoticeStatus
{
    SENDING,
    SENT
}

[JsonConverter(typeof(CommunityStringEnumConverter<ArticleMediaType>))]
public enum ArticleMediaType
{
    IMAGE,
    FILE,
    VIDEO_LINK
}

[JsonConverter(typeof(CommunityStringEnumConverter<EventFormat>))]
public enum EventFormat
{
    OFFLINE,
    ONLINE
}

[JsonConverter(typeof(CommunityStringEnumConverter<EventStatus>))]
public enum EventStatus
{
    DRAFT,
    PUBLISHED,
    OPEN,
    CLOSED,
    CANCELLED,
    COMPLETED,
    CANCELLING
}

[JsonConverter(typeof(CommunityStringEnumConverter<EventRegistrationStatus>))]
public enum EventRegistrationStatus
{
    PENDING_PAYMENT,
    CONFIRMED,
    CANCELLED,
    WAITLISTED
}

[JsonConverter(typeof(CommunityStringEnumConverter<SurveyStatus>))]
public enum SurveyStatus
{
    DRAFT,
    OPEN,
    CLOSED,
    CANCELLED
}

[JsonConverter(typeof(CommunityStringEnumConverter<SurveyAudienceType>))]
public enum SurveyAudienceType
{
    ALL_MEMBERS,
    MEMBERSHIP_PACKAGE
}

[JsonConverter(typeof(CommunityStringEnumConverter<SurveyQuestionType>))]
public enum SurveyQuestionType
{
    SINGLE_CHOICE,
    MULTIPLE_CHOICE,
    TEXT,
    RATING,
    NUMBER
}

[JsonConverter(typeof(CommunityStringEnumConverter<VotingSessionStatus>))]
public enum VotingSessionStatus
{
    DRAFT,
    OPEN,
    CLOSED,
    CANCELLED
}

[JsonConverter(typeof(CommunityStringEnumConverter<VotingResultVisibility>))]
public enum VotingResultVisibility
{
    INTERNAL_ONLY,
    PUBLISHED_AFTER_CLOSE
}

[JsonConverter(typeof(CommunityStringEnumConverter<AttendanceMethod>))]
public enum AttendanceMethod
{
    QR,
    MANUAL,
    OFFLINE_SYNC
}

[JsonConverter(typeof(CommunityStringEnumConverter<InboxStatus>))]
public enum InboxStatus
{
    PENDING,
    PROCESSED,
    FAILED
}

[JsonConverter(typeof(CommunityStringEnumConverter<OutboxStatus>))]
public enum OutboxStatus
{
    PENDING,
    PUBLISHED,
    FAILED
}
