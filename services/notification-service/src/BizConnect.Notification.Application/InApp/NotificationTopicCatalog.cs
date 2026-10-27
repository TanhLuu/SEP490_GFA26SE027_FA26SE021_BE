namespace BizConnect.Notification.Application.InApp;

// Topic identities are owned by producers; SA edits templates, never creates topic categories.
public static class NotificationTopicCatalog
{
    public static readonly IReadOnlySet<string> Codes=InAppTopics.Catalog.Keys.Concat(new[]{
        "EMAIL_VERIFICATION","PASSWORD_RESET","MEMBERSHIP_INVITATION","ASSOCIATION_ADMIN_WELCOME","ASSOCIATION_STAFF_WELCOME"
    }).ToHashSet(StringComparer.Ordinal);
}
