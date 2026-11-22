using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.LockPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.ReviewPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.WithdrawPayoutRequest;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutReviews;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetAvailability;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.BillingPayment.API.Controllers;
[ApiController, Authorize, RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PayoutAccountsController(IMediator mediator) : ControllerBase
{
    [HttpGet("api/admin/billing/payout-account")]
    public Task<PayoutSetupView> Platform(CancellationToken ct) => mediator.Send(new GetPayoutAccountQuery(null), ct);
    [HttpPut("api/admin/billing/payout-account")]
    public Task<PayoutSetupView> SavePlatform(PayoutAccountInput input, CancellationToken ct) => mediator.Send(new SavePayoutAccountCommand(null, input), ct);
    /// <summary>Association account requests for the Super Admin: every association, or one with <c>tenantId</c>.</summary>
    [HttpGet("api/admin/billing/payout-account-requests")]
    public Task<IReadOnlyList<PayoutAccountView>> Requests([FromQuery] Guid? tenantId, [FromQuery] PayoutReviewStatus? status, CancellationToken ct) => mediator.Send(new GetPayoutReviewsQuery(tenantId, status), ct);
    [HttpPost("api/admin/billing/payout-account-requests/{id:guid}/approve")]
    public Task<PayoutAccountView> Approve(Guid id, ReviewInput input, CancellationToken ct) => mediator.Send(new ReviewPayoutAccountCommand(id, true, input.Reason, input.ExpectedVersion), ct);
    [HttpPost("api/admin/billing/payout-account-requests/{id:guid}/reject")]
    public Task<PayoutAccountView> Reject(Guid id, ReviewInput input, CancellationToken ct) => mediator.Send(new ReviewPayoutAccountCommand(id, false, input.Reason, input.ExpectedVersion), ct);
    /// <summary>Super Admin stops an association's approved account from receiving money (no reason needed), or lets it receive again.</summary>
    [HttpPost("api/admin/billing/payout-account-requests/{id:guid}/lock")]
    public Task<PayoutAccountView> Lock(Guid id, DeactivateInput input, CancellationToken ct) => mediator.Send(new LockPayoutAccountCommand(id, true, input.ExpectedVersion), ct);
    [HttpPost("api/admin/billing/payout-account-requests/{id:guid}/unlock")]
    public Task<PayoutAccountView> Unlock(Guid id, DeactivateInput input, CancellationToken ct) => mediator.Send(new LockPayoutAccountCommand(id, false, input.ExpectedVersion), ct);
    [HttpGet("api/billing/payout-account")]
    public Task<PayoutSetupView> Tenant([FromQuery] Guid tenantId, CancellationToken ct) => mediator.Send(new GetPayoutAccountQuery(tenantId), ct);
    /// <summary>Submits the association's account for review; the approved account keeps receiving until then.</summary>
    [HttpPut("api/billing/payout-account")]
    public Task<PayoutSetupView> SaveTenant([FromQuery] Guid tenantId, PayoutAccountInput input, CancellationToken ct) => mediator.Send(new SavePayoutAccountCommand(tenantId, input), ct);
    [HttpPost("api/billing/payout-account/deactivate")]
    public Task<PayoutSetupView> Deactivate([FromQuery] Guid tenantId, DeactivateInput input, CancellationToken ct) => mediator.Send(new DeactivatePayoutAccountCommand(tenantId, input.ExpectedVersion), ct);
    [HttpPost("api/billing/payout-account/withdraw")]
    public Task<PayoutSetupView> Withdraw([FromQuery] Guid tenantId, DeactivateInput input, CancellationToken ct) => mediator.Send(new WithdrawPayoutRequestCommand(tenantId, input.ExpectedVersion), ct);
    // Onboarding needs anonymous availability only, never merchant IDs or encrypted keys.
    [HttpGet("api/billing/payout-account/availability"), AllowAnonymous]
    public Task<PayoutAvailability> Availability(CancellationToken ct) => mediator.Send(new GetAvailabilityQuery(), ct);
    public sealed record DeactivateInput(Guid? ExpectedVersion);
    public sealed record ReviewInput(Guid? ExpectedVersion, string? Reason);
}
