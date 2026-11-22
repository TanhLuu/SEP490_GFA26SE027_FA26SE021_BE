using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries.ListTenantApplications;

public sealed class ListTenantApplicationsQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();

    private Task<MembershipPage<MembershipApplicationSummary>> Handle(MembershipApplicationStatus? status = null, string? search = null, int page = 1, int size = 20)
    {
        var display = new MembershipDisplayReaderActions(_store, _clock);
        return new ListTenantApplicationsQueryHandler(display, _actor, new FakeMemberships(_store)).Handle(new(TestData.TenantId, status, search, page, size), default);
    }

    [Fact]
    public async Task ReturnsApplicationsForAssociation()
    {
        TestData.ApprovedBusiness(_store);
        _store.Seed(new MembershipApplication
        {
            ApplicationId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            CompanyId = TestData.CompanyId,
            Status = MembershipApplicationStatus.SUBMITTED,
            SubmittedByAccountId = TestData.AccountId,
            CreatedAt = TestData.Now,
            UpdatedAt = TestData.Now,
            Version = 1
        });

        var result = await Handle();

        Assert.Single(result.Items);
    }

    [Fact]
    public async Task InvalidStatusThrows()
    {
        await Expect.Failure(() => Handle(status: (MembershipApplicationStatus)999), "INVALID_STATUS");
    }

    [Fact]
    public async Task InvalidPageThrows()
    {
        await Expect.Failure(() => Handle(page: 0), "INVALID_PAGINATION");
    }
}
