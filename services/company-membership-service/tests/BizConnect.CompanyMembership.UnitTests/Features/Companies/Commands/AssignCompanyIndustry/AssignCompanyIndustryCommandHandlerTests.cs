using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands.AssignCompanyIndustry;

public sealed class AssignCompanyIndustryCommandHandlerTests
{
    private readonly CompaniesWorld _w = new();

    private Task<CompanyIndustryView> Assign(Guid industry) =>
        new AssignCompanyIndustryCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, industry, new() { Version = _w.Store.Rows<Company>().Single().Version }), default);

    [Fact]
    public async Task AssignsIndustryAndAuditsOnlyOnce()
    {
        _w.Store.Seed(TestData.Company());
        var industry = _w.Store.Seed(TestData.Industry());

        var result = await Assign(industry.IndustryId);

        Assert.Equal((TestData.CompanyId, industry.IndustryId), (result.CompanyId, result.IndustryId));
        Assert.Single(_w.Store.Rows<CompanyIndustry>());
        Assert.Equal("INDUSTRY", Assert.Single(_w.Store.Rows<CompanyProfileChange>()).Field);
        Assert.Equal(4, _w.Store.Rows<Company>().Single().Version);

        await Assign(industry.IndustryId);

        Assert.Single(_w.Store.Rows<CompanyIndustry>());
        Assert.Single(_w.Store.Rows<CompanyProfileChange>());
    }

    [Fact]
    public async Task InactiveIndustryCannotBeAssigned()
    {
        _w.Store.Seed(TestData.Company());
        var industry = TestData.Industry();
        industry.Status = ActiveStatus.INACTIVE;
        _w.Store.Seed(industry);

        await Expect.Failure(() => Assign(industry.IndustryId), "INDUSTRY_NOT_ACTIVE");
        Assert.Empty(_w.Store.Rows<CompanyIndustry>());
        Assert.Equal(0, _w.Store.Saves);
    }

}
