using BizConnect.IAM.Application.Features.Administration.Queries.ListCompanyOwners;
using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Queries.ListCompanyOwners;

public sealed class ListCompanyOwnersQueryHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;

    public ListCompanyOwnersQueryHandlerTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    private void Grant(string permission) => _h.Authorization.Allow(permission, new(ScopeType.PLATFORM, null));

    private Task<IReadOnlyList<CompanyOwnerContact>> Owners(Guid company, FakeOwnerLookup? lookup = null) =>
        new ListCompanyOwnersQueryHandler(lookup ?? new FakeOwnerLookup(), _h.Authorization, _sa).Handle(new ListCompanyOwnersQuery(company), default);

    [Fact]
    public async Task ListsCompanyOwner()
    {
        Grant("iam.accounts.read");
        var company = Guid.NewGuid();
        var lookup = new FakeOwnerLookup();
        lookup.Owners[company] = [new CompanyOwnerAccount(Guid.NewGuid(), "ceo@abc.vn", "Phạm Văn D", "0901234567", "ACTIVE", null)];

        Assert.Equal("ceo@abc.vn", Assert.Single(await Owners(company, lookup)).Email);
    }

    [Fact]
    public Task NeedsReadPermission() => Expect.Failure(() => Owners(Guid.NewGuid()), "FORBIDDEN");
}
