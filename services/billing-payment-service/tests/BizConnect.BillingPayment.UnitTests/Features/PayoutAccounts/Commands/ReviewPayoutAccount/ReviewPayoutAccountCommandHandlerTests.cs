using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.ReviewPayoutAccount;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.ReviewPayoutAccount;

/// <summary>
/// The Super Admin decides the association's newest pending account. Approval makes it the only receiving account and
/// registers its webhook; rejection needs a reason and leaves the current account receiving.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ReviewPayoutAccountCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly PayoutStore _store = new();
    private readonly FakeWebhooks _webhooks = new();
    private readonly BillingIdentity _admin = Who.SuperAdmin();
    private readonly PayoutAccount _current;
    private readonly PayoutAccount _request;

    public ReviewPayoutAccountCommandHandlerTests()
    {
        _current = Make.Account(_tenant, "MERCHANT-T1");
        _request = Make.Request(_tenant, "MERCHANT-T2");
        _store.Add(_current);
        _store.Add(_request);
    }

    private Task<PayoutAccountView> Review(PayoutAccount account, bool approve, string? reason = null, Guid? version = null, BillingIdentity? who = null) =>
        new ReviewPayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(who ?? _admin)), _store, new FakeCipher(), new FixedClock(), _webhooks)
            .Handle(new ReviewPayoutAccountCommand(account.PayoutAccountId, approve, reason, version ?? account.Version), default);

    private async Task Refused(PayoutAccount account, bool approve, string code, string? reason = null, Guid? version = null, BillingIdentity? who = null)
    {
        await Expect.Failure(() => Review(account, approve, reason, version, who), code);

        Assert.Equal((ActiveStatus.ACTIVE, PayoutReviewStatus.PENDING), (_current.Status, _request.ReviewStatus));
        Assert.Empty(_store.Events);
        Assert.Equal(0, _webhooks.Calls);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ApprovalSwitchesTheReceivingAccount()
    {
        var view = await Review(_request, true);

        Assert.Equal((ActiveStatus.ACTIVE, PayoutReviewStatus.APPROVED), (view.Status, view.ReviewStatus));
        Assert.Equal((ActiveStatus.INACTIVE, (Guid?)_admin.AccountId), (_current.Status, _request.ReviewedBy));
        Assert.Single(_store.Accounts, a => a.Status == ActiveStatus.ACTIVE);
        Assert.Equal((WebhookRegistration.Registered, 1), (view.WebhookStatus, _webhooks.Calls));
        Assert.Contains("\"action\":\"APPROVED\"", Assert.Single(_store.Events).Payload);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RejectionKeepsTheReasonAndTheCurrentAccount()
    {
        var view = await Review(_request, false, "Tên chủ tài khoản không khớp");

        Assert.Equal((PayoutReviewStatus.REJECTED, ActiveStatus.INACTIVE, "Tên chủ tài khoản không khớp"), (view.ReviewStatus, view.Status, view.ReviewNote));
        Assert.Equal(ActiveStatus.ACTIVE, _current.Status);
        Assert.Equal(0, _webhooks.Calls);
        Assert.Contains("\"action\":\"REJECTED\"", Assert.Single(_store.Events).Payload);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task OnlyTheNewestPendingRequestCanBeDecided() =>
        Refused(_current, true, "PAYOUT_REQUEST_NOT_PENDING");

    [Trait("Type", "A")]
    [Fact]
    public Task OnlyTheSuperAdminReviews() =>
        Refused(_request, true, "MERCHANT_ADMINISTRATION_FORBIDDEN", who: Who.Association(_tenant));
}
