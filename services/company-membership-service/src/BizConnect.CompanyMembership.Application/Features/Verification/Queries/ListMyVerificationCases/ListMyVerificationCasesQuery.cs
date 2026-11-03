using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListMyVerificationCases;
public sealed record ListMyVerificationCasesQuery(Guid CompanyId) : IRequest<IReadOnlyList<VerificationCaseView>>;
