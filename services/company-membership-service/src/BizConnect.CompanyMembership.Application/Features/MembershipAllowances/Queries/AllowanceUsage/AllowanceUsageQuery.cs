using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceUsage;
public sealed record AllowanceUsageQuery(Guid tenant, Guid company, bool association) : IRequest<MembershipAllowancesView>;
