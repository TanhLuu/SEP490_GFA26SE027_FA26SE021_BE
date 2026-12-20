using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.WithdrawPayoutRequest;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.WithdrawPayoutRequest;

/// <summary>
/// The Association Admin withdraws the account still waiting for review; the approved account keeps receiving.
/// </summary>
[Trait("Scope", "Core")]
public sealed class WithdrawPayoutRequestCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly PayoutStore _store = new();

    private Task<PayoutSetupView> Withdraw(Guid? expected) =>
        new WithdrawPayoutRequestCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new WithdrawPayoutRequestCommand(_tenant, expected), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task WithdrawsThePendingRequest()
    {
        var request = Make.Request(_tenant, "MERCHANT-T2");
        _store.Add(request);

        var view = await Withdraw(request.Version);

        Assert.Null(view.Request);
        Assert.Equal(PayoutReviewStatus.WITHDRAWN, request.ReviewStatus);
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NothingPendingIsRejected()
    {
        var active = Make.Account(_tenant, "MERCHANT-T1");
        _store.Add(active);

        await Expect.Failure(() => Withdraw(active.Version), "PAYOUT_REQUEST_NOT_PENDING");

        Assert.Equal((PayoutReviewStatus.APPROVED, 0), (active.ReviewStatus, _store.Saves));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionIsRejected()
    {
        var request = Make.Request(_tenant, "MERCHANT-T2");
        _store.Add(request);

        await Expect.Failure(() => Withdraw(Guid.NewGuid()), "MERCHANT_CONFIGURATION_CHANGED");

        Assert.Equal((PayoutReviewStatus.PENDING, 0), (request.ReviewStatus, _store.Saves));
    }
}
