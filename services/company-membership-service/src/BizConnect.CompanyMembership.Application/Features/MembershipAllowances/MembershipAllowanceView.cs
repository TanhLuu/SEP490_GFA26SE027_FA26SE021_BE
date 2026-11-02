using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public sealed record MembershipAllowanceView(string FieldName, string Name, string Unit, long? Limit, long Used, long? Remaining, DateTimeOffset? PeriodEnd);
