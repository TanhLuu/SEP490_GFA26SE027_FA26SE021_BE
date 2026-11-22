using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetVerificationCase;
public sealed record GetVerificationCaseQuery(Guid CaseId) : IRequest<VerificationCaseView>;
