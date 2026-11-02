using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;
public sealed record AllowanceConsumeCommand(AllowanceConsumeInput input) : IRequest<AllowanceDecision>;
