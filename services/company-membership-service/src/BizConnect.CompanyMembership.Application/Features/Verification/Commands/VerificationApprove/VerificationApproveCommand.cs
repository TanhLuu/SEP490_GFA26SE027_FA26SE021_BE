using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationApprove;
public sealed record VerificationApproveCommand(Guid caseId, VerificationDecisionInput input) : IRequest<VerificationCaseView>;
