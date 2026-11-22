using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo;
public sealed record RequestVerificationInfoCommand(Guid CaseId, VerificationMoreInfoInput Input) : IRequest<VerificationCaseView>;
