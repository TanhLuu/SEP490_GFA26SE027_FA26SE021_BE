using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutAccount;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts;

// FN-050-01 Xem tài khoản nhận tiền nền tảng
// FN-050-01 View the platform receiving account; FN-050-02 Save a new PayOS account for the platform
public sealed class PlatformPayoutAccountTests
{
    private readonly PayoutStore _store = new();
    private readonly FakeWebhooks _webhooks = new();
    private Task<PayoutSetupView> Read(BillingIdentity? who) =>
        new GetPayoutAccountQueryHandler(new(Who.Actor(who)), _store).Handle(new(null), default);
    private Task<PayoutSetupView> Save(BillingIdentity? who, string merchant = "PLATFORM", string? key = "platform-secret", Guid? expected = null) =>
        new SavePayoutAccountCommandHandler(new(Who.Actor(who)), _store, new FakeCipher(), new FixedClock(), _webhooks, new FakeProbe(), new FakeStepUp())
            .Handle(new(null, new() { MerchantId = merchant, ApiKey = key, ChecksumKey = "platform-checksum", ExpectedVersion = expected, BankBin = "970436", BankName = "Vietcombank", AccountNumber = "0123456789", AccountHolder = "BizConnect", StepUpToken = "ok" }), default);

    [Fact, UnitCase("FN-050-01", "UTCID01", "N", Pre = "SA; platform and tenant accounts exist", Input = "Read the platform account",
        Return = "Platform merchant and credential status only; no secrets", Exception = "None", Log = "None")]
    public async Task FN050_01_UTCID01_ReadDoesNotExposeKeys()
    {
        _store.Accounts.Add(Make.Account(null, "PLATFORM"));
        _store.Accounts.Add(Make.Account(Guid.NewGuid(), "ASSOCIATION"));
        var view = await Read(Who.SuperAdmin());
        Assert.Equal("PLATFORM", view.Current!.MerchantId);
        Assert.True(view.Current.CredentialConfigured);
        Assert.Null(view.Request);
        var json = JsonSerializer.Serialize(view);
        Assert.DoesNotContain("ApiKey", json);
        Assert.DoesNotContain("ChecksumKey", json);
        Assert.DoesNotContain("CredentialCiphertext", json);
        Assert.DoesNotContain("api|checksum", json);
    }

    [Fact, UnitCase("FN-050-01", "UTCID02", "N", Pre = "Association: approved account stopped; newer request refused", Input = "Read the receiving setup",
        Return = "Approved account shown as current (stopped), refused request shown with its reason")]
    public async Task FN050_01_UTCID02_SetupShowsCurrentAndRefusedRequest()
    {
        var tenant = Guid.NewGuid();
        var approved = Make.Account(tenant, "MERCHANT-OLD", ActiveStatus.INACTIVE);
        var refused = Make.Account(tenant, "MERCHANT-NEW", ActiveStatus.INACTIVE);
        (refused.ReviewStatus, refused.ReviewNote, refused.CreatedAt) = (PayoutReviewStatus.REJECTED, "Sai chủ tài khoản", approved.CreatedAt.AddHours(1));
        _store.Accounts.AddRange([approved, refused]);

        var view = await new GetPayoutAccountQueryHandler(new(Who.Actor(Who.Association(tenant))), _store).Handle(new(tenant), default);

        Assert.Equal(("MERCHANT-OLD", ActiveStatus.INACTIVE), (view.Current!.MerchantId, view.Current.Status));
        Assert.Equal(("MERCHANT-NEW", "Sai chủ tài khoản"), (view.Request!.MerchantId, view.Request.ReviewNote));
        Assert.Equal(refused.Version, view.Version);
    }

    [Fact, UnitCase("FN-050-02", "UTCID04", "N", Pre = "Platform account receiving", Input = "Super Admin saves another merchant (PayOS confirms its bank account)",
        Return = "New account receives at once with PayOS bank details; previous account INACTIVE")]
    public async Task FN050_02_UTCID04_NewPlatformAccountReplacesCurrent()
    {
        var old = Make.Account(null, "PLATFORM-OLD");
        _store.Accounts.Add(old);

        var view = await Save(Who.SuperAdmin(), "PLATFORM-NEW", expected: old.Version);

        Assert.Equal(("PLATFORM-NEW", ActiveStatus.ACTIVE, "0123456789"), (view.Current!.MerchantId, view.Current.Status, view.Current.ProviderAccountNumber));
        Assert.Equal(ActiveStatus.INACTIVE, old.Status);
    }

    [Fact, UnitCase("FN-050-02", "UTCID02", "A", Pre = "AA of a tenant", Input = "Save a platform merchant",
        Return = "No account or webhook registration", Exception = "BillingException 403 MERCHANT_ADMINISTRATION_FORBIDDEN", Log = "None")]
    public async Task FN050_02_UTCID02_AssociationCannotWritePlatform()
    {
        await Expect.Failure(() => Save(Who.Association(Guid.NewGuid())), "MERCHANT_ADMINISTRATION_FORBIDDEN");
        Assert.Empty(_store.Accounts);
        Assert.Equal(0, _webhooks.Calls);
    }

}
