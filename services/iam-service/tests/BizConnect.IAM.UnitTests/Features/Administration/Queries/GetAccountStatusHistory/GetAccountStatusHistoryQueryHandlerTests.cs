using BizConnect.IAM.Application.Features.Administration.Queries.GetAccountStatusHistory;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Queries.GetAccountStatusHistory;

public sealed class GetAccountStatusHistoryQueryHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;

    public GetAccountStatusHistoryQueryHandlerTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    private Task<IReadOnlyList<AccountStatusHistoryEntry>> History(Guid account) =>
        new GetAccountStatusHistoryQueryHandler(new FakeAdminStore(_h.Accounts), _h.AdminActions(_sa)).Handle(new(account), default);

    [Fact]
    public async Task ReturnsHistoryOfExistingAccount()
    {
        _h.Authorization.Allow("iam.accounts.read", new(ScopeType.PLATFORM, null));

        Assert.NotNull(await History(_h.Accounts.Seed().AccountId));
    }

    [Fact]
    public Task UnknownAccountIsNotFound()
    {
        _h.Authorization.Allow("iam.accounts.read", new(ScopeType.PLATFORM, null));

        return Expect.Failure(() => History(Guid.NewGuid()), "ACCOUNT_NOT_FOUND");
    }

    [Fact]
    public Task NeedsReadPermission() => Expect.Failure(() => History(_h.Accounts.Seed().AccountId), "FORBIDDEN");
}
