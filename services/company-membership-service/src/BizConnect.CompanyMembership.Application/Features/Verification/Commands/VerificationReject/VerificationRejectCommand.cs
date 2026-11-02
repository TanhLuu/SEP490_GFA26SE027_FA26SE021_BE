using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationReject;
public sealed record VerificationRejectCommand(Guid caseId, VerificationDecisionInput input) : IRequest<VerificationCaseView>;
