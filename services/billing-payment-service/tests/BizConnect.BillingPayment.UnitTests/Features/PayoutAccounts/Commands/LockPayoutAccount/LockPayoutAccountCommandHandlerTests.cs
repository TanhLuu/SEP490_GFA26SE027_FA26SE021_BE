using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.LockPayoutAccount;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.LockPayoutAccount;

/// <summary>
/// The Super Admin locks an association's receiving account at once and may unlock that same account later, unless a newer
/// approved account has started receiving meanwhile. The association is told either way.
/// </summary>
[Trait("Scope", "Core")]
public sealed class LockPayoutAccountCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly PayoutStore _store = new();
    private readonly BillingIdentity _admin = Who.SuperAdmin();

    private PayoutAccount Seed(ActiveStatus status = ActiveStatus.ACTIVE, bool locked = false)
    {
        var account = Make.Account(_tenant, "MERCHANT-" + _store.Accounts.Count, status);
        if (locked)
            account.LockedAt = TestData.T0.AddDays(-1);
        _store.Add(account);
        return account;
    }

    private Task<PayoutAccountView> Lock(PayoutAccount account, bool locking, Guid? version = null, BillingIdentity? who = null) =>
        new LockPayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(who ?? _admin)), _store, new FixedClock())
            .Handle(new LockPayoutAccountCommand(account.PayoutAccountId, locking, version ?? account.Version), default);

    private async Task Refused(PayoutAccount account, bool locking, string code, Guid? version = null, BillingIdentity? who = null)
    {
        var status = account.Status;

        await Expect.Failure(() => Lock(account, locking, version, who), code);

        Assert.Equal(status, account.Status);
        Assert.Empty(_store.Events);
        Assert.Equal(0, _store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task LockStopsReceivingAtOnce()
    {
        var account = Seed();

        var view = await Lock(account, true);

        Assert.Equal((ActiveStatus.INACTIVE, (Guid?)_admin.AccountId, TestData.T0), (view.Status, account.LockedBy, account.LockedAt));
        Assert.Contains("\"action\":\"LOCKED\"", Assert.Single(_store.Events).Payload);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task UnlockResumesTheSameAccount()
    {
        var account = Seed(ActiveStatus.INACTIVE, locked: true);

        var view = await Lock(account, false);

        Assert.Equal((ActiveStatus.ACTIVE, (DateTimeOffset?)null, (Guid?)_admin.AccountId), (view.Status, account.LockedAt, account.UnlockedBy));
        Assert.Contains("\"action\":\"UNLOCKED\"", Assert.Single(_store.Events).Payload);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task UnlockIsRefusedOnceANewerAccountReceives()
    {
        var locked = Seed(ActiveStatus.INACTIVE, locked: true);
        Seed();
        return Refused(locked, false, "PAYOUT_ACCOUNT_REPLACED");
    }

    [Trait("Type", "A")]
    [Fact]
    public Task OnlyTheSuperAdminLocks() =>
        Refused(Seed(), true, "MERCHANT_ADMINISTRATION_FORBIDDEN", who: Who.Association(_tenant));
}
