using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.GetMembershipQuotaUsage;
public sealed record GetMembershipQuotaUsageQuery(Guid TenantId) : IRequest<MembershipQuotaUsage>;
