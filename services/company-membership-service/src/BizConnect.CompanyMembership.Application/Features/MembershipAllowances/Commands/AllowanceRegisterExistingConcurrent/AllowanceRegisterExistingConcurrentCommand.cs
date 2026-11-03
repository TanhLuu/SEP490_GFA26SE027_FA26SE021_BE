using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent;
public sealed record AllowanceRegisterExistingConcurrentCommand(AllowanceBaselineInput input) : IRequest<int>;
