using BizConnect.CompanyMembership.Application.Business;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipPackagePurchasesController(MembershipPackageService service) : ControllerBase
{
    [HttpPost("{subscriptionId:guid}/reconcile")]
    public Task<PackageSubscriptionView> Reconcile(Guid companyId, Guid membershipId, Guid subscriptionId, CancellationToken ct)
        => service.ReconcileAsync(companyId, membershipId, subscriptionId, ct);
    [HttpPost("{subscriptionId:guid}/cancel")]
    public Task<PackageSubscriptionView> Cancel(Guid companyId, Guid membershipId, Guid subscriptionId, PackageCancellationInput input, CancellationToken ct)
        => service.CancelAsync(companyId, membershipId, subscriptionId, input.Reason, ct);
    [HttpGet] public Task<IReadOnlyList<PackageSubscriptionView>> History(Guid companyId, Guid membershipId, CancellationToken ct)
        => service.HistoryAsync(companyId, membershipId, ct);
    [HttpPost] public Task<PackagePurchaseResult> Purchase(Guid companyId, Guid membershipId, PackagePurchaseInput input, CancellationToken ct)
        => service.PurchaseAsync(companyId, membershipId, input, ct);
    [HttpPost("{subscriptionId:guid}/billing-invoice/retry")]
    public Task<PackagePurchaseResult> Retry(Guid companyId, Guid membershipId, Guid subscriptionId, CancellationToken ct)
        => service.RetryAsync(companyId, membershipId, subscriptionId, ct);
}
