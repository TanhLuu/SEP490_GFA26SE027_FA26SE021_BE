using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.ReviewVerificationCase;
public sealed record ReviewVerificationCaseCommand(Guid CaseId, string Action, VerificationDecisionInput Input) : IRequest<VerificationCaseView>;
