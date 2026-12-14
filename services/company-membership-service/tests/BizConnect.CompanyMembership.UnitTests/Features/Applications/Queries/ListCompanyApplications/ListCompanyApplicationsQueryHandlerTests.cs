using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries.ListCompanyApplications;

public sealed class ListCompanyApplicationsQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();

    private Task<MembershipPage<MembershipApplicationSummary>> Handle(int page = 1, int size = 20) =>
        new ListCompanyApplicationsQueryHandler(_store, _actor, new TestClock()).Handle(new(TestData.CompanyId, null, page, size), default);

    [Fact]
    public async Task ReturnsCompanyApplications()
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
    public async Task InvalidPageThrows()
    {
        await Expect.Failure(() => Handle(page: 0), "INVALID_PAGINATION");
    }
}
