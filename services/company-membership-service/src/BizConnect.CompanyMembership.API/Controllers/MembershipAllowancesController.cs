using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipAllowancesController(MembershipAllowanceService benefits) : ControllerBase
{
    [HttpGet("api/association/tenants/{tenantId:guid}/ai-question-limit")]
    public async Task<object> QuestionLimit(Guid tenantId, CancellationToken ct) =>
        new { MaxQuestionsPerMemberMonth = await benefits.AssociationQuestionLimitAsync(tenantId, ct) };

    [HttpGet("api/membership-allowance-fields")]
    public Task<IReadOnlyList<AllowanceField>> Definitions(CancellationToken ct) =>
        benefits.FieldsAsync(ct);
    [HttpGet("api/companies/{companyId:guid}/tenants/{tenantId:guid}/membership-allowances")]
    public Task<MembershipAllowancesView> Owner(Guid companyId, Guid tenantId, CancellationToken ct) =>
        benefits.UsageAsync(tenantId, companyId, false, ct);
    [HttpGet("api/association/tenants/{tenantId:guid}/companies/{companyId:guid}/membership-allowances")]
    public Task<MembershipAllowancesView> Association(Guid tenantId, Guid companyId, CancellationToken ct) =>
        benefits.UsageAsync(tenantId, companyId, true, ct);
}

[ApiController, Route("api/internal/membership-allowances")]
[Authorize(AuthenticationSchemes = Security.MembershipBenefitAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalMembershipAllowancesController(MembershipAllowanceService benefits) : ControllerBase
{
    private void Bind(Guid tenant, Guid company, string? service = null)
    {
        Rules.Require(User.FindFirst("tenant_id")?.Value == tenant.ToString("D")
            && User.FindFirst("company_id")?.Value == company.ToString("D")
            && (service is null || User.FindFirst("sub")?.Value == service), 403, "BENEFIT_CALLER_FORBIDDEN");
    }
    [HttpPost("consume")] public async Task<AllowanceDecision> Consume(AllowanceConsumeInput input, CancellationToken ct)
    {
        Bind(input.TenantId, input.CompanyId, input.SourceService);
        var result = await benefits.ConsumeAsync(input, ct);
        if (!result.Allowed) throw new BusinessException(403, result.Code!);
        return result;
    }
    [HttpPost("release")] public Task<AllowanceDecision> Release(AllowanceConsumeInput input, CancellationToken ct)
    { Bind(input.TenantId, input.CompanyId, input.SourceService); return benefits.ReleaseAsync(input, ct); }
    [HttpPost("existing-concurrent")] public Task<int> Existing(AllowanceBaselineInput input, CancellationToken ct)
    { Bind(input.TenantId, input.CompanyId, input.SourceService); return benefits.RegisterExistingConcurrentAsync(input, ct); }
    [HttpGet("companies/{companyId:guid}/tenants/{tenantId:guid}")]
    public Task<MembershipAllowancesView> Usage(Guid companyId, Guid tenantId, CancellationToken ct)
    { Bind(tenantId, companyId); return benefits.ReadUsageAsync(tenantId, companyId, ct); }
}
