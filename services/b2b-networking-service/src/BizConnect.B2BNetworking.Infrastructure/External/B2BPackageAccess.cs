using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnections;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.External;

public sealed class B2BPackageAccess(B2BNetworkingDbContext db, PrivateAuthorityClient platform,
    ICurrentActor actor, ICompanyAuthority companies) : IB2BPackageAccess
{
    private sealed record Snapshot(Guid TenantId, string Code, bool IsEnabled, DateTimeOffset EvaluatedAt, DateTimeOffset ValidUntil);
    private static Guid? Id(object request, string property) => request.GetType().GetProperty(property)?.GetValue(request) as Guid?;

    private async Task<bool> EnabledAsync(Guid tenant, CancellationToken ct)
    {
        var result = await platform.GetAsync<Snapshot>("platform-tenant-service",
            $"api/internal/package-capabilities/tenants/{tenant:D}/B2B_NETWORKING", "tenant_id", tenant, ct);
        var now = DateTimeOffset.UtcNow;
        if (result.TenantId != tenant || result.Code != "B2B_NETWORKING" || result.EvaluatedAt > now.AddSeconds(15)
            || result.ValidUntil <= result.EvaluatedAt || result.ValidUntil > result.EvaluatedAt.AddSeconds(10) || now >= result.ValidUntil)
            throw new RequestFailure(503, "PLATFORM_CAPABILITY_INVALID");
        return result.IsEnabled;
    }

    public Task<bool> IsTenantEnabledAsync(Guid tenant, CancellationToken ct) => EnabledAsync(tenant, ct);

    /// <param name="noTenant">Reason when no association is left to check: the membership is missing, not the package.</param>
    private async Task RequireAnyAsync(IEnumerable<Guid> tenants, CancellationToken ct, string noTenant = "ACTIVE_MEMBERSHIP_REQUIRED")
    {
        var scopes = tenants.Distinct().ToArray();
        if (scopes.Length == 0) throw new RequestFailure(403, noTenant);
        RequestFailure? unavailable = null;
        foreach (var tenant in scopes)
        {
            try { if (await EnabledAsync(tenant, ct)) return; }
            catch (RequestFailure e) when (e.Status == 503) { unavailable = e; }
        }
        if (unavailable is not null) throw unavailable;
        throw new RequestFailure(403, "B2B_PACKAGE_DISABLED");
    }

    private Task<Guid[]> MembershipsAsync(Guid company, CancellationToken ct) => db.Memberships.AsNoTracking()
        .Where(m => m.CompanyId == company && m.Status == "ACTIVE").Select(m => m.TenantId).Distinct().ToArrayAsync(ct);

    public async Task RequireCompanyAsync(Guid company, CancellationToken ct)
    {
        if (!await companies.RefreshAsync(company, ct)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
        // The scanned company, not the caller.
        await RequireAnyAsync(await MembershipsAsync(company, ct), ct, "ELIGIBLE_TARGET_COMPANY_REQUIRED");
    }

    public async Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct)
    {
        if (!await companies.RefreshAsync(company, ct)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
        var row = await db.Conversations.AsNoTracking().SingleOrDefaultAsync(c => c.ConversationId == conversation
            && (c.CompanyAId == company || c.CompanyBId == company), ct)
            ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND");
        await RequireConnectionAsync(company, row.ConnectionId, ct);
    }

    private async Task RequireConnectionAsync(Guid company, Guid connection, CancellationToken ct)
    {
        if (!await db.Connections.AsNoTracking().AnyAsync(c => c.ConnectionId == connection
            && (c.CompanyAId == company || c.CompanyBId == company), ct)) throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
        var scopes = await db.ConnectionContexts.AsNoTracking().Where(c => c.ConnectionId == connection && c.TenantId != null)
            .Select(c => c.TenantId!.Value).Distinct().ToArrayAsync(ct);
        await RequireAnyAsync(scopes.Intersect(await MembershipsAsync(company, ct)), ct);
    }

    public async Task RequireAsync(object request, CancellationToken ct)
    {
        if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        var tenant = Id(request, "TenantId");
        var company = actor.CompanyId;
        if (company is { } own)
        {
            // One live sender snapshot covers both status and current memberships for this request.
            if (!await companies.RefreshAsync(own, ct)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
            var requested = Id(request, "OwnerCompanyId") ?? Id(request, "CompanyId");
            // Search filters may name a target company; their existing handler checks visibility.
            if (request.GetType().Name is not ("SearchBusinessNeedsQuery" or "GetCompanyDirectoryProfileQuery") && requested is { } id && id != own)
                throw new RequestFailure(403, "COMPANY_CONTEXT_MISMATCH");
            // Own relationship metadata survives leaving an association. Handlers still enforce
            // the Company owner and participant boundary. Writes, chat and discovery retain the live package gate.
            if (request is GetConnectionsQuery or GetConnectionQuery) return;
            var memberships = await MembershipsAsync(own, ct);
            if (tenant is { } explicitTenant)
            {
                if (!memberships.Contains(explicitTenant)) throw new RequestFailure(403, "ACTIVE_MEMBERSHIP_REQUIRED");
                await RequireAnyAsync([explicitTenant], ct); return;
            }
            if (request.GetType().GetProperty("AssociationScopeTenantIds")?.GetValue(request) is IEnumerable<Guid> selected)
            {
                var scopes = selected.Distinct().ToArray();
                foreach (var scope in scopes)
                {
                    if (!memberships.Contains(scope)) throw new RequestFailure(403, "ACTIVE_MEMBERSHIP_REQUIRED");
                    await RequireAnyAsync([scope], ct);
                }
                if (scopes.Length > 0) return;
            }
            if (Id(request, "BusinessNeedId") is { } need && request.GetType().Name is
                "ActivateBusinessNeedCommand" or "PauseBusinessNeedCommand" or "CloseBusinessNeedCommand" or "ChangeBusinessNeedExpiryCommand")
            {
                if (!await db.BusinessNeeds.AsNoTracking().AnyAsync(n => n.BusinessNeedId == need && n.CompanyId == own, ct))
                    throw new RequestFailure(404, "BUSINESS_NEED_NOT_FOUND");
                var scopes = await db.BusinessNeedScopes.AsNoTracking().Where(s => s.BusinessNeedId == need).Select(s => s.TenantId).ToArrayAsync(ct);
                foreach (var scope in scopes)
                {
                    if (!memberships.Contains(scope)) throw new RequestFailure(403, "ACTIVE_MEMBERSHIP_REQUIRED");
                    await RequireAnyAsync([scope], ct);
                }
                if (scopes.Length > 0) return;
            }
            var connection = Id(request, "ConnectionId");
            if (Id(request, "ConversationId") is { } conversation)
                connection = await db.Conversations.AsNoTracking().Where(c => c.ConversationId == conversation
                    && (c.CompanyAId == own || c.CompanyBId == own)).Select(c => (Guid?)c.ConnectionId).SingleOrDefaultAsync(ct)
                    ?? throw new RequestFailure(404, "CONVERSATION_NOT_FOUND");
            if (Id(request, "MeetingId") is { } meeting)
                connection = await db.Meetings.AsNoTracking().Where(m => m.MeetingId == meeting).Select(m => (Guid?)m.ConnectionId).SingleOrDefaultAsync(ct)
                    ?? throw new RequestFailure(404, "MEETING_NOT_FOUND");
            if (Id(request, "AttachmentId") is { } attachment)
                connection = await (from a in db.MessageAttachments.AsNoTracking()
                                    join m in db.Messages.AsNoTracking() on a.MessageId equals m.MessageId
                                    join c in db.Conversations.AsNoTracking() on m.ConversationId equals c.ConversationId
                                    where a.MessageAttachmentId == attachment && (c.CompanyAId == own || c.CompanyBId == own)
                                    select (Guid?)c.ConnectionId).SingleOrDefaultAsync(ct) ?? throw new RequestFailure(404, "ATTACHMENT_NOT_FOUND");
            if (connection is { } conn) { await RequireConnectionAsync(own, conn, ct); return; }
            if (Id(request, "IntroductionId") is { } introduction)
            {
                var intro = await db.BusinessIntroductions.AsNoTracking().SingleOrDefaultAsync(x => x.IntroductionId == introduction
                    && (x.FromCompanyId == own || x.ToCompanyId == own), ct) ?? throw new RequestFailure(404, "INTRODUCTION_NOT_FOUND");
                var shared = memberships.Intersect(await MembershipsAsync(intro.FromCompanyId, ct)).Intersect(await MembershipsAsync(intro.ToCompanyId, ct));
                await RequireAnyAsync(shared, ct, "SAME_TENANT_MEMBERSHIP_REQUIRED"); return;
            }
            await RequireAnyAsync(memberships, ct); return;
        }
        throw new RequestFailure(403, "COMPANY_OWNER_REQUIRED");
    }
}
