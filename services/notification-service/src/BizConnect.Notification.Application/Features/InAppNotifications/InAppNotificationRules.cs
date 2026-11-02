using BizConnect.Notification.Application.Common;

namespace BizConnect.Notification.Application.Features.InAppNotifications;

public static class InAppNotificationRules
{
    public const int MaxRecipients = 1000;

    public static void Validate(string producer, InAppNotificationRequest request)
    {
        if (request.EventId == Guid.Empty || request.TenantId == Guid.Empty || request.ObjectId == Guid.Empty ||
            !InAppTopics.Catalog.TryGetValue(request.TopicCode ?? "", out var topic) || topic.Producer != producer ||
            !Text(request.Title, 300) || !Text(request.Body, 2000) ||
            request.ObjectType is not null && (!Text(request.ObjectType, 80) || !request.ObjectType.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_')) ||
            request.ObjectType is null != request.ObjectId is null ||
            request.RecipientAccountIds is null || request.RecipientAccountIds.Count is < 1 or > MaxRecipients ||
            request.RecipientAccountIds.Any(id => id == Guid.Empty) ||
            request.RecipientAccountIds.Distinct().Count() != request.RecipientAccountIds.Count)
            throw new AdminFault(400, "IN_APP_NOTIFICATION_INVALID");
    }

    public static void Page(int page, int pageSize)
    {
        if (page is < 1 or > 10000 || pageSize is < 1 or > 100) throw new AdminFault(400, "INVALID_PAGINATION");
    }

    private static bool Text(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max &&
        !value.Any(c => char.IsControl(c) && c is not '\n');
}
