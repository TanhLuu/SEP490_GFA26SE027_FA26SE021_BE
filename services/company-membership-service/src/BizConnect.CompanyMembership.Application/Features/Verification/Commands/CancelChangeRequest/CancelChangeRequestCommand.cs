using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.CancelChangeRequest;
public sealed record CancelChangeRequestCommand(Guid CompanyId, Guid CaseId, VersionCommand Input) : IRequest<VerificationCaseView>;
