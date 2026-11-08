using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class NoticeStore(CommunityEventDbContext db) : INoticeStore, INoticeRecipientStore
{
    public void Add(AssociationNotice notice) => db.AssociationNotices.Add(notice);

    public void ExpectVersion(AssociationNotice notice, long version) => db.Entry(notice).Property(x => x.Version).OriginalValue = version;

    public Task<AssociationNotice?> FindAsync(Guid tenant, Guid notice, CancellationToken ct) =>
        db.AssociationNotices.SingleOrDefaultAsync(x => x.TenantId == tenant && x.NoticeId == notice, ct);

    public async Task<PageResult<AssociationNotice>> ListAsync(Guid tenant, PageRequest page, CancellationToken ct)
    {
        var query = db.AssociationNotices.AsNoTracking().Where(x => x.TenantId == tenant);
        var count = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.NoticeId).Skip(page.Offset).Take(page.PageSize).ToListAsync(ct);
        return new(items, count, page.Page, page.PageSize);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> ReadCountsAsync(Guid tenant, IReadOnlyCollection<Guid> notices, CancellationToken ct)
    {
        if (notices.Count == 0)
            return new Dictionary<Guid, int>();
        return await db.NoticeRecipients.AsNoTracking()
            .Where(x => x.TenantId == tenant && notices.Contains(x.NoticeId) && x.ReadAt != null)
            .GroupBy(x => x.NoticeId).Select(x => new { x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
    }

    public async Task<IReadOnlyList<NoticeOwner>> AddNewAsync(AssociationNotice notice, IReadOnlyList<NoticeOwner> owners, DateTimeOffset now, CancellationToken ct)
    {
        var candidates = owners.DistinctBy(x => x.AccountId).ToArray();
        if (candidates.Length == 0)
            return [];
        var accounts = candidates.Select(x => x.AccountId).ToArray();
        var known = await db.NoticeRecipients.AsNoTracking()
            .Where(x => x.NoticeId == notice.NoticeId && accounts.Contains(x.AccountId)).Select(x => x.AccountId).ToListAsync(ct);
        var added = candidates.Where(x => !known.Contains(x.AccountId)).ToArray();
        db.NoticeRecipients.AddRange(added.Select(x => NoticeRecipientRules.Create(notice, x.CompanyId, x.AccountId, now)));
        return added;
    }

    public Task<int> UnreadCountAsync(Guid tenant, Guid notice, CancellationToken ct) =>
        db.NoticeRecipients.AsNoTracking().CountAsync(x => x.TenantId == tenant && x.NoticeId == notice && x.ReadAt == null, ct);

    public async Task<IReadOnlyList<Guid>> UnreadAccountsAsync(Guid tenant, Guid notice, Guid? after, int take, CancellationToken ct)
    {
        var query = db.NoticeRecipients.AsNoTracking().Where(x => x.TenantId == tenant && x.NoticeId == notice && x.ReadAt == null);
        if (after is { } cursor)
            query = query.Where(x => x.AccountId.CompareTo(cursor) > 0);
        return await query.OrderBy(x => x.AccountId).Take(take).Select(x => x.AccountId).ToListAsync(ct);
    }

    public async Task<PageResult<NoticeRecipient>> RecipientsAsync(Guid tenant, Guid notice, bool unreadOnly, PageRequest page, CancellationToken ct)
    {
        var query = db.NoticeRecipients.AsNoTracking().Where(x => x.TenantId == tenant && x.NoticeId == notice && (!unreadOnly || x.ReadAt == null));
        var count = await query.LongCountAsync(ct);
        // Unread first, then by company, so a manager sees who still needs attention.
        var items = await query.OrderBy(x => x.ReadAt != null).ThenBy(x => x.CompanyId).ThenBy(x => x.AccountId)
            .Skip(page.Offset).Take(page.PageSize).ToListAsync(ct);
        return new(items, count, page.Page, page.PageSize);
    }

    public Task<NoticeRecipient?> FindAsync(Guid tenant, Guid notice, Guid account, CancellationToken ct) =>
        db.NoticeRecipients.SingleOrDefaultAsync(x => x.TenantId == tenant && x.NoticeId == notice && x.AccountId == account, ct);

    public async Task<PageResult<MemberNoticeView>> MemberNoticesAsync(Guid tenant, Guid account, PageRequest page, CancellationToken ct)
    {
        var query = from recipient in db.NoticeRecipients.AsNoTracking()
                    join notice in db.AssociationNotices.AsNoTracking() on recipient.NoticeId equals notice.NoticeId
                    where recipient.TenantId == tenant && recipient.AccountId == account
                    select new { notice, recipient };
        var count = await query.LongCountAsync(ct);
        // Unread important notices stay pinned on top; the rest are newest first.
        var rows = await query.OrderByDescending(x => x.notice.Priority == NoticePriority.IMPORTANT && x.recipient.ReadAt == null)
            .ThenByDescending(x => x.recipient.DeliveredAt).ThenBy(x => x.notice.NoticeId).Skip(page.Offset).Take(page.PageSize).ToListAsync(ct);
        return new(rows.Select(x => View(x.notice, x.recipient)).ToArray(), count, page.Page, page.PageSize);
    }

    public async Task<MemberNoticeView?> MemberNoticeAsync(Guid tenant, Guid account, Guid notice, CancellationToken ct)
    {
        var row = await (from recipient in db.NoticeRecipients.AsNoTracking()
                         join item in db.AssociationNotices.AsNoTracking() on recipient.NoticeId equals item.NoticeId
                         where recipient.TenantId == tenant && recipient.AccountId == account && recipient.NoticeId == notice
                         select new { item, recipient }).SingleOrDefaultAsync(ct);
        return row is null ? null : View(row.item, row.recipient);
    }

    private static MemberNoticeView View(AssociationNotice notice, NoticeRecipient recipient) => new(notice.NoticeId, notice.TenantId, notice.Title,
        notice.Body, notice.Priority, recipient.DeliveredAt, recipient.ReadAt);
}
