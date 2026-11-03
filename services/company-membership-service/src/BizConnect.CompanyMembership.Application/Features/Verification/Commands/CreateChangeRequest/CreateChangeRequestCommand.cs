using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.CreateChangeRequest;
// Owner
public sealed record CreateChangeRequestCommand(Guid CompanyId, ChangeRequestInput Input) : IRequest<VerificationCaseView>;
