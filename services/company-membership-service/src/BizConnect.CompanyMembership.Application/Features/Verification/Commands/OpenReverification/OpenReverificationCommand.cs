using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.OpenReverification;
// Platform
public sealed record OpenReverificationCommand(Guid CompanyId, ReverificationInput Input) : IRequest<VerificationCaseView>;
