using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands.UpdateCompanyProfile;

/// <summary>
/// Owners may change only free profile fields with valid lengths. Legal identity values remain controlled by the verification flow.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateCompanyProfileCommandHandlerTests
{
    private readonly CompaniesWorld _w = new();

    private Task<CompanyView> Update(long version = 3, string description = "Updated company description") =>
        new UpdateCompanyProfileCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, new() { Version = version, Description = description }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task UpdatesFreeFieldsAndRecordsAudit()
    {
        _w.Store.Seed(TestData.Company());

        var result = await Update();

        Assert.Equal(("Updated company description", "Hoa Binh Trading Company", 4L), (result.Description, result.LegalName, result.Version));
        Assert.Equal("DESCRIPTION", Assert.Single(_w.Store.Rows<CompanyProfileChange>()).Field);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OtherOwnerCannotEdit()
    {
        _w.Store.Seed(TestData.Company());
        _w.Actor.Company = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Update());

        Assert.Equal(403, error.Status);
        Assert.Equal(0, _w.Store.Saves);
        Assert.Empty(_w.Store.Added);
    }
}
