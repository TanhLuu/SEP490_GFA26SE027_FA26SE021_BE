using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyLogo;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyLogo;
using BizConnect.CompanyMembership.Application.Features.Documents;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries.GetCompanyLogo;

public sealed class GetCompanyLogoQueryHandlerTests
{
    private readonly CompaniesWorld _w = new();
    private readonly FakeDocuments _files = new();

    private CompanyLogo Logo() => new(_w.Actions(), _w.Store, _files, _w.Actor, _w.Clock);

    private Task<DocumentDownload?> Read() => new GetCompanyLogoQueryHandler(Logo()).Handle(new(TestData.CompanyId), default);

    private async Task UploadPng() =>
        await new UpdateCompanyLogoCommandHandler(Logo()).Handle(new(TestData.CompanyId, "image/png", new MemoryStream(FakeDocuments.Png)), default);

    [Fact]
    public async Task ActiveCompanyLogoIsServed()
    {
        _w.Store.Seed(TestData.Company());
        await UploadPng();

        var file = await Read();

        Assert.Equal(("image/png", FakeDocuments.Png.Length), (file!.ContentType, file.Bytes.Length));
    }

    [Fact]
    public async Task CompanyWithoutLogoHasNone()
    {
        _w.Store.Seed(TestData.Company());

        Assert.Null(await Read());
    }

    [Fact]
    public async Task SuspendedCompanyLogoIsHidden()
    {
        var company = _w.Store.Seed(TestData.Company());
        await UploadPng();
        company.Status = CompanyStatus.SUSPENDED;

        Assert.Null(await Read());
    }
}
