using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.CountVerificationCases;
public sealed record CountVerificationCasesQuery : IRequest<VerificationQueueCounts>;
