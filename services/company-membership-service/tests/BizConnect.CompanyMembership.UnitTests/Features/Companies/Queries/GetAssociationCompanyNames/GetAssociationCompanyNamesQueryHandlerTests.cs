using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetAssociationCompanyNames;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries.GetAssociationCompanyNames;

public sealed class GetAssociationCompanyNamesQueryHandlerTests
{
    private readonly CompaniesWorld _world = new();

    private Task<IReadOnlyList<CompanyName>> Handle(Guid tenant, IReadOnlyList<Guid> ids) =>
        new GetAssociationCompanyNamesQueryHandler(_world.Actor, new FakeCompanyDirectory(_world.Store)).Handle(new(tenant, ids), default);

    [Fact]
    public async Task InvoiceReaderOfTheAssociationGetsPayerNames()
    {
        TestData.ApprovedBusiness(_world.Store);

        var result = await Handle(TestData.TenantId, [TestData.CompanyId]);

        Assert.Equal(TestData.CompanyId, Assert.Single(result).CompanyId);
        Assert.Contains("INVOICE_READER_REQUIRED", _world.Actor.Checks);
    }

    [Fact]
    public Task AnotherAssociationIsRejected() =>
        Expect.Failure(() => Handle(Guid.NewGuid(), [TestData.CompanyId]), "INVOICE_READER_REQUIRED");

    [Fact]
    public Task MoreThan100IdsAreRejected() =>
        Expect.Failure(() => Handle(TestData.TenantId, Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray()), "INVALID_COMPANY_IDS");
}
