using BizConnect.Storage;
using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAdminAssociationLegalDocument;
public sealed class ReadAdminAssociationLegalDocumentQueryHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<ReadAdminAssociationLegalDocumentQuery, AssociationVerificationFile>
{
    public async Task<AssociationVerificationFile> Handle(ReadAdminAssociationLegalDocumentQuery request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var documentId = request.documentId;
        Platform();
        return await ReadLegalFileAsync(tenantId, documentId, ct);
    }
}
