using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListVerificationCases;
public sealed record ListVerificationCasesQuery(VerificationCaseKind? Kind, VerificationCaseStatus? Status, bool Overdue, string? Search, int Page, int PageSize, Guid? CompanyId = null, bool Review = false, bool ReviewOverdue = false) : IRequest<VerificationCasePage>;
