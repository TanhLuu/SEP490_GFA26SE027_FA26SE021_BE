using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAdminAssociationLegalDocument;
public sealed record ReadAdminAssociationLegalDocumentQuery(Guid tenantId, Guid documentId) : IRequest<AssociationVerificationFile>;
