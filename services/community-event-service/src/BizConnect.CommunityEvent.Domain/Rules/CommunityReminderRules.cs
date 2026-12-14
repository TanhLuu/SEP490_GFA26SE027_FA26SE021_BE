namespace BizConnect.CommunityEvent.Domain.Rules;

/// <summary>Reminders go out once, one day before an event starts or before voting or a survey closes. A window shorter
/// than a day gets none: its opening notice is recent enough.</summary>
public static class CommunityReminderRules
{
    public static readonly TimeSpan Lead = TimeSpan.FromDays(1);

    public static bool Due(DateTimeOffset? sentAt, DateTimeOffset? startedAt, DateTimeOffset at, DateTimeOffset now) =>
        sentAt is null && now >= at - Lead && now < at && (startedAt is null || startedAt < at - Lead);
}
