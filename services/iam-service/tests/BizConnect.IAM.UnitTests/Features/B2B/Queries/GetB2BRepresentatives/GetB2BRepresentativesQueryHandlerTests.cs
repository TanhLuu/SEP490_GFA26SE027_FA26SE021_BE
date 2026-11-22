using BizConnect.IAM.Application.Features.B2B;
using BizConnect.IAM.Application.Features.B2B.Queries.GetB2BRepresentatives;
using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.B2B.Queries.GetB2BRepresentatives;

public sealed class GetB2BRepresentativesQueryHandlerTests
{
    private sealed class Representation(params Guid[] representatives) : ICompanyRepresentationReader
    {
        public Task<CompanyRepresentation> ReadAsync(Guid company, Guid account, CancellationToken ct) =>
            Task.FromResult(new CompanyRepresentation(company, account, representatives.Contains(account)));
    }

    private readonly FakeOwnerLookup _owners = new();
    private readonly Guid _company = Guid.NewGuid();

    private CompanyOwnerAccount Owner(string email, string status = "ACTIVE") =>
        new(Guid.NewGuid(), email, "Lê Văn " + email[0], null, status, null);

    [Fact]
    public async Task ListsOnlyActiveOwnersWhoRepresentCompany()
    {
        var active = Owner("a@abc.vn");
        var suspended = Owner("b@abc.vn", "SUSPENDED");
        var notRepresenting = Owner("c@abc.vn");
        _owners.Owners[_company] = [active, suspended, notRepresenting];

        var result = await new GetB2BRepresentativesQueryHandler(_owners, new Representation(active.AccountId, suspended.AccountId))
            .Handle(new(_company), default);

        var representative = Assert.Single(result);
        Assert.Equal((active.AccountId, active.DisplayName), (representative.AccountId, representative.DisplayName));
    }

    [Fact]
    public async Task CompanyWithoutOwnerHasNoRepresentative()
    {
        var result = await new GetB2BRepresentativesQueryHandler(_owners, new Representation()).Handle(new(_company), default);

        Assert.Empty(result);
    }
}
