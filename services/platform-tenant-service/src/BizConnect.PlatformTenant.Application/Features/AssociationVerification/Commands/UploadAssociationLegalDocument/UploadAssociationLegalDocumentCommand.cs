using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.UploadAssociationLegalDocument;
/// <param name="verificationId">The open dossier the file is for, with its version; both null when nothing is open yet.</param>
public sealed record UploadAssociationLegalDocumentCommand(Guid tenantId, Guid? verificationId, long? version, string documentType, string fileName, string mediaType, byte[] content) : IRequest<AssociationLegalView>;
