using MediatR;
using BizConnect.CompanyMembership.Domain.Rules;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.TenantUsage.Queries.GetTenantUsage;
public sealed class GetTenantUsageQueryHandler(ICompanyDataStore store, ICompanyQueryStore queries, TimeProvider clock) : IRequestHandler<GetTenantUsageQuery, object>
{
    public async Task<object> Handle(GetTenantUsageQuery request, CancellationToken ct)
    {
        var tenantId = request.TenantId;
        var now = clock.GetUtcNow();
        var(start, end) = BizConnect.Time.VietnamTime.Month(now);
        var active = await queries.CountAsync<Membership>(x => x.TenantId == tenantId && x.Status == MembershipStatus.ACTIVE, ct);
        var reserved = await queries.CountAsync<Membership>(x => x.TenantId == tenantId && x.Status == MembershipStatus.PENDING_FEE, ct);
        var questions = await MonthlyAllowanceUsage.ReadAsync(store, tenantId, null, start, end, PackageAllowances.AiQuestions, ct);
        return new
        {
            TenantId = tenantId,
            ActiveMembers = active,
            ReservedMembers = reserved,
            ChatQuestionsUsed = questions,
            PeriodStart = start,
            PeriodEnd = end,
            ObservedAt = now
        };
    }
}
