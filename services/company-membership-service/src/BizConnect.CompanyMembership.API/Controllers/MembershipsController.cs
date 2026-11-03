using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/memberships"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipsController(IMediator mediator, MediatR.ISender names, MediatR.ISender profiles, MediatR.ISender lifecycle) : ControllerBase
{
    [HttpGet("quota-usage")]
    public Task<MembershipQuotaUsage> QuotaUsage(Guid tenantId, CancellationToken ct) => mediator.Send(new GetMembershipQuotaUsageQuery(tenantId), ct);
    [HttpGet]
    public async Task<MembershipPage<MembershipSummary>> List(Guid tenantId, CancellationToken ct, [FromQuery] MembershipStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => await names.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMembers.DisplayMembersQuery(await mediator.Send(new ListTenantMembershipsQuery(tenantId, status, page, pageSize), ct)), ct);
    [HttpGet("{membershipId:guid}")]
    public async Task<MembershipSummary> Get(Guid tenantId, Guid membershipId, CancellationToken ct) => await names.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMember.DisplayMemberQuery(await mediator.Send(new GetTenantMembershipQuery(tenantId, membershipId), ct)), ct);
    [HttpGet("{membershipId:guid}/package-history")]
    public Task<IReadOnlyList<MemberPackageTerm>> PackageHistory(Guid tenantId, Guid membershipId, CancellationToken ct) => profiles.Send(new BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory.MemberPackageHistoryQuery(tenantId, membershipId), ct);
    [HttpGet("{membershipId:guid}/profile")]
    public Task<MemberProfile> Profile(Guid tenantId, Guid membershipId, CancellationToken ct) => profiles.Send(new BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet.MemberGetQuery(tenantId, membershipId), ct);
    [HttpGet("{membershipId:guid}/documents/{documentId:guid}/view")]
    public async Task<IActionResult> ViewDocument(Guid tenantId, Guid membershipId, Guid documentId, CancellationToken ct)
    {
        var file = await profiles.Send(new BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument.MemberViewDocumentQuery(tenantId, membershipId, documentId), ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Disposition"] = "inline";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        return File(file.Bytes, file.ContentType);
    }

    [HttpGet("{membershipId:guid}/history")]
    public Task<IReadOnlyList<MembershipHistory>> History(Guid tenantId, Guid membershipId, CancellationToken ct) => mediator.Send(new GetMembershipHistoryQuery(tenantId, membershipId), ct);
    [HttpPost("{membershipId:guid}/suspend")]
    public Task<Membership> Suspend(Guid tenantId, Guid membershipId, MembershipActionInput input, CancellationToken ct) => mediator.Send(new TransitionMembershipCommand(tenantId, membershipId, MembershipStatus.SUSPENDED, input), ct);
    [HttpPost("{membershipId:guid}/restore")]
    public Task<Membership> Restore(Guid tenantId, Guid membershipId, VersionCommand input, CancellationToken ct) => lifecycle.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore.MembershipRestoreCommand(tenantId, membershipId, input), ct);
    [HttpPost("{membershipId:guid}/cancel")]
    public Task<Membership> Cancel(Guid tenantId, Guid membershipId, MembershipActionInput input, CancellationToken ct) => mediator.Send(new TransitionMembershipCommand(tenantId, membershipId, MembershipStatus.CANCELLED, input), ct);
    [HttpPost("{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel")]
    public Task<PackageSubscriptionView> CancelPurchase(Guid tenantId, Guid membershipId, Guid subscriptionId, [FromServices] MediatR.ISender packages, CancellationToken ct) => packages.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel.PackageAssociationCancelCommand(tenantId, membershipId, subscriptionId), ct);
}
