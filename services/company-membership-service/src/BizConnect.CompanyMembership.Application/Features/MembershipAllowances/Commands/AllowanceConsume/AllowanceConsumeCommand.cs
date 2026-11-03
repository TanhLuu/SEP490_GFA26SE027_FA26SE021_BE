using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;
public sealed record AllowanceConsumeCommand(AllowanceConsumeInput input) : IRequest<AllowanceDecision>;
