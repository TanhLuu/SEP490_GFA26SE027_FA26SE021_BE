using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationWithdraw;
public sealed record VerificationWithdrawCommand(Guid caseId, VerificationDecisionInput input) : IRequest<VerificationCaseView>;
