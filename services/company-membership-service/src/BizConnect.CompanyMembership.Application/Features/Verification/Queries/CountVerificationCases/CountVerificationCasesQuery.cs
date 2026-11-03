using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.CountVerificationCases;
public sealed record CountVerificationCasesQuery : IRequest<VerificationQueueCounts>;
