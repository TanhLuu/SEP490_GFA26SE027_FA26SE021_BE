using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.GetMembershipQuotaUsage;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore;
using BizConnect.Documents;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/memberships"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipsController(IMediator mediator) : ControllerBase
{
    [HttpGet("quota-usage")]
    public Task<MembershipQuotaUsage> QuotaUsage(Guid tenantId, CancellationToken ct) => mediator.Send(new GetMembershipQuotaUsageQuery(tenantId), ct);
    [HttpGet]
    public async Task<MembershipPage<MembershipSummary>> List(Guid tenantId, CancellationToken ct, [FromQuery] MembershipStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] DateTimeOffset? endsBefore = null, [FromQuery] string? search = null) => await mediator.Send(new ListTenantMembershipsQuery(tenantId, status, page, pageSize, endsBefore, search), ct);
    [HttpGet("{membershipId:guid}")]
    public async Task<MembershipSummary> Get(Guid tenantId, Guid membershipId, CancellationToken ct) => await mediator.Send(new GetTenantMembershipQuery(tenantId, membershipId), ct);
    [HttpGet("{membershipId:guid}/package-history")]
    public Task<IReadOnlyList<MemberPackageTerm>> PackageHistory(Guid tenantId, Guid membershipId, CancellationToken ct) => mediator.Send(new BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory.MemberPackageHistoryQuery(tenantId, membershipId), ct);
    [HttpGet("{membershipId:guid}/profile")]
    public Task<MemberProfile> Profile(Guid tenantId, Guid membershipId, CancellationToken ct) => mediator.Send(new BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet.MemberGetQuery(tenantId, membershipId), ct);
    [ProtectedDocumentPages]
    [HttpGet("{membershipId:guid}/documents/{documentId:guid}/view")]
    public async Task<IActionResult> ViewDocument(Guid tenantId, Guid membershipId, Guid documentId, CancellationToken ct)
    {
        var file = await mediator.Send(new BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument.MemberViewDocumentQuery(tenantId, membershipId, documentId), ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Disposition"] = "inline";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        return File(file.Bytes, file.ContentType);
    }

    [HttpGet("{membershipId:guid}/history")]
    public Task<IReadOnlyList<MembershipHistoryView>> History(Guid tenantId, Guid membershipId, CancellationToken ct) => mediator.Send(new GetMembershipHistoryQuery(tenantId, membershipId), ct);
    [HttpPost("{membershipId:guid}/suspend")]
    public Task<MembershipView> Suspend(Guid tenantId, Guid membershipId, MembershipActionInput input, CancellationToken ct) => mediator.Send(new TransitionMembershipCommand(tenantId, membershipId, MembershipStatus.SUSPENDED, input), ct);
    [HttpPost("{membershipId:guid}/restore")]
    public Task<MembershipView> Restore(Guid tenantId, Guid membershipId, VersionCommand input, CancellationToken ct) => mediator.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore.MembershipRestoreCommand(tenantId, membershipId, input), ct);
    [HttpPost("{membershipId:guid}/cancel")]
    public Task<MembershipView> Cancel(Guid tenantId, Guid membershipId, MembershipActionInput input, CancellationToken ct) => mediator.Send(new TransitionMembershipCommand(tenantId, membershipId, MembershipStatus.CANCELLED, input), ct);
    [HttpPost("{membershipId:guid}/package-subscriptions/{subscriptionId:guid}/cancel")]
    public Task<PackageSubscriptionView> CancelPurchase(Guid tenantId, Guid membershipId, Guid subscriptionId, CancellationToken ct) => mediator.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel.PackageAssociationCancelCommand(tenantId, membershipId, subscriptionId), ct);
}
