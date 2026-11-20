using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiContext.Commands.SyncAiContext;

public sealed class SyncAiContextCommandHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact]
    public async Task SendsAuthoritativeSnapshotAndFinishesShortPage()
    {
        var member = Seed();
        var source = new FakeProjections(_store);

        var result = await new SyncAiContextCommandHandler(source, source).Handle(new(TestData.TenantId, 1, 10, 1), default);

        Assert.Equal((1, (int? )null), (result.Sent, result.NextPage));
        var sent = Assert.Single(source.Sent);

        Assert.Equal((TestData.TenantId, 3L, 2L, true), (sent.TenantId, sent.CompanyVersion, sent.MembershipVersion, sent.Eligible));
        Assert.Equal(member.MembershipId, sent.MembershipId);
    }

    [Fact]
    public async Task ProjectionFailurePropagatesWithoutSourceWrite()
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
