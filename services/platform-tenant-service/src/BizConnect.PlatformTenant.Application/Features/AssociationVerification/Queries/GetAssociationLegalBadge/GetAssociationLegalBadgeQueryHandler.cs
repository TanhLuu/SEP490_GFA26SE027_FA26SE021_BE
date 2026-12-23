using BizConnect.Storage;
using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegalBadge;
public sealed class GetAssociationLegalBadgeQueryHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<GetAssociationLegalBadgeQuery, AssociationLegalBadge>
{
    public async Task<AssociationLegalBadge> Handle(GetAssociationLegalBadgeQuery request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var now = clock.GetUtcNow();
        var verifiedAt = await reader.VerifiedAtAsync(tenantId, ct);
        var open = await OpenAsync(tenantId, ct, tracking: false);
        return new(tenantId, verifiedAt is not null, verifiedAt, open is { Kind: AssociationVerificationKind.REVERIFICATION, Severity: AssociationVerificationSeverity.SUSPEND } && open.IsOverdue(now));
    }
}
