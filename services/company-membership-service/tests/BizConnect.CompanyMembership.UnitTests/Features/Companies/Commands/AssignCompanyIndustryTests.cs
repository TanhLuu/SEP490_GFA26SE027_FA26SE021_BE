using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands;

// FN-020-02 Assign or remove company industries
public sealed class AssignCompanyIndustryTests
{
    private readonly CompaniesWorld _w = new();

    private Task<CompanyIndustryView> Assign(Guid industry) =>
        new AssignCompanyIndustryCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, industry, new() { Version = _w.Store.Rows<Company>().Single().Version }), default);

    [Fact, UnitCase("FN-020-02", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request; then replay the same request",
        Return = "Expected result and side effects; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN020_02_UTCID01_AssignsIndustryAndAuditsOnlyOnce()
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

    [Fact, UnitCase("FN-020-02", "UTCID02", "A", Pre = "Industry inactive", Input = "Valid request",
        Return = "No assignment or save", Exception = "BusinessException:409")]
    public async Task FN020_02_UTCID02_InactiveIndustryCannotBeAssigned()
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
