using BizConnect.IAM.Application.Features.B2B;
using BizConnect.IAM.Application.Integration;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class B2BRepresentativesTests
{
    [Fact]
    public async Task OnlyActiveCurrentlyVerifiedOwnersAreReturnedWithoutContactDetails()
    {
        var company = Guid.NewGuid(); var active = Guid.NewGuid(); var revoked = Guid.NewGuid(); var suspended = Guid.NewGuid();
        var owners = new Owners([
            new(active, "active@example.test", "Current owner", null, "ACTIVE", null),
            new(revoked, "revoked@example.test", "Old owner", null, "ACTIVE", null),
            new(suspended, "suspended@example.test", "Suspended", null, "SUSPENDED", "Suspended")]);
        var result = await new B2BRepresentativesHandler(owners, new Verifier(active)).Handle(new(company), default);
        var representative = Assert.Single(result);
        Assert.Equal(company, representative.CompanyId); Assert.Equal(active, representative.AccountId);
        var json = System.Text.Json.JsonSerializer.Serialize(representative);
        Assert.DoesNotContain("@", json); Assert.DoesNotContain("Phone", json);
    }
    private sealed class Owners(IReadOnlyList<CompanyOwnerAccount> rows) : ICompanyOwnerLookup
    {
        public Task<IReadOnlyList<CompanyOwnerAccount>> LookupCompanyAsync(Guid companyId, CancellationToken ct) => Task.FromResult(rows);
        public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(CompanyOwnerLookupInput input, CancellationToken ct) => Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>([]);
    }
    private sealed class Verifier(Guid active) : ICompanyRepresentationReader
    {
        public Task<CompanyRepresentation> ReadAsync(Guid company, Guid account, CancellationToken ct) => Task.FromResult(new CompanyRepresentation(company, account, account == active));
    }
}
