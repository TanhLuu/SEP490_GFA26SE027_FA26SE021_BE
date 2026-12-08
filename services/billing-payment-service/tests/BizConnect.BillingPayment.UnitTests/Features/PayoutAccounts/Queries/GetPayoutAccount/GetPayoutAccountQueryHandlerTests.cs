using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Queries.GetPayoutAccount;

public sealed class GetPayoutAccountQueryHandlerTests
{
    private readonly PayoutStore _store = new();
    private Task<PayoutSetupView> Read(BillingIdentity? who) =>
        new GetPayoutAccountQueryHandler(new(Who.Actor(who)), _store).Handle(new(null), default);

    [Fact]
    public async Task ReadDoesNotExposeKeys()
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
}
