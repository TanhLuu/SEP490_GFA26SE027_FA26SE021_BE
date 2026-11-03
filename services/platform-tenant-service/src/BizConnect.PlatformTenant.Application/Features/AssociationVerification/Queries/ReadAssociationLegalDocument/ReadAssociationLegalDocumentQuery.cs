using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAssociationLegalDocument;
public sealed record ReadAssociationLegalDocumentQuery(Guid tenantId, Guid documentId) : IRequest<AssociationVerificationFile>;
