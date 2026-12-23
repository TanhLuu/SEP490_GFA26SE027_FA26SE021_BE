using System.Linq.Expressions;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;

/// <summary>One support request row, the same for every list (sent, platform queue and association inbox).</summary>
internal static class SupportListItems
{
    // The newest reply (system lines left out) tells each side whose turn it is without opening the request.
    public static Expression<Func<SupportRequest, SupportRequestListItemResponse>> From(PlatformTenantDbContext db) =>
        r => new SupportRequestListItemResponse(
            r.SupportRequestId, r.TenantId, r.Subject, r.Status, r.CreatedAt, r.ResolvedAt, r.RequesterCompanyId, r.RecipientTenantId,
            db.TenantProfiles.Where(p => p.TenantId == r.RecipientTenantId).Select(p => p.DisplayName).FirstOrDefault(),
            db.SupportMessages.Where(m => m.SupportRequestId == r.SupportRequestId && m.AuthorRole != SupportAuthorRole.SYSTEM).OrderByDescending(m => m.CreatedAt).Select(m => (SupportAuthorRole?)m.AuthorRole).FirstOrDefault(),
            db.SupportMessages.Where(m => m.SupportRequestId == r.SupportRequestId && m.AuthorRole != SupportAuthorRole.SYSTEM).Max(m => (DateTimeOffset?)m.CreatedAt));
}
