using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.UploadAssociationLegalDocument;
public sealed record UploadAssociationLegalDocumentCommand(Guid tenantId, long? version, string documentType, string fileName, string mediaType, byte[] content) : IRequest<AssociationLegalView>;
