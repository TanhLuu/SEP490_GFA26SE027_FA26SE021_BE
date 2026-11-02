using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationStartReview;
public sealed record VerificationStartReviewCommand(Guid caseId, VersionCommand input) : IRequest<VerificationCaseView>;
