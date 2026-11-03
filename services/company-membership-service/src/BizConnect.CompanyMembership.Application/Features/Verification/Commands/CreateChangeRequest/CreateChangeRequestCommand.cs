using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.CreateChangeRequest;
// Owner
public sealed record CreateChangeRequestCommand(Guid CompanyId, ChangeRequestInput Input) : IRequest<VerificationCaseView>;
