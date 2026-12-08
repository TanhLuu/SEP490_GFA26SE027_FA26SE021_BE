using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.LockPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.LockPayoutAccount;

public sealed class LockPayoutAccountCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly PayoutStore _store = new();

    private PayoutAccount Receiving()
    {
        var account = Make.Account(_tenant, "MERCHANT-T1");
        _store.Accounts.Add(account);
        return account;
    }

    private Task<PayoutAccountView> Lock(PayoutAccount account, bool locking, BillingIdentity? who = null) =>
        new LockPayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(who ?? Who.SuperAdmin())), _store, new FixedClock())
            .Handle(new LockPayoutAccountCommand(account.PayoutAccountId, locking, account.Version), default);

    [Fact]
    public async Task LockStopsReceiving()
    {
        var account = Receiving();

        var view = await Lock(account, true);

        Assert.Equal(ActiveStatus.INACTIVE, view.Status);
        Assert.NotNull(view.LockedAt);
        Assert.Contains("\"action\":\"LOCKED\"", Assert.Single(_store.Events).Payload);
    }

    [Fact]
    public async Task UnlockResumesReceiving()
    {
        var account = Receiving();
        await Lock(account, true);

        var view = await Lock(account, false);

        Assert.Equal(ActiveStatus.ACTIVE, view.Status);
        Assert.Null(view.LockedAt);
        Assert.Contains("\"action\":\"UNLOCKED\"", _store.Events[^1].Payload);
    }

    [Fact]
    public Task NonSuperAdminCannotLockAccount()
    {
        var account = Receiving();
        return Assert.ThrowsAsync<BillingException>(() => Lock(account, true, Who.Association(_tenant)));
    }
}
