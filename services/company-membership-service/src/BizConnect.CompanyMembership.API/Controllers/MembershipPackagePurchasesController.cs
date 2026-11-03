using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageActivateNow;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageReconcile;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview;
using MediatR;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships/{membershipId:guid}/package-subscriptions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipPackagePurchasesController(MediatR.ISender service) : ControllerBase
{
    [HttpGet("renewal-preview")]
    public Task<MembershipRenewalPreview> RenewalPreview(Guid companyId, Guid membershipId, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview.PackageRenewalPreviewQuery(companyId, membershipId), ct);
    [HttpPost("renew")]
    public Task<PackagePurchaseResult> Renew(Guid companyId, Guid membershipId, RenewMembershipPackageInput input, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew.PackageRenewCommand(companyId, membershipId, input), ct);
    [HttpPost("change-plan")]
    public Task<PackagePurchaseResult> ChangePlan(Guid companyId, Guid membershipId, ChangeMembershipPackageInput input, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan.PackageChangePlanCommand(companyId, membershipId, input), ct);
    [HttpPost("{subscriptionId:guid}/activate-now")]
    public Task<PackageSubscriptionView> ActivateNow(Guid companyId, Guid membershipId, Guid subscriptionId, ApplyMembershipPackageInput input, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageActivateNow.PackageActivateNowCommand(companyId, membershipId, subscriptionId, input), ct);
    [HttpPost("{subscriptionId:guid}/reconcile")]
    public Task<PackageSubscriptionView> Reconcile(Guid companyId, Guid membershipId, Guid subscriptionId, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageReconcile.PackageReconcileCommand(companyId, membershipId, subscriptionId), ct);
    [HttpPost("{subscriptionId:guid}/cancel")]
    public Task<PackageSubscriptionView> Cancel(Guid companyId, Guid membershipId, Guid subscriptionId, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel.PackageCancelCommand(companyId, membershipId, subscriptionId), ct);
    [HttpGet]
    public Task<IReadOnlyList<PackageSubscriptionView>> History(Guid companyId, Guid membershipId, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory.PackageHistoryQuery(companyId, membershipId), ct);
    [HttpPost]
    public Task<PackagePurchaseResult> Purchase(Guid companyId, Guid membershipId, PackagePurchaseInput input, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase.PackagePurchaseCommand(companyId, membershipId, input), ct);
    [HttpPost("{subscriptionId:guid}/billing-invoice/retry")]
    public Task<PackagePurchaseResult> Retry(Guid companyId, Guid membershipId, Guid subscriptionId, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry.PackageRetryCommand(companyId, membershipId, subscriptionId), ct);
}
