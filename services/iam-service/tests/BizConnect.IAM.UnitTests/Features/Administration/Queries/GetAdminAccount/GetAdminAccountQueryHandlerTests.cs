using BizConnect.IAM.Application.Features.Administration.Queries.GetAdminAccount;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Queries.GetAdminAccount;

public sealed class GetAdminAccountQueryHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;

    public GetAdminAccountQueryHandlerTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    private Task<AdminAccountDetail> Detail(Guid account) =>
        new GetAdminAccountQueryHandler(new FakeAdminStore(_h.Accounts), _h.AdminActions(_sa), _h.Clock).Handle(new(account), default);

    [Fact]
    public async Task ShowsAccountDetail()
    {
        _h.Authorization.Allow("iam.accounts.read", new(ScopeType.PLATFORM, null));
        var account = _h.Accounts.Seed("owner@abc.vn", status: AccountStatus.SUSPENDED);

        var detail = await Detail(account.AccountId);

        Assert.Equal("owner@abc.vn", detail.Account.Email);
        Assert.Equal("SUSPENDED", detail.Account.Status);
    }

    [Fact]
    public Task UnknownAccountIsNotFound()
    {
        _h.Authorization.Allow("iam.accounts.read", new(ScopeType.PLATFORM, null));

        return Expect.Failure(() => Detail(Guid.NewGuid()), "ACCOUNT_NOT_FOUND");
    }

    [Fact]
    public Task NeedsReadPermission() => Expect.Failure(() => Detail(_h.Accounts.Seed().AccountId), "FORBIDDEN");
}
