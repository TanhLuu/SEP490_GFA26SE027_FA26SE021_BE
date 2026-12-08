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

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.WithdrawPayoutRequest;

public sealed class WithdrawPayoutRequestCommandHandlerTests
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

    [Fact]
    public async Task WithdrawsPendingRequest()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);

        var view = await new WithdrawPayoutRequestCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new WithdrawPayoutRequestCommand(_tenant, saved.Version), default);

        Assert.Null(view.Request);
        Assert.Equal(PayoutReviewStatus.WITHDRAWN, Assert.Single(_store.Accounts).ReviewStatus);
    }

    [Fact]
    public Task MissingPendingRequestIsRejected() =>
        Assert.ThrowsAsync<BillingException>(() => new WithdrawPayoutRequestCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new WithdrawPayoutRequestCommand(_tenant, Guid.NewGuid()), default));

    [Fact]
    public async Task StaleExpectedVersionIsRejected()
    {
        await Save(Who.Association(_tenant), _tenant);
        await Assert.ThrowsAsync<BillingException>(() => new WithdrawPayoutRequestCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new WithdrawPayoutRequestCommand(_tenant, Guid.NewGuid()), default));
    }
}
