using BizConnect.CompanyMembership.Application.Business;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipPackagePurchasesController(MembershipPackageService service) : ControllerBase
{
    [HttpGet("renewal-preview")]
    public Task<MembershipRenewalPreview> RenewalPreview(Guid companyId, Guid membershipId, CancellationToken ct)
        => service.RenewalPreviewAsync(companyId, membershipId, ct);
    [HttpPost("renew")]
    public Task<PackagePurchaseResult> Renew(Guid companyId, Guid membershipId, RenewMembershipPackageInput input, CancellationToken ct)
        => service.RenewAsync(companyId, membershipId, input, ct);
    [HttpPost("change-plan")]
    public Task<PackagePurchaseResult> ChangePlan(Guid companyId, Guid membershipId, ChangeMembershipPackageInput input, CancellationToken ct)
        => service.ChangePlanAsync(companyId, membershipId, input, ct);
    [HttpPost("{subscriptionId:guid}/activate-now")]
    public Task<PackageSubscriptionView> ActivateNow(Guid companyId, Guid membershipId, Guid subscriptionId, ApplyMembershipPackageInput input, CancellationToken ct)
        => service.ActivateNowAsync(companyId, membershipId, subscriptionId, input, ct);
    [HttpPost("{subscriptionId:guid}/reconcile")]
    public Task<PackageSubscriptionView> Reconcile(Guid companyId, Guid membershipId, Guid subscriptionId, CancellationToken ct)
        => service.ReconcileAsync(companyId, membershipId, subscriptionId, ct);
    [HttpPost("{subscriptionId:guid}/cancel")]
    public Task<PackageSubscriptionView> Cancel(Guid companyId, Guid membershipId, Guid subscriptionId, CancellationToken ct)
        => service.CancelAsync(companyId, membershipId, subscriptionId, ct);
    [HttpGet] public Task<IReadOnlyList<PackageSubscriptionView>> History(Guid companyId, Guid membershipId, CancellationToken ct)
        => service.HistoryAsync(companyId, membershipId, ct);
    [HttpPost] public Task<PackagePurchaseResult> Purchase(Guid companyId, Guid membershipId, PackagePurchaseInput input, CancellationToken ct)
        => service.PurchaseAsync(companyId, membershipId, input, ct);
    [HttpPost("{subscriptionId:guid}/billing-invoice/retry")]
    public Task<PackagePurchaseResult> Retry(Guid companyId, Guid membershipId, Guid subscriptionId, CancellationToken ct)
        => service.RetryAsync(companyId, membershipId, subscriptionId, ct);
}
