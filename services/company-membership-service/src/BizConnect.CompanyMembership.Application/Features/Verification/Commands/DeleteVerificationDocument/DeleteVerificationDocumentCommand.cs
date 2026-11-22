using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.DeleteVerificationDocument;
public sealed record DeleteVerificationDocumentCommand(Guid CompanyId, Guid CaseId, Guid DocumentId, VersionCommand Input) : IRequest;
