using BizConnect.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.TenantUsage.Queries.GetTenantUsage;
using MediatR;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Route("api/internal/tenant-usage/{tenantId:guid}")]
[Authorize(AuthenticationSchemes = PlatformReadScheme)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalTenantUsageController(MediatR.IMediator mediator) : ControllerBase
{
    /// <summary>Platform machine scheme for read-only calls: scope <c>company.tenant-usage.read</c>.</summary>
    public const string PlatformReadScheme = "PlatformServiceRead";

    [HttpGet]
    public async Task<object> Read(Guid tenantId, CancellationToken ct)
    {
        Rules.Require(User.FindFirst("platform.tenant")?.Value == tenantId.ToString("D"), 403, "TENANT_SCOPE_MISMATCH");
        return await mediator.Send(new BizConnect.CompanyMembership.Application.Features.TenantUsage.Queries.GetTenantUsage.GetTenantUsageQuery(tenantId), ct);
    }

    /// <summary>Owner accounts of the active member companies, so Platform can tell them the association's status changed.</summary>
    [HttpGet("member-owner-accounts")]
    public async Task<object> MemberOwners(Guid tenantId, [FromQuery] Guid? after, CancellationToken ct)
    {
        Rules.Require(User.FindFirst("platform.tenant")?.Value == tenantId.ToString("D"), 403, "TENANT_SCOPE_MISMATCH");
        var page = await mediator.Send(new BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts.GetMemberOwnerAccountsQuery(tenantId, 1, After: after), ct);
        return new { page.AccountIds, page.NextAfter };
    }
}
