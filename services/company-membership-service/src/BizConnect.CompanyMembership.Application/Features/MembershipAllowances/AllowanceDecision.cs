using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public sealed record AllowanceDecision(bool Allowed, long? Limit, long Used, long? Remaining, DateTimeOffset? PeriodEnd, string? Code = null, bool Duplicate = false, Guid? ConsumptionId = null);
