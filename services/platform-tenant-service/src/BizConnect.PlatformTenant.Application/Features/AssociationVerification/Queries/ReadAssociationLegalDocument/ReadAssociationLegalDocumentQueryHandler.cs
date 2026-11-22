using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAssociationLegalDocument;
public sealed class ReadAssociationLegalDocumentQueryHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<ReadAssociationLegalDocumentQuery, AssociationVerificationFile>
{
    public async Task<AssociationVerificationFile> Handle(ReadAssociationLegalDocumentQuery request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var documentId = request.documentId;
        var document = await files.FindAsync(documentId, null, tenantId, false, ct) ?? throw new NotFoundException("Document was not found.");
        return new(document.FileName, document.ContentType, await storage.ReadAsync(StorageKind, document.VerificationId, document.ObjectKey, document.ChecksumSha256, document.Size, ct));
    }
}
