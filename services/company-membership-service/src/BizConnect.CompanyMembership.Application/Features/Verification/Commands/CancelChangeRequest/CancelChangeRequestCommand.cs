using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.CancelChangeRequest;
public sealed record CancelChangeRequestCommand(Guid CompanyId, Guid CaseId, VersionCommand Input) : IRequest<VerificationCaseView>;
