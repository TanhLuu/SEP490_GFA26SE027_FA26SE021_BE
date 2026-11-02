using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public sealed record MembershipAllowancesView(Guid TenantId, Guid CompanyId, Guid MembershipId, Guid SubscriptionId, IReadOnlyList<MembershipAllowanceView> Allowances, int? MaxQuestionChars = null);
