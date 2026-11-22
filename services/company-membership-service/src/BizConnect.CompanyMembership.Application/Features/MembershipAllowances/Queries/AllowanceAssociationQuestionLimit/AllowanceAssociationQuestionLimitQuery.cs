using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit;
public sealed record AllowanceAssociationQuestionLimitQuery(Guid tenant) : IRequest<long>;
