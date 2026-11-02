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

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ListAssociationLegalQueue;
public sealed class ListAssociationLegalQueueQueryHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<ListAssociationLegalQueueQuery, IReadOnlyList<AssociationVerificationQueueItem>>
{
    public async Task<IReadOnlyList<AssociationVerificationQueueItem>> Handle(ListAssociationLegalQueueQuery request, CancellationToken ct)
    {
        var status = request.status;
        Platform();
        AssociationVerificationStatus[] filter;
        if (status is null)
            filter = [SUBMITTED];
        else if (status == "OPEN")
            filter = [DRAFT, SUBMITTED, NEED_MORE_INFO];
        else if (Enum.TryParse<AssociationVerificationStatus>(status, out var parsed) && Enum.IsDefined(parsed) && status == parsed.ToString())
            filter = [parsed];
        else
            throw new ApplicationValidationException("Unknown status.", "INVALID_STATUS");
        var now = clock.GetUtcNow();
        var rows = await reader.QueueAsync(filter, ct);
        return rows.Select(x => new AssociationVerificationQueueItem(x.Verification.VerificationId, x.Verification.TenantId, x.TenantName, x.TenantStatus.ToString(), x.Verification.Kind, x.Verification.Status, x.Verification.SubmittedAt, x.Verification.DueAt, x.Verification.IsOverdue(now), x.DocumentCount, x.Verification.UpdatedAt)).ToArray();
    }
}
