using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts;

// FN-051-01 View and configure association receiving account
public sealed class PayoutAccountTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly PayoutStore _store = new();
    private readonly FakeWebhooks _webhooks = new();

    private Task<PayoutAccountView> Save(BillingIdentity who, Guid? tenant, string merchant = "MERCHANT-T1", Guid? expected = null) =>
        new SavePayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(who)), _store, new FakeCipher(), new FixedClock(), _webhooks)
            .Handle(new SavePayoutAccountCommand(tenant, new PayoutAccountInput { MerchantId = merchant, ApiKey = "api", ChecksumKey = "checksum", ExpectedVersion = expected }), default);

    [Fact, UnitCase("FN-051-01", "UTCID01", "N", Pre = "Association admin; no payout account yet", Input = "merchant + PayOS keys",
        Return = "ACTIVE account with encrypted keys; webhook registered")]
    public async Task FN051_01_UTCID01_SavesAssociationAccount()
    {
        var view = await Save(Who.Association(_tenant), _tenant);

        Assert.Equal(ActiveStatus.ACTIVE, view.Status);
        Assert.True(view.CredentialConfigured);
        Assert.Equal(WebhookRegistration.Registered, view.WebhookStatus);
    }

    [Fact, UnitCase("FN-051-01", "UTCID02", "A", Pre = "Association staff with a CUSTOM role", Input = "merchant + PayOS keys", Return = "Not saved",
        Exception = "BillingException 403 TENANT_ADMINISTRATION_FORBIDDEN")]
    public async Task FN051_01_UTCID02_StaffCannotChangeAccount()
    {
        var error = await Assert.ThrowsAsync<BillingException>(() => Save(Who.Custom(_tenant), _tenant));

        Assert.Equal("TENANT_ADMINISTRATION_FORBIDDEN", error.Code);
        Assert.Empty(_store.Accounts);
    }

    [Fact, UnitCase("FN-051-01", "UTCID03", "N", Pre = "Association already has an ACTIVE account", Input = "new merchant + keys",
        Return = "Old account INACTIVE; exactly one ACTIVE")]
    public async Task FN051_01_UTCID03_NewAccountReplacesOld()
    {
        var first = await Save(Who.Association(_tenant), _tenant);

        await Save(Who.Association(_tenant), _tenant, "MERCHANT-T1B", first.Version);

        Assert.Single(_store.Accounts, a => a.Status == ActiveStatus.ACTIVE);
        Assert.Equal("MERCHANT-T1B", _store.Accounts.Single(a => a.Status == ActiveStatus.ACTIVE).MerchantId);
    }

    [Fact, UnitCase("FN-051-01", "UTCID04", "N", Pre = "Super Admin", Input = "platform merchant + keys", Return = "PLATFORM account without tenant")]
    public async Task FN051_01_UTCID04_SavesPlatformAccount()
    {
        await Save(Who.SuperAdmin(), null, "PLATFORM-CLIENT");

        var account = Assert.Single(_store.Accounts);
        Assert.Equal("PLATFORM", account.ScopeType);
        Assert.Null(account.TenantId);
    }

    [Fact, UnitCase("FN-051-02", "UTCID01", "N", Pre = "Association has an ACTIVE account", Input = "deactivate with current version", Return = "Account INACTIVE")]
    public async Task FN051_02_UTCID01_DeactivatesAccount()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);

        var view = await new DeactivatePayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new DeactivatePayoutAccountCommand(_tenant, saved.Version), default);

        Assert.Equal(ActiveStatus.INACTIVE, view.Status);
    }
}
