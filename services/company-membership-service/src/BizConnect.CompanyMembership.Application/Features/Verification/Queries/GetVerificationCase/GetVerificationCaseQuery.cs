using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetVerificationCase;
public sealed record GetVerificationCaseQuery(Guid CaseId) : IRequest<VerificationCaseView>;
