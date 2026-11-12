using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.ReviewPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.WithdrawPayoutRequest;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts;

// FN-051-01 View and submit the association receiving account; FN-050-02 Save a new PayOS account for the platform;
// FN-051-02 Stop receiving and view payment receiving status; FN-065-01 Super Admin reviews an association receiving account
public sealed class PayoutAccountTests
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

    [Fact, UnitCase("FN-051-01", "UTCID01", "N", Pre = "Association admin; no payout account yet", Input = "merchant + PayOS keys + bank account PayOS confirms",
        Return = "PENDING request, not receiving; bank account from PayOS kept; no webhook before approval")]
    public async Task FN051_01_UTCID01_SubmitsAssociationAccountForReview()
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

    [Fact, UnitCase("FN-051-01", "UTCID02", "B", Pre = "VietQR Pro merchant: PayOS reports an intermediary account number, same holder", Input = "real account number 0974480027",
        Return = "Request saved for review; number flagged as different, holder as matching")]
    public async Task FN051_01_UTCID02_IntermediaryAccountGoesToReview()
    {
        _probe.Bank = new("970422", "VQRQACXJ4123", "LUU TIEN ANH");

        var view = await Save(Who.Association(_tenant), _tenant, number: "0974480027");

        Assert.Equal(PayoutReviewStatus.PENDING, view.Request!.ReviewStatus);
        Assert.Equal(("0974480027", "VQRQACXJ4123"), (view.Request.AccountNumber, view.Request.ProviderAccountNumber));
        Assert.False(view.Request.NumberMatches);
        Assert.False(view.Request.BankMatches);
        Assert.False(view.Request.HolderMatches); // declared "Hiệp hội Doanh nghiệp" vs PayOS "LUU TIEN ANH": the Super Admin sees it.
    }

    [Fact, UnitCase("FN-050-02", "UTCID03", "A", Pre = "Association admin session (possibly stolen)", Input = "submit without a fresh IAM step-up proof",
        Return = "Nothing saved; PayOS not contacted", Exception = "BillingException 403 STEP_UP_REQUIRED")]
    public async Task FN050_02_UTCID03_SubmissionNeedsFreshReauthentication()
    {
        var who = Who.Association(_tenant);

        await Expect.Failure(() => Save(who, _tenant, proof: null), "STEP_UP_REQUIRED");

        Assert.Empty(_store.Accounts);
        Assert.Equal(0, _probe.Calls);
        Assert.Equal((who.AccountId, PayoutAccountActions.StepUpPurpose), Assert.Single(_stepUp.Checked));
    }

    [Fact]
    public async Task RejectsKeysPayOsRefuses()
    {
        _probe.Failure = "PAYOS_CREDENTIAL_REJECTED";
        await Expect.Failure(() => Save(Who.Association(_tenant), _tenant), "PAYOS_CREDENTIAL_REJECTED");
        Assert.Empty(_store.Accounts);
    }

    [Fact]
    public async Task NewRequestReplacesPendingOneAndKeepsReceiving()
    {
        var first = await Save(Who.Association(_tenant), _tenant);
        await Review(first.Request!.PayoutAccountId!.Value, true, first.Request.Version);
        var pending = await Save(Who.Association(_tenant), _tenant, "MERCHANT-T2", _store.Accounts[^1].Version);

        var view = await Save(Who.Association(_tenant), _tenant, "MERCHANT-T3", pending.Version);

        Assert.Equal("MERCHANT-T1", view.Current!.MerchantId);
        Assert.Equal(ActiveStatus.ACTIVE, view.Current.Status);
        Assert.Equal("MERCHANT-T3", view.Request!.MerchantId);
        Assert.Equal(PayoutReviewStatus.WITHDRAWN, _store.Accounts.Single(a => a.MerchantId == "MERCHANT-T2").ReviewStatus);
    }

    [Fact, UnitCase("FN-050-02", "UTCID01", "N", Pre = "Super Admin", Input = "platform merchant + keys + bank account", Return = "PLATFORM account receiving at once, approved")]
    public async Task FN050_02_UTCID01_SavesPlatformAccount()
    {
        var view = await Save(Who.SuperAdmin(), null, "PLATFORM-CLIENT");

        var account = Assert.Single(_store.Accounts);
        Assert.Equal("PLATFORM", account.ScopeType);
        Assert.Null(account.TenantId);
        Assert.Equal(ActiveStatus.ACTIVE, view.Current!.Status);
        Assert.Equal(PayoutReviewStatus.APPROVED, account.ReviewStatus);
        Assert.Equal(WebhookRegistration.Registered, view.WebhookStatus);
        Assert.Empty(_store.Events); // The platform's own account is not reviewed, so nobody is notified.
    }

    [Fact, UnitCase("FN-051-02", "UTCID01", "N", Pre = "Association has an approved ACTIVE account", Input = "deactivate with current version", Return = "Account INACTIVE")]
    public async Task FN051_02_UTCID01_DeactivatesAccount()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);
        var approved = await Review(saved.Request!.PayoutAccountId!.Value, true, saved.Request.Version);

        var view = await new DeactivatePayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new DeactivatePayoutAccountCommand(_tenant, approved.Version), default);

        Assert.Equal(ActiveStatus.INACTIVE, view.Current!.Status);
    }

    [Fact, UnitCase("FN-051-02", "UTCID02", "N", Pre = "Request pending", Input = "withdraw with current version", Return = "Request WITHDRAWN, no request shown")]
    public async Task FN051_02_UTCID02_WithdrawsPendingRequest()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);

        var view = await new WithdrawPayoutRequestCommandHandler(new PayoutAccountActions(Who.Actor(Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new WithdrawPayoutRequestCommand(_tenant, saved.Version), default);

        Assert.Null(view.Request);
        Assert.Equal(PayoutReviewStatus.WITHDRAWN, Assert.Single(_store.Accounts).ReviewStatus);
    }

    [Fact, UnitCase("FN-065-01", "UTCID01", "N", Pre = "Approved account receiving; new request pending", Input = "Super Admin approves",
        Return = "New account ACTIVE + APPROVED, old one INACTIVE; webhook registered")]
    public async Task FN065_01_UTCID01_ApprovalSwitchesReceivingAccount()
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

    [Fact, UnitCase("FN-065-01", "UTCID02", "N", Pre = "Request pending", Input = "Super Admin rejects with a reason", Return = "Request REJECTED with the reason; not receiving")]
    public async Task FN065_01_UTCID02_RejectionKeepsReason()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);

        var view = await Review(saved.Request!.PayoutAccountId!.Value, false, saved.Request.Version, "Tên chủ tài khoản không khớp");

        Assert.Equal(PayoutReviewStatus.REJECTED, view.ReviewStatus);
        Assert.Equal(ActiveStatus.INACTIVE, view.Status);
        Assert.Equal("Tên chủ tài khoản không khớp", view.ReviewNote);
        Assert.Contains("\"action\":\"REJECTED\"", _store.Events[^1].Payload);
    }

    [Fact, UnitCase("FN-065-01", "UTCID03", "A", Pre = "Request pending", Input = "rejection without reason",
        Return = "Request still PENDING", Exception = "BillingException 400 REVIEW_REASON_REQUIRED")]
    public async Task FN065_01_UTCID03_RejectionNeedsReason()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);

        await Expect.Failure(() => Review(saved.Request!.PayoutAccountId!.Value, false, saved.Request.Version), "REVIEW_REASON_REQUIRED");
        Assert.Equal(PayoutReviewStatus.PENDING, Assert.Single(_store.Accounts).ReviewStatus);
    }

    [Fact, UnitCase("FN-065-01", "UTCID04", "A", Pre = "Request pending", Input = "association admin tries to approve its own request",
        Return = "Request still PENDING", Exception = "BillingException 403 MERCHANT_ADMINISTRATION_FORBIDDEN")]
    public async Task FN065_01_UTCID04_AssociationCannotApprove()
    {
        var saved = await Save(Who.Association(_tenant), _tenant);

        await Expect.Failure(() => Review(saved.Request!.PayoutAccountId!.Value, true, saved.Request.Version, who: Who.Association(_tenant)), "MERCHANT_ADMINISTRATION_FORBIDDEN");
        Assert.Equal(PayoutReviewStatus.PENDING, Assert.Single(_store.Accounts).ReviewStatus);
    }
}
