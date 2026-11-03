using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.OpenReverification;
// Platform
public sealed record OpenReverificationCommand(Guid CompanyId, ReverificationInput Input) : IRequest<VerificationCaseView>;
