using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetAvailability;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.BillingPayment.API.Controllers;
[ApiController, Authorize, RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PayoutAccountsController(IMediator mediator) : ControllerBase
{
    [HttpGet("api/admin/billing/payout-account")]
    public Task<PayoutAccountView> Platform(CancellationToken ct) => mediator.Send(new GetPayoutAccountQuery(null), ct);
    [HttpPut("api/admin/billing/payout-account")]
    public Task<PayoutAccountView> SavePlatform(PayoutAccountInput input, CancellationToken ct) => mediator.Send(new SavePayoutAccountCommand(null, input), ct);
    [HttpGet("api/billing/payout-account")]
    public Task<PayoutAccountView> Tenant([FromQuery] Guid tenantId, CancellationToken ct) => mediator.Send(new GetPayoutAccountQuery(tenantId), ct);
    [HttpPut("api/billing/payout-account")]
    public Task<PayoutAccountView> SaveTenant([FromQuery] Guid tenantId, PayoutAccountInput input, CancellationToken ct) => mediator.Send(new SavePayoutAccountCommand(tenantId, input), ct);
    [HttpPost("api/billing/payout-account/deactivate")]
    public Task<PayoutAccountView> Deactivate([FromQuery] Guid tenantId, DeactivateInput input, CancellationToken ct) => mediator.Send(new DeactivatePayoutAccountCommand(tenantId, input.ExpectedVersion), ct);
    // Onboarding needs anonymous availability only, never merchant IDs or encrypted keys.
    [HttpGet("api/billing/payout-account/availability"), AllowAnonymous]
    public Task<PayoutAvailability> Availability(CancellationToken ct) => mediator.Send(new GetAvailabilityQuery(), ct);
    public sealed record DeactivateInput(Guid? ExpectedVersion);
}
