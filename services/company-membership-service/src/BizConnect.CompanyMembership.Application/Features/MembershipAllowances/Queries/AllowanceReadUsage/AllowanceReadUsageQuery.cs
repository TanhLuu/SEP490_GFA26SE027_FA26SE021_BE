using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceReadUsage;
public sealed record AllowanceReadUsageQuery(Guid tenant, Guid company) : IRequest<MembershipAllowancesView>;
