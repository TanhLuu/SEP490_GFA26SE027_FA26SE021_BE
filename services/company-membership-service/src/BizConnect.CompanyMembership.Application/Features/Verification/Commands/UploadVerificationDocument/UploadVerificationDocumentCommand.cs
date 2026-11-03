using BizConnect.CompanyMembership.Application.Features.Verification;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument;
public sealed record UploadVerificationDocumentCommand(Guid CompanyId, Guid CaseId, long? Version, string Type, string Name, string ContentType, Stream Content) : IRequest<CompanyVerificationDocumentView>;
