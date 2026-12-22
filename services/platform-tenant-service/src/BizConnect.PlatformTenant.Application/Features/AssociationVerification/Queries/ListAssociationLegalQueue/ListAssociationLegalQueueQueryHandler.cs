using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.Storage;
using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ListAssociationLegalQueue;
public sealed class ListAssociationLegalQueueQueryHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<ListAssociationLegalQueueQuery, PagedResponse<AssociationVerificationQueueItem>>
{
    public async Task<PagedResponse<AssociationVerificationQueueItem>> Handle(ListAssociationLegalQueueQuery request, CancellationToken ct)
    {
        var status = request.Status;
        Platform();
        if (request.Page < 1 || request.PageSize is < 1 or > 100 || (long)(request.Page - 1) * request.PageSize > int.MaxValue)
            throw new ApplicationValidationException("Invalid page or page size.", "INVALID_PAGE");
        AssociationVerificationStatus[]? filter;
        if (status is null)
            filter = [SUBMITTED];
        else if (status == "ALL")
            filter = null;
        else if (status == "OPEN")
            filter = [DRAFT, SUBMITTED, NEED_MORE_INFO];
        else if (Enum.TryParse<AssociationVerificationStatus>(status, out var parsed) && Enum.IsDefined(parsed) && status == parsed.ToString())
            filter = [parsed];
        else
            throw new ApplicationValidationException("Unknown status.", "INVALID_STATUS");
        var now = clock.GetUtcNow();
        var (rows, total) = await reader.QueueAsync(filter, request.DueBy?.ToUniversalTime(), request.Page, request.PageSize, ct, PlatformReview.Cutoff(request.ReviewOverdue, now));
        var items = rows.Select(x => new AssociationVerificationQueueItem(x.Verification.VerificationId, x.Verification.TenantId, x.TenantName, x.TenantStatus.ToString(), x.Verification.Kind, x.Verification.Status, x.Verification.SubmittedAt, x.Verification.DueAt, x.Verification.IsOverdue(now), x.DocumentCount, x.Verification.UpdatedAt, x.Verification.Severity, x.Verification.DecidedAt, x.SelfSubmitted)).ToArray();
        return new(items, request.Page, request.PageSize, total, (int)Math.Ceiling(total / (double)request.PageSize));
    }
}
