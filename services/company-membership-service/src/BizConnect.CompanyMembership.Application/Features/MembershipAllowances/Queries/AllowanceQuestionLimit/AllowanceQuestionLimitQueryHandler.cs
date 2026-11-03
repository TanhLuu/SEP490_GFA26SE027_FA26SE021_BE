using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceQuestionLimit;
public sealed class AllowanceQuestionLimitQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null) : MembershipAllowanceContext(store, actor, clock, tenants, mediator, platformQuota, assistant), IRequestHandler<AllowanceQuestionLimitQuery, long>
{
    public async Task<long> Handle(AllowanceQuestionLimitQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        return platformQuota is not null ? await platformQuota.AiQuestionsAsync(tenant, ct) : throw new BusinessException(503, "PLATFORM_QUOTA_UNAVAILABLE");
    }
}
