using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyOwnerLookup;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.CompanyOwners.Queries.CompanyOwnerLookup;

public sealed class CompanyOwnerLookupQueryHandlerTests
{
    private readonly FakeOwnerLookup _owners = new();
    private readonly Guid _tenant = Guid.NewGuid();

    private Task<IReadOnlyList<CompanyOwnerRecipient>> Lookup(IReadOnlyList<Guid> companies, string? search = null, Guid? tenant = null) =>
        new CompanyOwnerLookupQueryHandler(_owners).Handle(new(new CompanyOwnerLookupInput(tenant ?? _tenant, companies, search)), default);

    [Fact]
    public async Task ReturnsOwnersWhoCanReceiveMessages()
    {
        var company = Guid.NewGuid();
        _owners.Recipients.Add(new CompanyOwnerRecipient(company, Guid.NewGuid(), "ceo@abc.vn", "Lê Văn C"));

        var result = await Lookup([company], "ceo");

        Assert.Equal("ceo@abc.vn", Assert.Single(result).Email);
        Assert.Equal("ceo", _owners.LastInput!.EmailSearch);
    }

    [Fact]
    public async Task HundredCompaniesAreAccepted()
    {
        await Lookup(Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToArray());

        Assert.Equal(100, _owners.LastInput!.CompanyIds.Count);
    }

    [Fact]
    public Task MoreThanHundredCompaniesAreRejected() =>
        Expect.Failure(() => Lookup(Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray()), "INVALID_OWNER_LOOKUP");

    [Fact]
    public Task NoCompanyIsRejected() => Expect.Failure(() => Lookup([]), "INVALID_OWNER_LOOKUP");

    [Fact]
    public Task DuplicateCompanyIsRejected()
    {
        var company = Guid.NewGuid();

        return Expect.Failure(() => Lookup([company, company]), "INVALID_OWNER_LOOKUP");
    }

    [Fact]
    public Task MissingTenantIsRejected() => Expect.Failure(() => Lookup([Guid.NewGuid()], tenant: Guid.Empty), "INVALID_OWNER_LOOKUP");

    [Theory]
    [InlineData("a")]
    [InlineData("ab\n")]
    public Task InvalidSearchTermIsRejected(string search) => Expect.Failure(() => Lookup([Guid.NewGuid()], search), "INVALID_OWNER_LOOKUP");
}
