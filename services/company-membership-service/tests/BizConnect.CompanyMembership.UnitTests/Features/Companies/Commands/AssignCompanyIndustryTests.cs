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

    [Fact, UnitCase("FN-020-02", "UTCID01", "N", Pre = "Own company; active industry IT", Input = "Assign the industry, then repeat the request",
        Return = "Industry linked once; one INDUSTRY audit entry; version 4; replay changes nothing", Exception = "None")]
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

    [Fact, UnitCase("FN-020-02", "UTCID03", "A", Pre = "Industry INACTIVE", Input = "Assign it to the company",
        Return = "No link; nothing saved", Exception = "BusinessException 409 INDUSTRY_NOT_ACTIVE")]
    public async Task FN020_02_UTCID03_InactiveIndustryCannotBeAssigned()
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
