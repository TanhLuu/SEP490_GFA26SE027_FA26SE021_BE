using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class NoticeRecipientRules
{
    public static NoticeRecipient Create(AssociationNotice notice, Guid companyId, Guid accountId, DateTimeOffset now)
    {
        ContentRules.Id(companyId);
        ContentRules.Id(accountId);
        return new NoticeRecipient
        {
            NoticeId = notice.NoticeId,
            TenantId = notice.TenantId,
            CompanyId = companyId,
            AccountId = accountId,
            DeliveredAt = now.ToUniversalTime()
        };
    }

    /// <summary>The first opening counts; opening again keeps the original time. Returns whether this call marked it read.</summary>
    public static bool MarkRead(NoticeRecipient recipient, DateTimeOffset now)
    {
        if (recipient.ReadAt is not null)
            return false;
        recipient.ReadAt = now.ToUniversalTime();
        return true;
    }
}
