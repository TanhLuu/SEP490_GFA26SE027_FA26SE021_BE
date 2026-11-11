using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts;

// FN-051-01 View and save the association receiving account; FN-050-02 Save a new PayOS account for the platform; FN-051-02 Stop receiving and view payment receiving status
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

    [Fact, UnitCase("FN-050-02", "UTCID01", "N", Pre = "Super Admin", Input = "platform merchant + keys", Return = "PLATFORM account without tenant")]
    public async Task FN050_02_UTCID01_SavesPlatformAccount()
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
