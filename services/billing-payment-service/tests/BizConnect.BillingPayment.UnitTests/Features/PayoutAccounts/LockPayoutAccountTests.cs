using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.LockPayoutAccount;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts;

// FN-065-02 Super Admin locks or unlocks an association receiving account
public sealed class LockPayoutAccountTests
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

    [Fact, UnitCase("FN-065-02", "UTCID01", "N", Pre = "Association account receiving", Input = "Super Admin locks it (no reason)",
        Return = "Account INACTIVE and marked locked; association told")]
    public async Task FN065_02_UTCID01_LockStopsReceiving()
    {
        var account = Receiving();

        var view = await Lock(account, true);

        Assert.Equal(ActiveStatus.INACTIVE, view.Status);
        Assert.NotNull(view.LockedAt);
        Assert.Contains("\"action\":\"LOCKED\"", Assert.Single(_store.Events).Payload);
    }

    [Fact, UnitCase("FN-065-02", "UTCID02", "N", Pre = "Account locked, nothing else receiving", Input = "Super Admin unlocks it",
        Return = "Account ACTIVE again, lock cleared; association told")]
    public async Task FN065_02_UTCID02_UnlockResumesReceiving()
    {
        var account = Receiving();
        await Lock(account, true);

        var view = await Lock(account, false);

        Assert.Equal(ActiveStatus.ACTIVE, view.Status);
        Assert.Null(view.LockedAt);
        Assert.Contains("\"action\":\"UNLOCKED\"", _store.Events[^1].Payload);
    }

    [Fact]
    public async Task ReplacedAccountCannotBeUnlocked()
    {
        var old = Receiving();
        await Lock(old, true);
        Receiving();

        await Expect.Failure(() => Lock(old, false), "PAYOUT_ACCOUNT_REPLACED");
        Assert.NotNull(old.LockedAt);
    }

    [Fact]
    public async Task OnlyTheReceivingAccountIsLocked()
    {
        var account = Receiving();
        account.Status = ActiveStatus.INACTIVE;

        await Expect.Failure(() => Lock(account, true), "PAYOUT_ACCOUNT_NOT_RECEIVING");
        Assert.Empty(_store.Events);
    }

    [Fact]
    public async Task OnlySuperAdminLocks()
    {
        var account = Receiving();

        await Expect.Failure(() => Lock(account, true, Who.Association(_tenant)), "MERCHANT_ADMINISTRATION_FORBIDDEN");
        Assert.Equal(ActiveStatus.ACTIVE, account.Status);
    }
}
