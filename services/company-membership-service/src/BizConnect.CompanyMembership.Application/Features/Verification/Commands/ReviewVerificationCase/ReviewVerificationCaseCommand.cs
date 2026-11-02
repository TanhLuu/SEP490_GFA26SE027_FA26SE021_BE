using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.ReviewVerificationCase;
public sealed record ReviewVerificationCaseCommand(Guid CaseId, string Action, VerificationDecisionInput Input) : IRequest<VerificationCaseView>;
