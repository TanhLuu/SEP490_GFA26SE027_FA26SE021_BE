using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceFields;
public sealed record AllowanceFieldsQuery() : IRequest<IReadOnlyList<AllowanceField>>;
