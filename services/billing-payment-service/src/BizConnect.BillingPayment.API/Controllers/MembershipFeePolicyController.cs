using MediatR;
using CQRS = BizConnect.BillingPayment.Application.Features;
using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
[Route("api/internal/billing/membership-fee-policy")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipFeePolicyController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<MembershipFeePolicyResult> Resolve([FromQuery] Guid tenantId, [FromQuery] Guid membershipPackageId, CancellationToken ct)
    {
        // Caller cannot choose a price, charge type, status or historical/future evaluation time.
        BillingActor.Require(Request.Query.Keys.All(key => key.Equals("tenantId", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("membershipPackageId", StringComparison.OrdinalIgnoreCase)) && Request.Query.All(entry => entry.Value.Count == 1),
            400, "INVALID_MEMBERSHIP_FEE_POLICY_QUERY");
        return mediator.Send(new CQRS.MembershipFeePolicy.Queries.Resolve.ResolveQuery(tenantId, membershipPackageId), ct);
    }
}
