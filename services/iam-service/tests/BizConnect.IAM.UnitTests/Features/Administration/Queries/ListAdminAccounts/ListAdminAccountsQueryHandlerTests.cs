using BizConnect.IAM.Application.Features.Administration.Queries.ListAdminAccounts;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Queries.ListAdminAccounts;

public sealed class ListAdminAccountsQueryHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;

    public ListAdminAccountsQueryHandlerTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    private void Grant(string permission) => _h.Authorization.Allow(permission, new(ScopeType.PLATFORM, null));
    private FakeAdminStore Store => new(_h.Accounts);

    private Task<Page<AdminAccountView>> List(string? search = null, AccountStatus? status = null) =>
        new ListAdminAccountsQueryHandler(Store, _h.AdminActions(_sa), _h.Clock).Handle(new(search, status, null, null, 1, 20), default);

    [Fact]
    public async Task ListsAccounts()
    {
        Grant("iam.accounts.read");
        _h.Accounts.Seed("a@bizconnect.test");
        _h.Accounts.Seed("b@bizconnect.test", status: AccountStatus.SUSPENDED);

        Assert.Equal(3, (await List()).Total);
    }

    [Fact]
    public Task NeedsReadPermission() => Expect.Failure(() => List(), "FORBIDDEN");
}
