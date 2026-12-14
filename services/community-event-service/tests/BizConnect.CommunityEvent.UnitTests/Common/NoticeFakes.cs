using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.UnitTests.Common;
internal static class NoticeData
{
    public static AssociationNotice Notice(NoticePriority priority = NoticePriority.NORMAL, NoticeAudienceType audience = NoticeAudienceType.ALL_MEMBERS,
        IReadOnlyCollection<Guid>? packages = null, int? days = null) =>
        AssociationNoticeRules.Create(TestData.Tenant, TestData.Account, "Dời đại hội", "Đại hội thường niên dời sang thứ Sáu.", priority, audience, packages, days, TestData.Now);

    public static NoticeOwner Owner(int index) => new(new($"00000000-0000-0000-0001-{index:D12}"), new($"00000000-0000-0000-0002-{index:D12}"));
}

/// <summary>In-memory notices and recipients; <see cref="Save"/> stands in for the unit of work (version + 1).</summary>
internal sealed class NoticeStore : INoticeStore, INoticeRecipientStore, INoticeDeliveryStore
{
    public List<AssociationNotice> Notices { get; } = [];
    public List<NoticeRecipient> Recipients { get; } = [];
    public List<OutboxMessage> Messages { get; } = [];
    public long? ExpectedVersion { get; private set; }

    public AssociationNotice Seed(AssociationNotice notice, NoticeStatus status = NoticeStatus.SENDING, params NoticeOwner[] owners)
    {
        notice.Version = 1;
        notice.Status = status;
        Notices.Add(notice);
        foreach (var owner in owners)
            Recipients.Add(NoticeRecipientRules.Create(notice, owner.CompanyId, owner.AccountId, TestData.Now));
        notice.RecipientCount = owners.Length;
        return notice;
    }

    public void Save()
    {
        foreach (var notice in Notices)
            notice.Version++;
    }

