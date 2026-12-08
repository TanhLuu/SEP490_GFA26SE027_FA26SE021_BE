using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.ReviewPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.WithdrawPayoutRequest;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.ReviewPayoutAccount;

public sealed class ReviewPayoutAccountCommandHandlerTests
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

    [Fact]
    public async Task ApprovalSwitchesReceivingAccount()
    {
        var first = await Save(Who.Association(_tenant), _tenant);
        await Review(first.Request!.PayoutAccountId!.Value, true, first.Request.Version);
        var second = await Save(Who.Association(_tenant), _tenant, "MERCHANT-T2", _store.Accounts[^1].Version);

        var view = await Review(second.Request!.PayoutAccountId!.Value, true, second.Request.Version);

        Assert.Equal(ActiveStatus.ACTIVE, view.Status);
        Assert.Equal(PayoutReviewStatus.APPROVED, view.ReviewStatus);
        Assert.Equal(ActiveStatus.INACTIVE, _store.Accounts.Single(a => a.MerchantId == "MERCHANT-T1").Status);
        Assert.Equal(WebhookRegistration.Registered, view.WebhookStatus);
    }

    [Fact]
    public async Task RejectionKeepsReason()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);

        var view = await Review(saved.Request!.PayoutAccountId!.Value, false, saved.Request.Version, "Tên chủ tài khoản không khớp");

        Assert.Equal(PayoutReviewStatus.REJECTED, view.ReviewStatus);
        Assert.Equal(ActiveStatus.INACTIVE, view.Status);
        Assert.Equal("Tên chủ tài khoản không khớp", view.ReviewNote);
        Assert.Contains("\"action\":\"REJECTED\"", _store.Events[^1].Payload);
    }

    [Fact]
    public async Task NonSuperAdminCannotReview()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);
        await Assert.ThrowsAsync<BillingException>(() => Review(saved.Request!.PayoutAccountId!.Value, true, saved.Request.Version, who: Who.Association(_tenant)));
    }
}
