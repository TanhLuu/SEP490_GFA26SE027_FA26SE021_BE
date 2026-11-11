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
    private Task<PayoutAccountView> Read(BillingIdentity? who) =>
        new GetPayoutAccountQueryHandler(new(Who.Actor(who)), _store).Handle(new(null), default);
    private Task<PayoutAccountView> Save(BillingIdentity? who, string merchant = "PLATFORM", string? key = "platform-secret", Guid? expected = null) =>
        new SavePayoutAccountCommandHandler(new(Who.Actor(who)), _store, new FakeCipher(), new FixedClock(), _webhooks)
            .Handle(new(null, new() { MerchantId = merchant, ApiKey = key, ChecksumKey = "platform-checksum", ExpectedVersion = expected }), default);

    [Fact, UnitCase("FN-050-01", "UTCID01", "N", Pre = "SA; platform and tenant accounts exist", Input = "Read the platform account",
        Return = "Platform merchant and credential status only; no secrets", Exception = "None", Log = "None")]
    public async Task FN050_01_UTCID01_ReadDoesNotExposeKeys()
    {
        _store.Accounts.Add(Make.Account(null, "PLATFORM"));
        _store.Accounts.Add(Make.Account(Guid.NewGuid(), "ASSOCIATION"));
        var view = await Read(Who.SuperAdmin());
        Assert.Equal("PLATFORM", view.MerchantId);
        Assert.True(view.CredentialConfigured);
        var json = JsonSerializer.Serialize(view);
        Assert.DoesNotContain("ApiKey", json);
        Assert.DoesNotContain("ChecksumKey", json);
        Assert.DoesNotContain("CredentialCiphertext", json);
        Assert.DoesNotContain("api|checksum", json);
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
