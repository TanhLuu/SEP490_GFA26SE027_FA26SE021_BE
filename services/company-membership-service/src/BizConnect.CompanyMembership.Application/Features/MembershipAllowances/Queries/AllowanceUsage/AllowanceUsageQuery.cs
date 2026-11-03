using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceUsage;
public sealed record AllowanceUsageQuery(Guid tenant, Guid company, bool association) : IRequest<MembershipAllowancesView>;
