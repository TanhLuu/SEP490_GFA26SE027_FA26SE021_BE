using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries.ListVerifiedCompanies;

public sealed class ListVerifiedCompaniesQueryHandlerTests
{
    private readonly CompaniesWorld _world = new();

    private Task<AdminCompanyPage> Handle(CompanyStatus? status = null, string? search = null, int page = 1, int size = 20) =>
        new ListVerifiedCompaniesQueryHandler(_world.Actor, new FakeCompanyDirectory(_world.Store))
            .Handle(new(status, search, page, size), default);

    [Fact]
    public async Task ReturnsVerifiedCompanies()
    {
        TestData.ApprovedBusiness(_world.Store);

        var result = await Handle();

        Assert.Single(result.Items);
    }

    [Fact]
    public async Task PendingVerificationStatusThrows()
    {
        await Expect.Failure(() => Handle(status: CompanyStatus.PENDING_VERIFICATION), "INVALID_STATUS");
    }

    [Fact]
    public async Task InvalidPageThrows()
    {
        await Expect.Failure(() => Handle(page: 0), "INVALID_PAGINATION");
    }
}
