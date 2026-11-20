using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyRepresentative;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.CompanyOwners.Queries.CompanyRepresentative;

public sealed class CompanyRepresentativeQueryHandlerTests
{
    private readonly FakeOwnerLookup _owners = new();
    private readonly Guid _company = Guid.NewGuid();

    private Task<CompanyRepresentativeName> Representative(Guid? company = null) =>
        new CompanyRepresentativeQueryHandler(_owners).Handle(new(company ?? _company), default);

    private static CompanyOwnerAccount Owner(string name) => new(Guid.NewGuid(), $"{Guid.NewGuid():N}@abc.vn", name, null, "ACTIVE", null);

    [Fact]
    public async Task SingleOwnerIsNamed()
    {
        _owners.Owners[_company] = [Owner("Lê Văn C")];

        Assert.Equal("Lê Văn C", (await Representative()).DisplayName);
    }

    [Fact]
    public async Task SeveralOwnersAreNotGuessed()
    {
        _owners.Owners[_company] = [Owner("Lê Văn C"), Owner("Phạm Thị D")];

        Assert.Null((await Representative()).DisplayName);
    }

    [Fact]
    public async Task CompanyWithoutOwnerHasNoName() => Assert.Null((await Representative()).DisplayName);

    [Fact]
    public Task EmptyCompanyIdIsRejected() => Expect.Failure(() => Representative(Guid.Empty), "INVALID_COMPANY_ID");
}
