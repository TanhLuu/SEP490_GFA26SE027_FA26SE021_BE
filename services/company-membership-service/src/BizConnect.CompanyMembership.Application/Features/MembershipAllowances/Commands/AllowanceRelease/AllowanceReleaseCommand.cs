using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease;
public sealed record AllowanceReleaseCommand(AllowanceConsumeInput input) : IRequest<AllowanceDecision>;
