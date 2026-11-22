using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyLogo;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands.UpdateCompanyLogo;

public sealed class UpdateCompanyLogoCommandHandlerTests
{
    private readonly CompaniesWorld _w = new();
    private readonly FakeDocuments _files = new();

    private Task<CompanyView> Update(string? type, byte[]? bytes) =>
        new UpdateCompanyLogoCommandHandler(new CompanyLogo(_w.Actions(), _w.Store, _files, _w.Actor, _w.Clock))
            .Handle(new(TestData.CompanyId, type, bytes is null ? null : new MemoryStream(bytes)), default);

    [Fact]
    public async Task PngBecomesTheCompanyLogo()
    {
        _w.Store.Seed(TestData.Company());

        var view = await Update("image/png", FakeDocuments.Png);

        Assert.StartsWith("logo-", view.LogoObjectKey);
        Assert.Single(_files.Objects);
        Assert.Equal("LOGO", Assert.Single(_w.Store.Rows<CompanyProfileChange>()).Field);
    }

    [Fact]
    public async Task EmptyContentRemovesLogoAndItsFile()
    {
        _w.Store.Seed(TestData.Company());
        var first = await Update("image/png", FakeDocuments.Png);

        var view = await Update(null, null);

        Assert.Null(view.LogoObjectKey);
        Assert.Equal(first.LogoObjectKey!.Split('#')[0], Assert.Single(_files.Deleted));
    }

    [Fact]
    public async Task OnlyPngOrJpegIsAccepted()
    {
        _w.Store.Seed(TestData.Company());

        await Expect.Failure(() => Update("image/gif", FakeDocuments.Png), "COMPANY_LOGO_TYPE_NOT_ALLOWED");
        Assert.Equal(0, _files.Puts);
    }
}
