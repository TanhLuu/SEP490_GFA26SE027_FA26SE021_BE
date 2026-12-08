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

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;

public sealed class DeactivatePayoutAccountCommandHandlerTests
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
    public async Task DeactivatesAccount()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);
        var approved = await Review(saved.Request!.PayoutAccountId!.Value, true, saved.Request.Version);

        var view = await new DeactivatePayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new DeactivatePayoutAccountCommand(_tenant, approved.Version), default);

        Assert.Equal(ActiveStatus.INACTIVE, view.Current!.Status);
    }

    [Fact]
    public Task MissingAccountIsNotFound() =>
        Assert.ThrowsAsync<BillingException>(() => new DeactivatePayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new DeactivatePayoutAccountCommand(_tenant, Guid.NewGuid()), default));

    [Fact]
    public async Task StaleExpectedVersionIsRejected()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);
        await Review(saved.Request!.PayoutAccountId!.Value, true, saved.Request.Version);
        await Assert.ThrowsAsync<BillingException>(() => new DeactivatePayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new DeactivatePayoutAccountCommand(_tenant, Guid.NewGuid()), default));
    }
}
