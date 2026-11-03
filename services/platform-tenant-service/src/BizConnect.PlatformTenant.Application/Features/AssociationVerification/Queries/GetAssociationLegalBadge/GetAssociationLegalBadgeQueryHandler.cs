using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegalBadge;
public sealed class GetAssociationLegalBadgeQueryHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<GetAssociationLegalBadgeQuery, AssociationLegalBadge>
{
    public async Task<AssociationLegalBadge> Handle(GetAssociationLegalBadgeQuery request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var now = clock.GetUtcNow();
        var verifiedAt = await reader.VerifiedAtAsync(tenantId, ct);
        var open = await OpenAsync(tenantId, ct, tracking: false);
        return new(tenantId, verifiedAt is not null, verifiedAt, open is { Kind: AssociationVerificationKind.REVERIFICATION } && open.IsOverdue(now));
    }
}