    public void Add(AssociationNotice notice) => Notices.Add(notice);
    public void ExpectVersion(AssociationNotice notice, long version) => ExpectedVersion = version;
    public Task<AssociationNotice?> FindAsync(Guid tenant, Guid notice, CancellationToken ct) =>
        Task.FromResult(Notices.SingleOrDefault(x => x.TenantId == tenant && x.NoticeId == notice));
    public Task<PageResult<AssociationNotice>> ListAsync(Guid tenant, PageRequest page, CancellationToken ct)
    {
        var items = Notices.Where(x => x.TenantId == tenant).OrderByDescending(x => x.CreatedAt).ToArray();
        return Task.FromResult(new PageResult<AssociationNotice>(items.Skip(page.Offset).Take(page.PageSize).ToArray(), items.Length, page.Page, page.PageSize));
    }
    public Task<IReadOnlyDictionary<Guid, int>> ReadCountsAsync(Guid tenant, IReadOnlyCollection<Guid> notices, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(Recipients.Where(x => notices.Contains(x.NoticeId) && x.ReadAt != null)
            .GroupBy(x => x.NoticeId).ToDictionary(x => x.Key, x => x.Count()));

    public Task<IReadOnlyList<NoticeOwner>> AddNewAsync(AssociationNotice notice, IReadOnlyList<NoticeOwner> owners, DateTimeOffset now, CancellationToken ct)
    {
        var added = owners.DistinctBy(x => x.AccountId).Where(x => !Recipients.Any(r => r.NoticeId == notice.NoticeId && r.AccountId == x.AccountId)).ToArray();
        Recipients.AddRange(added.Select(x => NoticeRecipientRules.Create(notice, x.CompanyId, x.AccountId, now)));
        return Task.FromResult<IReadOnlyList<NoticeOwner>>(added);
    }
    public Task<int> UnreadCountAsync(Guid tenant, Guid notice, CancellationToken ct) =>
        Task.FromResult(Recipients.Count(x => x.NoticeId == notice && x.ReadAt == null));
    public Task<IReadOnlyList<Guid>> UnreadAccountsAsync(Guid tenant, Guid notice, Guid? after, int take, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(Recipients.Where(x => x.NoticeId == notice && x.ReadAt == null && (after is null || x.AccountId.CompareTo(after.Value) > 0))
            .OrderBy(x => x.AccountId).Take(take).Select(x => x.AccountId).ToArray());
    public Task<PageResult<NoticeRecipient>> RecipientsAsync(Guid tenant, Guid notice, bool unreadOnly, PageRequest page, CancellationToken ct)
    {
        var items = Recipients.Where(x => x.NoticeId == notice && (!unreadOnly || x.ReadAt == null)).ToArray();
        return Task.FromResult(new PageResult<NoticeRecipient>(items.Skip(page.Offset).Take(page.PageSize).ToArray(), items.Length, page.Page, page.PageSize));
    }
    public Task<NoticeRecipient?> FindAsync(Guid tenant, Guid notice, Guid account, CancellationToken ct) =>
        Task.FromResult(Recipients.SingleOrDefault(x => x.TenantId == tenant && x.NoticeId == notice && x.AccountId == account));
    public Task<PageResult<MemberNoticeView>> MemberNoticesAsync(Guid tenant, Guid account, PageRequest page, CancellationToken ct)
    {
        var items = Recipients.Where(x => x.TenantId == tenant && x.AccountId == account).Join(Notices, r => r.NoticeId, n => n.NoticeId, View)
            .OrderByDescending(x => x.Priority == NoticePriority.IMPORTANT && x.ReadAt == null).ThenByDescending(x => x.DeliveredAt).ToArray();
        return Task.FromResult(new PageResult<MemberNoticeView>(items, items.Length, page.Page, page.PageSize));
    }
    public Task<MemberNoticeView?> MemberNoticeAsync(Guid tenant, Guid account, Guid notice, CancellationToken ct) =>
        Task.FromResult(Recipients.Where(x => x.TenantId == tenant && x.AccountId == account && x.NoticeId == notice)
            .Join(Notices, r => r.NoticeId, n => n.NoticeId, View).SingleOrDefault());

    public Task<T> WithNoticeDeliveryAsync<T>(DateTimeOffset now, Func<OutboxMessage?, Task<T>> work, CancellationToken ct) =>
        work(Messages.FirstOrDefault(m => m.EventType is NoticeMessages.Sent or NoticeMessages.Reminder &&
            (m.Status == OutboxStatus.PENDING || m.Status == OutboxStatus.FAILED && m.NextAttemptAt <= now)));

    private static MemberNoticeView View(NoticeRecipient r, AssociationNotice n) => new(n.NoticeId, n.TenantId, n.Title, n.Body, n.Priority, r.DeliveredAt, r.ReadAt);
}

/// <summary>Audience pages served in order; <see cref="Failure"/> makes the directory unavailable.</summary>
internal sealed class NoticeAudience : INoticeAudienceDirectory, IMemberOwnerDirectory
{
    public List<NoticeAudiencePage> Pages { get; } = [];
    public List<int> Requested { get; } = [];
    public List<Guid?> RequestedAfter { get; } = [];
    public Exception? Failure { get; set; }
    public int? MemberCount { get; set; } = 40;
    public Task<NoticeAudiencePage> PageAsync(AssociationNotice notice, int page, Guid? after, CancellationToken ct)
    {
        Requested.Add(page);
        RequestedAfter.Add(after);
        return Failure is not null ? Task.FromException<NoticeAudiencePage>(Failure) : Task.FromResult(Pages[page - 1]);
    }
    public Task<int?> CountAsync(Guid tenant, CancellationToken ct) => Task.FromResult(MemberCount);
}

internal sealed class NoticeClient : INoticeDeliveryClient
{
    public List<(Guid Batch, string Title, string Body, IReadOnlyList<Guid> Accounts)> Sent { get; } = [];
    public Exception? Failure { get; set; }
    public Task NotifyAsync(Guid tenant, Guid notice, Guid batch, string title, string body, IReadOnlyList<Guid> accounts, CancellationToken ct)
    {
        if (Failure is not null)
            return Task.FromException(Failure);
        Sent.Add((batch, title, body, accounts));
        return Task.CompletedTask;
    }
}
