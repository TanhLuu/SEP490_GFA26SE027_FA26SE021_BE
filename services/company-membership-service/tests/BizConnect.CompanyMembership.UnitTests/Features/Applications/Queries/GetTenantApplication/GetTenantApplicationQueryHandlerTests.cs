using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries.GetTenantApplication;

public sealed class GetTenantApplicationQueryHandlerTests
{
    private readonly MembershipApplicationWorld _w = new();

    [Fact]
    public async Task AssociationCannotSeeTheDossierOfAWithdrawnRequest()
    {
        var row = _w.Seed(MembershipApplicationStatus.WITHDRAWN);

        var result = await new GetTenantApplicationQueryHandler(_w.Actions()).Handle(new(TestData.TenantId, row.ApplicationId), default);

        Assert.Equal(row.ApplicationId, result.Application.ApplicationId);
        Assert.Null(result.ApprovedBusinessRegistration);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task TheAssociationSeesThatTheCompanyLeftWhileSuspended()
    {
        var row = _w.Seed();
        var member = _w.Store.Seed(new Domain.Entities.Membership { MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = TestData.CompanyId,
            Status = MembershipStatus.CANCELLED, CreatedAt = TestData.Now.AddDays(-200), UpdatedAt = TestData.Now.AddDays(-10), Version = 5 });
        _w.Store.Seed(new Domain.Entities.MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = member.MembershipId, EventType = "SUSPENDED",
            FromStatus = MembershipStatus.ACTIVE, ToStatus = MembershipStatus.SUSPENDED, Reason = "Chưa nộp phí quý 3", OccurredAt = TestData.Now.AddDays(-30) });
        _w.Store.Seed(new Domain.Entities.MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = member.MembershipId, EventType = "LEFT",
            FromStatus = MembershipStatus.SUSPENDED, ToStatus = MembershipStatus.CANCELLED, OccurredAt = TestData.Now.AddDays(-10) });

        var prior = (await new GetTenantApplicationQueryHandler(_w.Actions()).Handle(new(TestData.TenantId, row.ApplicationId), default)).PriorMembership;

        Assert.NotNull(prior);
        Assert.Equal(("LEFT", TestData.Now.AddDays(-10), "Chưa nộp phí quý 3", TestData.Now.AddDays(-30)), (prior!.Ending, prior.EndedAt, prior.SuspensionReason, prior.SuspendedAt!.Value));
    }

    [Fact]
    public async Task AFirstRequestHasNoPriorMembership()
    {
        var row = _w.Seed();

        Assert.Null((await new GetTenantApplicationQueryHandler(_w.Actions()).Handle(new(TestData.TenantId, row.ApplicationId), default)).PriorMembership);
    }
}
