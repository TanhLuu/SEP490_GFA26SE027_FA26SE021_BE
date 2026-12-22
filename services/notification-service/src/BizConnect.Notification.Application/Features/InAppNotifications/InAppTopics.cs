namespace BizConnect.Notification.Application.Features.InAppNotifications;

/// <summary>In-app topics a producer may raise. Each producer owns a fixed subset; text is rendered by the producer.</summary>
public static class InAppTopics
{
    public const string MembershipJoinDecision = "MEMBERSHIP_JOIN_DECISION";
    public const string MembershipActivated = "MEMBERSHIP_ACTIVATED";
    public const string MembershipRenewalDue = "MEMBERSHIP_RENEWAL_DUE";
    public const string MembershipExpired = "MEMBERSHIP_EXPIRED";
    public const string EventPublished = "EVENT_PUBLISHED";
    public const string MemberEngagementHighRisk = "MEMBER_ENGAGEMENT_HIGH_RISK";

    public static readonly IReadOnlyDictionary<string, (string Name, string Producer)> Catalog =
        new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            ["MEMBERSHIP_STATUS_CHANGED"] = ("Cập nhật tư cách hội viên", "company-membership-service"),
            // Told in the app only (bell and push); invitations are not e-mailed.
            ["MEMBERSHIP_INVITATION"] = ("Lời mời gia nhập hiệp hội", "company-membership-service"),
            [MembershipJoinDecision] = ("Kết quả yêu cầu gia nhập", "company-membership-service"),
            [MembershipActivated] = ("Hội viên được kích hoạt", "company-membership-service"),
            [MembershipRenewalDue] = ("Nhắc gia hạn gói hội viên", "company-membership-service"),
            [MembershipExpired] = ("Gói hội viên đã hết hạn", "company-membership-service"),
            // Platform-level (no tenant): the platform suspended or restored the company itself.
            ["COMPANY_STATUS_CHANGED"] = ("Trạng thái hoạt động của doanh nghiệp", "company-membership-service"),
            // Platform-level: a verification case of the company needs the owner or was decided.
            ["COMPANY_VERIFICATION_UPDATED"] = ("Xác minh hồ sơ doanh nghiệp", "company-membership-service"),
            // Platform-level: the review result of a business registration (e-mail; an approval also in the inbox).
            ["BUSINESS_REGISTRATION_DECIDED"] = ("Kết quả xét duyệt hồ sơ doanh nghiệp", "company-membership-service"),
            [EventPublished] = ("Sự kiện mới của hiệp hội", "community-event-service"),
            ["VOTING_OPENED"] = ("Mời tham gia biểu quyết", "community-event-service"),
            ["VOTING_RESULTS_PUBLISHED"] = ("Đã công bố kết quả biểu quyết", "community-event-service"),
            // A voting session was cancelled (with the association's reason) or reminds members who have not voted yet.
            ["VOTING_UPDATED"] = ("Cập nhật biểu quyết", "community-event-service"),
            // A survey was cancelled (with the association's reason) or reminds members who have not answered yet.
            ["SURVEY_UPDATED"] = ("Cập nhật khảo sát", "community-event-service"),
            ["EVENT_REGISTRATION_UPDATED"] = ("Đăng ký sự kiện đã được cập nhật", "community-event-service"),
            ["SURVEY_OPENED"] = ("Khảo sát mới của hiệp hội", "community-event-service"),
            ["ARTICLE_PUBLISHED"] = ("Tin tức mới của hiệp hội", "community-event-service"),
            // A notice the association wants every chosen member to read; reminders reuse the topic.
            ["ASSOCIATION_NOTICE"] = ("Thông báo của hiệp hội", "community-event-service"),
            [MemberEngagementHighRisk] = ("Hội viên có mức hoạt động thấp", "insights-audit-service"),
            ["PLATFORM_SUBSCRIPTION_RENEWAL_DUE"] = ("Nhắc gia hạn gói nền tảng", "platform-tenant-service"),
            ["TENANT_STATUS_CHANGED"] = ("Trạng thái hoạt động của hiệp hội", "platform-tenant-service"),
            ["SUPPORT_UPDATED"] = ("Yêu cầu hỗ trợ được cập nhật", "platform-tenant-service"),
            ["B2B_CONNECTION_UPDATED"] = ("Lời mời và kết nối doanh nghiệp", "b2b-networking-service"),
            ["B2B_MEETING_UPDATED"] = ("Cập nhật lịch hẹn giao thương", "b2b-networking-service"),
            ["B2B_MESSAGE"] = ("Tin nhắn giao thương mới", "b2b-networking-service"),
            ["B2B_INTRODUCTION"] = ("Lời giới thiệu doanh nghiệp", "b2b-networking-service"),
        };
}

// Topic identities are owned by producers; SA edits templates, never creates topic categories.
public static class NotificationTopicCatalog
{
    public static readonly IReadOnlySet<string> Codes=InAppTopics.Catalog.Keys.Concat(new[]{
        "EMAIL_VERIFICATION","PASSWORD_RESET","ASSOCIATION_ADMIN_WELCOME","ASSOCIATION_STAFF_WELCOME"
    }).ToHashSet(StringComparer.Ordinal);
}
