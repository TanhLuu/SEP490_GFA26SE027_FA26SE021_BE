using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands;

// FN-020-01 View and edit company profile
public sealed class UpdateCompanyProfileTests
{
    private readonly CompaniesWorld _w = new();

    private Task<CompanyView> Update(long version = 3, string description = "Updated company description") =>
        new UpdateCompanyProfileCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, new() { Version = version, Description = description }), default);

    [Fact, UnitCase("FN-020-01", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN020_01_UTCID01_UpdatesFreeFieldsAndRecordsAudit()
    {
        _w.Store.Seed(TestData.Company());

        var result = await Update();

        Assert.Equal(("Updated company description", "Hoa Binh Trading Company", 4L), (result.Description, result.LegalName, result.Version));
        Assert.Equal("DESCRIPTION", Assert.Single(_w.Store.Rows<CompanyProfileChange>()).Field);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-020-01", "UTCID02", "A", Pre = "Caller owns another company", Input = "Valid request",
        Return = "No edit or audit", Exception = "BusinessException:403")]
    public async Task FN020_01_UTCID02_OtherOwnerCannotEdit()
    {
        _w.Store.Seed(TestData.Company());
        _w.Actor.Company = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Update());

        Assert.Equal(403, error.Status);
        Assert.Equal(0, _w.Store.Saves);
        Assert.Empty(_w.Store.Added);
    }

    [Fact, UnitCase("FN-020-01", "UTCID03", "A", Pre = "Valid stored state", Input = "Version 2; stored version 3",
        Return = "No overwrite", Exception = "BusinessException:409")]
    public async Task FN020_01_UTCID03_StaleVersionCannotOverwriteProfile()
    {
        _w.Store.Seed(TestData.Company());

        await Expect.Failure(() => Update(2), "CONCURRENCY_CONFLICT");
        Assert.Equal("Business services", _w.Store.Rows<Company>().Single().Description);
        Assert.Equal(0, _w.Store.Saves);
    }
}
