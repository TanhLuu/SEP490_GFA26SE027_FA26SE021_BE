using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.RecallChangeRequest;
public sealed record RecallChangeRequestCommand(Guid CompanyId, Guid CaseId, VersionCommand Input) : IRequest<VerificationCaseView>;
