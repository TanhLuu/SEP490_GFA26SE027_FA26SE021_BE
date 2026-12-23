using BizConnect.CompanyMembership.Application.Features.Verification;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument;
/// <param name="CaseId">Null: the owner adds optional documents on their own, and this first file opens the dossier.</param>
public sealed record UploadVerificationDocumentCommand(Guid CompanyId, Guid? CaseId, long? Version, string Type, string Name, string ContentType, Stream Content) : IRequest<CompanyVerificationDocumentView>;
