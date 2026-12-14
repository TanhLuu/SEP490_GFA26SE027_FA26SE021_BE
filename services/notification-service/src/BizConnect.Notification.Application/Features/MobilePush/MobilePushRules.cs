using BizConnect.Notification.Application.Common;

namespace BizConnect.Notification.Application.Features.MobilePush;

/// <summary>Android channels, one per kind of notification, so people can mute a kind in system settings.
/// The mobile app creates the same ids; "bizconnect_activity" stays the general channel older builds know.</summary>
public static class PushChannels
{
    public const string Messages = "bizconnect_messages";
    public const string Connections = "bizconnect_connections";
    public const string Meetings = "bizconnect_meetings";
    public const string Membership = "bizconnect_membership";
    public const string Community = "bizconnect_community";
    public const string General = "bizconnect_activity";
}
public static class MobilePushRules
{
    public static void Validate(Guid account, RegisterPushDeviceRequest request)
    {
        if (account == Guid.Empty || request.PreviousDeviceId == Guid.Empty || request.InstallationId is not {Length: >= 20 and <= 200} ||
            request.InstallationId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ':' and not '_' and not '-' and not '.'))
            throw new AdminFault(400, "INVALID_PUSH_DEVICE");
    }
    public const string FallbackTitle = "BizConnect";
    public const string FallbackBody = "Bạn có thông báo mới. Mở ứng dụng để xem.";

    public static string ChannelFor(string? topicCode) => topicCode switch
    {
        "B2B_MESSAGE" => PushChannels.Messages,
        "B2B_CONNECTION_UPDATED" or "B2B_INTRODUCTION" => PushChannels.Connections,
        "B2B_MEETING_UPDATED" => PushChannels.Meetings,
        { } code when code.StartsWith("MEMBERSHIP_", StringComparison.Ordinal) => PushChannels.Membership,
        "EVENT_PUBLISHED" or "EVENT_REGISTRATION_UPDATED" or "VOTING_OPENED" or "VOTING_RESULTS_PUBLISHED" or "VOTING_UPDATED"
            or "SURVEY_OPENED" or "SURVEY_UPDATED" or "ARTICLE_PUBLISHED" or "ASSOCIATION_NOTICE" => PushChannels.Community,
        _ => PushChannels.General,
    };

    /// <summary>The push repeats the in-app wording, which producers already write without private business detail.</summary>
    public static PushContent Content(string? topicCode, string? title, string? body) => new(
        Clip(title, 100) ?? FallbackTitle,
        Clip(body, 240) ?? FallbackBody,
        ChannelFor(topicCode));

    private static string? Clip(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        return text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";
    }

    public static bool Eligible(Guid deviceAccount, Guid recipientAccount, bool activeAndroid, bool unread,
        DateTimeOffset lastSeen, DateTimeOffset now) =>
        deviceAccount != Guid.Empty && deviceAccount == recipientAccount && activeAndroid && unread && lastSeen.AddDays(90) >= now;
}
