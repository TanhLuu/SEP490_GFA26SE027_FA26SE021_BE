using BizConnect.Storage;
using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegal;
public sealed class GetAssociationLegalQueryHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<GetAssociationLegalQuery, AssociationLegalView>
{
    public async Task<AssociationLegalView> Handle(GetAssociationLegalQuery request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var types = await catalog.ListAsync(ct);
        return await ViewAsync(tenantId, types, ct);
    }
}
