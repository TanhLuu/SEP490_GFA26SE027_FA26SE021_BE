using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetMyVerificationCase;
public sealed record GetMyVerificationCaseQuery(Guid CompanyId, Guid CaseId) : IRequest<VerificationCaseView>;
