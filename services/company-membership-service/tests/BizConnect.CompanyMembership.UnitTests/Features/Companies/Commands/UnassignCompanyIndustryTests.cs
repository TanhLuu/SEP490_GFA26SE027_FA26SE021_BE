using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands;

// FN-020-02 Assign or remove company industries
public sealed class UnassignCompanyIndustryTests
{
    private readonly CompaniesWorld _w = new();

    private Task<bool> Unassign(Guid industry) =>
        new UnassignCompanyIndustryCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, industry, new() { Version = _w.Store.Rows<Company>().Single().Version }), default);

    [Fact, UnitCase("FN-020-02", "UTCID02", "N", Pre = "Own company linked to industry IT", Input = "Remove the industry",
        Return = "Link removed; INDUSTRY audit entry; version 4", Exception = "None")]
    public async Task FN020_02_UTCID02_UpdatesAssignmentAndAudit()
    {
        _w.Store.Seed(TestData.Company());
        var industry = _w.Store.Seed(TestData.Industry());
        _w.Store.Seed(new CompanyIndustry { CompanyId = TestData.CompanyId, IndustryId = industry.IndustryId });

        var result = await Unassign(industry.IndustryId);

        Assert.True(result);
        Assert.Empty(_w.Store.Rows<CompanyIndustry>());
        Assert.Equal("INDUSTRY", Assert.Single(_w.Store.Rows<CompanyProfileChange>()).Field);
        Assert.Equal(4, _w.Store.Rows<Company>().Single().Version);
    }

    [Fact, UnitCase("FN-020-02", "UTCID04", "A", Pre = "Caller owns another company", Input = "Remove this company's industry",
        Return = "Link kept; nothing removed", Exception = "BusinessException 403")]
    public async Task FN020_02_UTCID04_OtherOwnerCannotRemoveAssignment()
    {
        _w.Store.Seed(TestData.Company());
        var industry = _w.Store.Seed(TestData.Industry());
        _w.Store.Seed(new CompanyIndustry { CompanyId = TestData.CompanyId, IndustryId = industry.IndustryId });
        _w.Actor.Company = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Unassign(industry.IndustryId));

        Assert.Equal(403, error.Status);
        Assert.Single(_w.Store.Rows<CompanyIndustry>());
        Assert.Empty(_w.Store.Removed);
    }
}
