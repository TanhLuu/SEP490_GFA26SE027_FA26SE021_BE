using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota;
public interface IPlatformMembershipQuota
{
    Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct);
    Task<long> AiQuestionsAsync(Guid tenant, CancellationToken ct) => throw new BusinessException(503, "PLATFORM_QUOTA_UNAVAILABLE");
}
