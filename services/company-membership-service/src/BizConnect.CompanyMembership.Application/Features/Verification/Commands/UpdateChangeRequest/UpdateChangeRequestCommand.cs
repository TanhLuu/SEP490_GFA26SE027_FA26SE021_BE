using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest;
public sealed record UpdateChangeRequestCommand(Guid CompanyId, Guid CaseId, ChangeRequestUpdateInput Input) : IRequest<VerificationCaseView>;
