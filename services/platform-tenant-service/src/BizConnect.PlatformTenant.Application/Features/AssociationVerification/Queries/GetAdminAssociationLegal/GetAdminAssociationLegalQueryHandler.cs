using BizConnect.Storage;
using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAdminAssociationLegal;
public sealed class GetAdminAssociationLegalQueryHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<GetAdminAssociationLegalQuery, AssociationLegalView>
{
    public async Task<AssociationLegalView> Handle(GetAdminAssociationLegalQuery request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        Platform();
        return await ReadLegalViewAsync(tenantId, ct);
    }
}
