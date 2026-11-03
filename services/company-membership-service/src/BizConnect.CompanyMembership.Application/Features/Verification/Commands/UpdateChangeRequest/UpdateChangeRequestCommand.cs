using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest;
public sealed record UpdateChangeRequestCommand(Guid CompanyId, Guid CaseId, ChangeRequestUpdateInput Input) : IRequest<VerificationCaseView>;
