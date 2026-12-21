using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.SavePayoutAccount;

/// <summary>
/// Changing where money goes needs a fresh step-up and keys PayOS accepts. An association's account only waits for review
/// while the approved one keeps receiving; the platform account receives at once. Keys are never handed back.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SavePayoutAccountCommandHandlerTests
{
    private const string ApiKey = "secret-api-key-123";
    private const string ChecksumKey = "secret-checksum-456";
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly PayoutStore _store = new();
    private readonly FakeWebhooks _webhooks = new();
    private readonly FakeProbe _probe = new();
    private readonly FakeStepUp _stepUp = new();

    private Task<PayoutSetupView> Save(BillingIdentity who, Guid? tenant, Guid? expected = null, string number = "0123 456 789", string bin = "970436", string? proof = "ok") =>
        new SavePayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(who)), _store, new FakeCipher(), new FixedClock(), _webhooks, _probe, _stepUp)
            .Handle(new SavePayoutAccountCommand(tenant, new PayoutAccountInput
            {
                MerchantId = "MERCHANT-NEW", ApiKey = ApiKey, ChecksumKey = ChecksumKey, ExpectedVersion = expected,
                BankBin = bin, BankName = "Vietcombank", AccountNumber = number, AccountHolder = "Hiệp hội Doanh nghiệp", StepUpToken = proof
            }), default);

    private async Task Refused(string code, BillingIdentity who, Guid? expected = null, string bin = "970436", string? proof = "ok")
    {
        var before = _store.Accounts.Count;

        await Expect.Failure(() => Save(who, _tenant, expected, bin: bin, proof: proof), code);

        Assert.Equal(before, _store.Accounts.Count);
        Assert.Empty(_store.Events);
        Assert.Equal(0, _webhooks.Calls);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AssociationAccountIsSubmittedForReview()
    {
        var view = await Save(Who.Association(_tenant), _tenant);

        Assert.Null(view.Current);
        Assert.Equal((PayoutReviewStatus.PENDING, ActiveStatus.INACTIVE, "0123456789"), (view.Request!.ReviewStatus, view.Request.Status, view.Request.AccountNumber));
        Assert.Equal(("HIEP HOI DOANH NGHIEP", true), (view.Request.ProviderAccountName, view.Request.HolderMatches));
        // The webhook is registered only when a Super Admin approves.
        Assert.Equal(0, _webhooks.Calls);
        var notice = Assert.Single(_store.Events);
        Assert.Equal(PayoutAccountEvents.ReviewChanged, notice.EventType);
        Assert.Contains("\"action\":\"SUBMITTED\"", notice.Payload);
        // The notice shows only the last four digits.
        Assert.Contains("\"accountLast4\":\"6789\"", notice.Payload);
        Assert.DoesNotContain("0123456789", notice.Payload);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task PlatformAccountReceivesAtOnce()
    {
        var old = Make.Account(null, "PLATFORM-CLIENT");
        _store.Add(old);

        var view = await Save(Who.SuperAdmin(), null, old.Version);

        Assert.Equal((ActiveStatus.ACTIVE, PayoutReviewStatus.APPROVED), (view.Current!.Status, view.Current.ReviewStatus));
        Assert.Equal(ActiveStatus.INACTIVE, old.Status);
        Assert.Equal(1, _webhooks.Calls);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task KeysAreNeverHandedBack()
    {
        var view = await Save(Who.Association(_tenant), _tenant);

        var json = JsonSerializer.Serialize(view);
        Assert.True(view.Request!.CredentialConfigured);
        Assert.DoesNotContain(ApiKey, json);
        Assert.DoesNotContain(ChecksumKey, json);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task KeysPayOsRejectsAreNotSaved()
    {
        _probe.Failure = "PAYOS_CREDENTIAL_INVALID";
        return Refused("PAYOS_CREDENTIAL_INVALID", Who.Association(_tenant));
    }

    [Trait("Type", "A")]
    [Fact]
    public Task AdminOfAnotherAssociationIsRejected() =>
        Refused("TENANT_ADMINISTRATION_FORBIDDEN", Who.Association(Guid.NewGuid()));
}
