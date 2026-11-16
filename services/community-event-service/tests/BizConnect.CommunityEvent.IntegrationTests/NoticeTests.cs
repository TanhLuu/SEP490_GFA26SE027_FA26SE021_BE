using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

// Feature 3 "Association notices" of the Test Report.
public sealed class NoticeTests(CommunityDatabase fixture) : IClassFixture<CommunityDatabase>
{
    private static readonly DateTimeOffset Now = new(2026, 11, 7, 3, 0, 0, TimeSpan.Zero);
    private static NoticeOwner Owner(int i) => new(new($"00000000-0000-0000-0001-{i:D12}"), new($"00000000-0000-0000-0002-{i:D12}"));

    [Fact(DisplayName = "IT-COMMUNITY-003: Notice recipients are fixed once; a retried page adds nobody; read and unread counts come from PostgreSQL")]
    public async Task IT_COMMUNITY_003_RecipientsFixedAndCounted()
    {
        var tenant = Guid.NewGuid();
        var notice = AssociationNoticeRules.Create(tenant, Guid.NewGuid(), "Dời đại hội", "Nội dung", NoticePriority.IMPORTANT, NoticeAudienceType.ALL_MEMBERS, null, null, Now);
        await using (var db = fixture.Open())
        {
            var store = new NoticeStore(db);
            store.Add(notice);
            Assert.Equal(3, (await store.AddNewAsync(notice, [Owner(1), Owner(2), Owner(3)], Now, default)).Count);
            await db.SaveChangesAsync();
            // A retried page adds nobody twice.
            Assert.Empty(await store.AddNewAsync(notice, [Owner(1), Owner(2)], Now, default));
        }
        await using (var db = fixture.Open())
        {
            var store = new NoticeStore(db);
            var recipient = await store.FindAsync(tenant, notice.NoticeId, Owner(2).AccountId, default);
            NoticeRecipientRules.MarkRead(recipient!, Now.AddHours(1));
            await db.SaveChangesAsync();
        }
        await using (var db = fixture.Open())
        {
            var store = new NoticeStore(db);
            Assert.Equal(1, (await store.ReadCountsAsync(tenant, [notice.NoticeId], default))[notice.NoticeId]);
            Assert.Equal(2, await store.UnreadCountAsync(tenant, notice.NoticeId, default));
            var first = await store.UnreadAccountsAsync(tenant, notice.NoticeId, null, 1, default);
            var next = await store.UnreadAccountsAsync(tenant, notice.NoticeId, first[0], 10, default);
            Assert.Equal([Owner(1).AccountId, Owner(3).AccountId], first.Concat(next));
            var unread = await store.RecipientsAsync(tenant, notice.NoticeId, true, new PageRequest(1, 20), default);
            Assert.Equal(2, unread.TotalCount);
        }
    }

    [Fact(DisplayName = "IT-COMMUNITY-004: A member sees only own notices, important first; a notice with mixed audiences is refused")]
    public async Task IT_COMMUNITY_004_MemberSeesOwnNotices()
    {
        var tenant = Guid.NewGuid();
        var normal = AssociationNoticeRules.Create(tenant, Guid.NewGuid(), "Bản tin", "Nội dung", NoticePriority.NORMAL, NoticeAudienceType.ALL_MEMBERS, null, null, Now);
        var important = AssociationNoticeRules.Create(tenant, Guid.NewGuid(), "Hạn hội phí", "Nội dung", NoticePriority.IMPORTANT, NoticeAudienceType.ALL_MEMBERS, null, null, Now.AddMinutes(-5));
        await using (var db = fixture.Open())
        {
            var store = new NoticeStore(db);
            store.Add(normal);
            store.Add(important);
            await store.AddNewAsync(normal, [Owner(1)], Now, default);
            await store.AddNewAsync(important, [Owner(1), Owner(2)], Now.AddMinutes(-5), default);
            await db.SaveChangesAsync();
        }
        await using (var db = fixture.Open())
        {
            var store = new NoticeStore(db);
            var mine = await store.MemberNoticesAsync(tenant, Owner(1).AccountId, new PageRequest(1, 20), default);
            Assert.Equal([important.NoticeId, normal.NoticeId], mine.Items.Select(x => x.NoticeId));
            Assert.Null(await store.MemberNoticeAsync(tenant, Owner(2).AccountId, normal.NoticeId, default));
        }
        await using (var db = fixture.Open())
        {
            var mixed = AssociationNoticeRules.Create(tenant, Guid.NewGuid(), "Sai", "Nội dung", NoticePriority.NORMAL, NoticeAudienceType.ALL_MEMBERS, null, null, Now);
            mixed.PackageIds.Add(Guid.NewGuid());
            db.AssociationNotices.Add(mixed);
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        }
    }
}
