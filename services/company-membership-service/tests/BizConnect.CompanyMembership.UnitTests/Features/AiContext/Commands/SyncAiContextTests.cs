using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiContext.Commands;

// FN-031-05 Synchronize company and membership AI context
public sealed class SyncAiContextTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-031-05", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_05_UTCID01_SendsAuthoritativeSnapshotAndFinishesShortPage()
    {
        var member = Seed();
        var source = new FakeProjections(_store);

        var result = await new SyncAiContextCommandHandler(source, source).Handle(new(TestData.TenantId, 1, 10, 1), default);

        Assert.Equal((1, (int? )null), (result.Sent, result.NextPage));
        var sent = Assert.Single(source.Sent);

        Assert.Equal((TestData.TenantId, 3L, 2L, true), (sent.TenantId, sent.CompanyVersion, sent.MembershipVersion, sent.Eligible));
        Assert.Equal(member.MembershipId, sent.MembershipId);
    }

    [Fact, UnitCase("FN-031-05", "UTCID02", "N", Pre = "Valid stored state", Input = "One page of size one",
        Return = "Continuation page 2", Exception = "None")]
    public async Task FN031_05_UTCID02_BoundedFullPageReturnsContinuation()
    {
        Seed();
        var source = new FakeProjections(_store);

        var result = await new SyncAiContextCommandHandler(source, source).Handle(new(TestData.TenantId, 1, 1, 1), default);

        Assert.Equal((1, 2), (result.Sent, result.NextPage));
        Assert.Single(source.Pages);
    }

    [Fact, UnitCase("FN-031-05", "UTCID03", "A", Pre = "AI projection endpoint offline", Input = "Valid request",
        Return = "Failure propagated for retry", Exception = "IOException")]
    public async Task FN031_05_UTCID03_ProjectionFailurePropagatesWithoutSourceWrite()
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

    [Fact, UnitCase("FN-031-05", "UTCID04", "N", Pre = "Membership suspended", Input = "Valid request",
        Return = "Negative eligibility without profile content", Exception = "None")]
    public async Task FN031_05_UTCID04_InactiveMemberSnapshotRedactsProfile()
    {
        Seed(MembershipStatus.SUSPENDED);
        var source = new FakeProjections(_store);

        await new SyncAiContextCommandHandler(source, source).Handle(new(TestData.TenantId, 1, 10, 1), default);
        var sent = Assert.Single(source.Sent);

        Assert.False(sent.Eligible);
        Assert.Null(sent.DisplayName);
        Assert.Null(sent.Description);
        Assert.Empty(sent.Industries);
    }
}
