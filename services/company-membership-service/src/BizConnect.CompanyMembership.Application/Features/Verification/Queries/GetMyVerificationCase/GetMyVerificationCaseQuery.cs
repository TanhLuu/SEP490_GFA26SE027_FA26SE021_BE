using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetMyVerificationCase;
public sealed record GetMyVerificationCaseQuery(Guid CompanyId, Guid CaseId) : IRequest<VerificationCaseView>;
