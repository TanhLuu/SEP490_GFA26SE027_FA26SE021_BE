using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.ReviewPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.WithdrawPayoutRequest;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.SavePayoutAccount;

public sealed class SavePayoutAccountCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly PayoutStore _store = new();
    private readonly FakeWebhooks _webhooks = new();
    private readonly FakeProbe _probe = new();
    private readonly FakeStepUp _stepUp = new();

    private Task<PayoutSetupView> Save(BillingIdentity who, Guid? tenant, string merchant = "MERCHANT-T1", Guid? expected = null, string number = "0123 456 789", string? proof = "ok") =>
        new SavePayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(who)), _store, new FakeCipher(), new FixedClock(), _webhooks, _probe, _stepUp)
            .Handle(new SavePayoutAccountCommand(tenant, new PayoutAccountInput
            {
                MerchantId = merchant, ApiKey = "api", ChecksumKey = "checksum", ExpectedVersion = expected,
                BankBin = "970436", BankName = "Vietcombank", AccountNumber = number, AccountHolder = "Hiệp hội Doanh nghiệp", StepUpToken = proof
            }), default);

    private Task<PayoutAccountView> Review(Guid id, bool approve, Guid? version, string? reason = null, BillingIdentity? who = null) =>
        new ReviewPayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(who ?? Who.SuperAdmin())), _store, new FakeCipher(), new FixedClock(), _webhooks)
            .Handle(new ReviewPayoutAccountCommand(id, approve, reason, version), default);
    private Task<PayoutSetupView> SavePlatform(BillingIdentity? who, string merchant = "PLATFORM", string? key = "platform-secret", Guid? expected = null) =>
        new SavePayoutAccountCommandHandler(new(Who.Actor(who)), _store, new FakeCipher(), new FixedClock(), _webhooks, new FakeProbe(), new FakeStepUp())
            .Handle(new(null, new() { MerchantId = merchant, ApiKey = key, ChecksumKey = "platform-checksum", ExpectedVersion = expected, BankBin = "970436", BankName = "Vietcombank", AccountNumber = "0123456789", AccountHolder = "BizConnect", StepUpToken = "ok" }), default);

    [Fact]
    public async Task SubmitsAssociationAccountForReview()
    {
        var view = await Save(Who.Association(_tenant), _tenant);

        Assert.Null(view.Current);
        Assert.Equal(PayoutReviewStatus.PENDING, view.Request!.ReviewStatus);
        Assert.Equal(ActiveStatus.INACTIVE, view.Request.Status);
        Assert.Equal("0123456789", view.Request.AccountNumber);
        Assert.Equal("HIEP HOI DOANH NGHIEP", view.Request.ProviderAccountName);
        Assert.True(view.Request.HolderMatches);
        Assert.Equal(0, _webhooks.Calls);
        var notice = Assert.Single(_store.Events);
        Assert.Equal(PayoutAccountEvents.ReviewChanged, notice.EventType);
        Assert.Contains("\"action\":\"SUBMITTED\"", notice.Payload);
        Assert.Contains("\"accountLast4\":\"6789\"", notice.Payload);
        Assert.DoesNotContain("0123456789", notice.Payload);
    }

    [Fact]
    public async Task IntermediaryAccountGoesToReview()
    {
        _probe.Bank = new("970422", "VQRQACXJ4123", "LUU TIEN ANH");

        var view = await Save(Who.Association(_tenant), _tenant, number: "0974480027");

        Assert.Equal(PayoutReviewStatus.PENDING, view.Request!.ReviewStatus);
        Assert.Equal(("0974480027", "VQRQACXJ4123"), (view.Request.AccountNumber, view.Request.ProviderAccountNumber));
        Assert.False(view.Request.NumberMatches);
        Assert.False(view.Request.BankMatches);
        Assert.False(view.Request.HolderMatches); // declared "Hiệp hội Doanh nghiệp" vs PayOS "LUU TIEN ANH": the Super Admin sees it.
    }

    [Fact]
    public async Task SubmissionNeedsFreshReauthentication()
    {
        var who = Who.Association(_tenant);

        await Expect.Failure(() => Save(who, _tenant, proof: null), "STEP_UP_REQUIRED");

        Assert.Empty(_store.Accounts);
        Assert.Equal(0, _probe.Calls);
        Assert.Equal((who.AccountId, PayoutAccountActions.StepUpPurpose), Assert.Single(_stepUp.Checked));
    }
}
