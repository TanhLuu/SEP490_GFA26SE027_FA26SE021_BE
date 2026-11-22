using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class AssociationNoticeRules
{
    public const int TitleMaximum = 150;
    public const int BodyMaximum = 2000;
    public const int MaxPackages = 50;
    public const int MaxExpiringDays = 90;
    public const int MaxReminders = 3;
    public static readonly TimeSpan ReminderInterval = TimeSpan.FromHours(24);

    /// <summary>
    /// A notice names exactly one audience. Package audiences list 1–50 distinct packages; expiring audiences give 1–90
    /// days. Fields that do not belong to the chosen audience must be empty, so a notice never broadens silently.
    /// </summary>
    public static AssociationNotice Create(Guid tenantId, Guid authorAccountId, string title, string body, NoticePriority priority,
        NoticeAudienceType audience, IReadOnlyCollection<Guid>? packageIds, int? expiringWithinDays, DateTimeOffset now)
    {
        ContentRules.Id(tenantId);
        ContentRules.Id(authorAccountId);
        var cleanTitle = InputValidation.Text(title, TitleMaximum, "title", required: true)!;
        var cleanBody = InputValidation.Text(body, BodyMaximum, "body", required: true, multiline: true)!;
        InputValidation.Require(Enum.IsDefined(priority), "NOTICE_PRIORITY_INVALID", "priority");
        var packages = packageIds?.ToArray() ?? [];
        var validAudience = audience switch
        {
            NoticeAudienceType.ALL_MEMBERS => packages.Length == 0 && expiringWithinDays is null,
            NoticeAudienceType.MEMBERSHIP_PACKAGE => packages.Length is >= 1 and <= MaxPackages && !packages.Contains(Guid.Empty)
                && packages.Distinct().Count() == packages.Length && expiringWithinDays is null,
            NoticeAudienceType.EXPIRING_MEMBERS => packages.Length == 0 && expiringWithinDays is >= 1 and <= MaxExpiringDays,
            _ => false
        };
        InputValidation.Require(validAudience, "NOTICE_AUDIENCE_INVALID", "audienceType");
        return new AssociationNotice
        {
            NoticeId = Guid.NewGuid(),
            TenantId = tenantId,
            Title = cleanTitle,
            Body = cleanBody,
            Priority = priority,
            AudienceType = audience,
            PackageIds = [.. packages],
            ExpiringWithinDays = expiringWithinDays,
            Status = NoticeStatus.SENDING,
            CreatedByAccountId = authorAccountId,
            CreatedAt = now.ToUniversalTime()
        };
    }

    public static void EnsureVersion(AssociationNotice notice, long expected)
    {
        if (expected < 1 || notice.Version != expected)
            throw new ContentStateException();
    }

    /// <summary>One page of recipients was delivered; the counter is kept on the notice for its statistics.</summary>
    public static void AddDelivered(AssociationNotice notice, int recipients)
    {
        if (notice.Status != NoticeStatus.SENDING || recipients < 0)
            throw new ContentStateException();
        notice.RecipientCount = checked(notice.RecipientCount + recipients);
    }

    public static void MarkSent(AssociationNotice notice, DateTimeOffset now)
    {
        if (notice.Status != NoticeStatus.SENDING)
            throw new ContentStateException();
        notice.Status = NoticeStatus.SENT;
        notice.SentAt = now.ToUniversalTime();
    }

    /// <summary>The reason a reminder cannot be sent now, or null. At most three reminders, 24 hours apart, only to unread recipients.</summary>
    public static string? ReminderBlock(AssociationNotice notice, int unread, DateTimeOffset now) =>
        notice.Status != NoticeStatus.SENT ? "NOTICE_NOT_SENT"
        : unread <= 0 ? "NOTICE_NOTHING_TO_REMIND"
        : notice.ReminderCount >= MaxReminders ? "NOTICE_REMINDER_LIMIT"
        : notice.LastRemindedAt is { } last && now - last < ReminderInterval ? "NOTICE_REMINDER_TOO_SOON"
        : null;

    public static void RecordReminder(AssociationNotice notice, int unread, DateTimeOffset now)
    {
        if (ReminderBlock(notice, unread, now) is { } code)
            throw new InputValidationException(code, "notice");
        notice.ReminderCount++;
        notice.LastRemindedAt = now.ToUniversalTime();
    }
}
