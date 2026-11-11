using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiContext.Commands;

// FN-063-01 Create conversation and send assistant question
public sealed class SyncAiContextTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-063-01", "UTCID01", "N", Pre = "One active member of the association", Input = "Sync AI context, page 1 of size 10",
        Return = "1 member snapshot sent (company version 3, membership version 2, eligible); no next page", Exception = "None")]
    public async Task FN063_01_UTCID01_SendsAuthoritativeSnapshotAndFinishesShortPage()
    {
        var member = Seed();
        var source = new FakeProjections(_store);

        var result = await new SyncAiContextCommandHandler(source, source).Handle(new(TestData.TenantId, 1, 10, 1), default);

        Assert.Equal((1, (int? )null), (result.Sent, result.NextPage));
        var sent = Assert.Single(source.Sent);

        Assert.Equal((TestData.TenantId, 3L, 2L, true), (sent.TenantId, sent.CompanyVersion, sent.MembershipVersion, sent.Eligible));
        Assert.Equal(member.MembershipId, sent.MembershipId);
    }

    [Fact, UnitCase("FN-063-01", "UTCID05", "A", Pre = "AI projection endpoint offline", Input = "Sync AI context",
        Return = "Failure propagated for retry; nothing written", Exception = "IOException")]
    public async Task FN063_01_UTCID05_ProjectionFailurePropagatesWithoutSourceWrite()
    {
        Seed();
        var source = new FakeProjections(_store)
        {
            SendFailure = new IOException("AI offline")
        };

        await Assert.ThrowsAsync<IOException>(() => new SyncAiContextCommandHandler(source, source).Handle(new(TestData.TenantId, 1, 10, 1), default));
        Assert.Empty(source.Sent);
        Assert.Equal(0, _store.Saves);
    }

}
