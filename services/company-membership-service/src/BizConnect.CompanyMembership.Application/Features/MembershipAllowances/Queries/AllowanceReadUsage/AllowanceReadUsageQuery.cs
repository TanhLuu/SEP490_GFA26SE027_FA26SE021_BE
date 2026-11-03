using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceReadUsage;
public sealed record AllowanceReadUsageQuery(Guid tenant, Guid company) : IRequest<MembershipAllowancesView>;
