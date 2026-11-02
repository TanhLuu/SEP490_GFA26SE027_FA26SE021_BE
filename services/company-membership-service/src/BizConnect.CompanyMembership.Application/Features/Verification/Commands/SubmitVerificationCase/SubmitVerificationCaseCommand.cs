using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.SubmitVerificationCase;
public sealed record SubmitVerificationCaseCommand(Guid CompanyId, Guid CaseId, VersionCommand Input) : IRequest<VerificationCaseView>;
