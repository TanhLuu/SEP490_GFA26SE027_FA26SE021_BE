using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.DeleteAssociationLegalDocument;
public sealed record DeleteAssociationLegalDocumentCommand(Guid tenantId, Guid documentId, long version) : IRequest<AssociationLegalView>;
