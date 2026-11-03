using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent;
public sealed record AllowanceRegisterExistingConcurrentCommand(AllowanceBaselineInput input) : IRequest<int>;
