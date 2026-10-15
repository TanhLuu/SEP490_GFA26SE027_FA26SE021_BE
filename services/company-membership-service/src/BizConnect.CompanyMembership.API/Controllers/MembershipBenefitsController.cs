using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/admin/membership-benefit-definitions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipBenefitDefinitionsController(MembershipBenefitService benefits) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<AdminBenefitDefinition>> List(CancellationToken ct) => benefits.AdminDefinitionsAsync(ct);
    [HttpPut("{code}")] public Task<MembershipBenefitDefinition> Update(string code, BenefitDefinitionUpdateInput input, CancellationToken ct) =>
        benefits.UpdateDefinitionAsync(code, input, ct);
    [HttpPost("{code}/activate")] public Task<MembershipBenefitDefinition> Activate(string code, VersionCommand input, CancellationToken ct) =>
        benefits.SetDefinitionStatusAsync(code, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED"), ActiveStatus.ACTIVE, ct);
    [HttpPost("{code}/deactivate")] public Task<MembershipBenefitDefinition> Deactivate(string code, VersionCommand input, CancellationToken ct) =>
        benefits.SetDefinitionStatusAsync(code, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED"), ActiveStatus.INACTIVE, ct);
}

[ApiController, Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipBenefitsController(MembershipBenefitService benefits) : ControllerBase
{
    [HttpGet("api/membership-benefit-definitions")]
    public Task<IReadOnlyList<MembershipBenefitDefinition>> Definitions(CancellationToken ct) =>
        benefits.DefinitionsAsync(ct);
    [HttpGet("api/companies/{companyId:guid}/tenants/{tenantId:guid}/membership-benefits")]
    public Task<MembershipBenefitsView> Owner(Guid companyId, Guid tenantId, CancellationToken ct) =>
        benefits.UsageAsync(tenantId, companyId, false, ct);
    [HttpGet("api/association/tenants/{tenantId:guid}/companies/{companyId:guid}/membership-benefits")]
    public Task<MembershipBenefitsView> Association(Guid tenantId, Guid companyId, CancellationToken ct) =>
        benefits.UsageAsync(tenantId, companyId, true, ct);
}

[ApiController, Route("api/internal/membership-benefits")]
[Authorize(AuthenticationSchemes = Security.MembershipBenefitAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalMembershipBenefitsController(MembershipBenefitService benefits) : ControllerBase
{
    private void Bind(Guid tenant, Guid company, string? service = null)
    {
        Rules.Require(User.FindFirst("tenant_id")?.Value == tenant.ToString("D")
            && User.FindFirst("company_id")?.Value == company.ToString("D")
            && (service is null || User.FindFirst("sub")?.Value == service), 403, "BENEFIT_CALLER_FORBIDDEN");
    }
    [HttpPost("consume")] public async Task<BenefitDecision> Consume(BenefitConsumeInput input, CancellationToken ct)
    {
        Bind(input.TenantId, input.CompanyId, input.SourceService);
        var result = await benefits.ConsumeAsync(input, ct);
        if (!result.Allowed) throw new BusinessException(403, result.Code!);
        return result;
    }
    [HttpPost("release")] public Task<BenefitDecision> Release(BenefitConsumeInput input, CancellationToken ct)
    { Bind(input.TenantId, input.CompanyId, input.SourceService); return benefits.ReleaseAsync(input, ct); }
    [HttpPost("existing-concurrent")] public Task<int> Existing(BenefitBaselineInput input, CancellationToken ct)
    { Bind(input.TenantId, input.CompanyId, input.SourceService); return benefits.RegisterExistingConcurrentAsync(input, ct); }
    [HttpGet("companies/{companyId:guid}/tenants/{tenantId:guid}")]
    public Task<MembershipBenefitsView> Usage(Guid companyId, Guid tenantId, CancellationToken ct)
    { Bind(tenantId, companyId); return benefits.ReadUsageAsync(tenantId, companyId, ct); }
}
