using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListMyVerificationCases;
public sealed record ListMyVerificationCasesQuery(Guid CompanyId) : IRequest<IReadOnlyList<VerificationCaseView>>;
