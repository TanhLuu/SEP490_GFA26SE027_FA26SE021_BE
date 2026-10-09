using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Opportunities;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class OpportunityRepository(B2BNetworkingDbContext db) : IOpportunityRepository
{
    public Task<bool> EligibleAsync(Guid tenantId, Guid companyId, CancellationToken ct) =>
        db.Companies.AsNoTracking().AnyAsync(c => c.CompanyId == companyId && c.Status == "ACTIVE" &&
            db.Memberships.Any(m => m.CompanyId == companyId && m.TenantId == tenantId && m.Status == "ACTIVE"), ct);
    public Task<TradeOpportunity?> GetForMutationAsync(Guid tenantId, Guid opportunityId, CancellationToken ct) =>
        db.TradeOpportunities.Include(x => x.Requirements).SingleOrDefaultAsync(x => x.TradeOpportunityId == opportunityId && x.TenantId == tenantId, ct);
    public Task<TradeOpportunity?> GetByIdForMutationAsync(Guid opportunityId, CancellationToken ct) =>
        db.TradeOpportunities.SingleOrDefaultAsync(x => x.TradeOpportunityId == opportunityId, ct);
    public void Add(TradeOpportunity opportunity) => db.TradeOpportunities.Add(opportunity);
    public Task<bool> HasInvitationAsync(Guid opportunityId, Guid companyId, CancellationToken ct) =>
        db.OpportunityInvitations.AnyAsync(x => x.TradeOpportunityId == opportunityId && x.CompanyId == companyId, ct);
    public void Add(OpportunityInvitation invitation) => db.OpportunityInvitations.Add(invitation);
    public Task<OpportunityInvitation?> GetInvitationForMutationAsync(Guid invitationId, CancellationToken ct) =>
        db.OpportunityInvitations.SingleOrDefaultAsync(x => x.OpportunityInvitationId == invitationId, ct);

    public Task<PagedResult<TradeOpportunityView>> ListAsync(GetTradeOpportunitiesQuery query, CancellationToken ct)
    {
        var opportunities = db.TradeOpportunities.AsNoTracking().Where(x => x.TenantId == query.TenantId);
        if (query.Status is not null) opportunities = opportunities.Where(x => x.Status == query.Status);
        if (query.Visibility is not null) opportunities = opportunities.Where(x => x.Visibility == query.Visibility);
        return PageAsync(Filter(opportunities, query.Keyword, query.SourceType), query.Page, query.PageSize, ct);
    }
    public async Task<TradeOpportunityView?> GetManagedAsync(Guid tenantId, Guid opportunityId, CancellationToken ct)
    {
        var opportunity = await db.TradeOpportunities.AsNoTracking().Include(x => x.Requirements)
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.TradeOpportunityId == opportunityId, ct);
        return opportunity is null ? null : TradeOpportunityView.From(opportunity);
    }
    private IQueryable<TradeOpportunity> Visible(Guid companyId, DateTimeOffset now) =>
        db.TradeOpportunities.AsNoTracking().Where(x => x.Status == "OPEN" &&
            (x.ValidUntil == null || now < x.ValidUntil) &&
            db.Companies.Any(c => c.CompanyId == companyId && c.Status == "ACTIVE") &&
            db.Memberships.Any(m => m.CompanyId == companyId && m.TenantId == x.TenantId && m.Status == "ACTIVE") &&
            (x.Visibility == "MEMBERS_ONLY" || x.Visibility == "INVITED_ONLY" &&
                db.OpportunityInvitations.Any(i => i.TradeOpportunityId == x.TradeOpportunityId && i.CompanyId == companyId &&
                    (i.Status == "PENDING" || i.Status == "ACCEPTED"))));
    public Task<PagedResult<TradeOpportunityView>> SearchAsync(SearchAvailableTradeOpportunitiesQuery query,
        Guid companyId, DateTimeOffset now, CancellationToken ct) =>
        PageAsync(Filter(Visible(companyId, now).Where(x => x.TenantId == query.TenantId),
            query.Keyword, query.SourceType), query.Page, query.PageSize, ct);
    public async Task<TradeOpportunityView?> GetVisibleAsync(Guid tenantId, Guid opportunityId, Guid companyId, DateTimeOffset now, CancellationToken ct)
    {
        var opportunity = await Visible(companyId, now).Include(x => x.Requirements)
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.TradeOpportunityId == opportunityId, ct);
        return opportunity is null ? null : TradeOpportunityView.From(opportunity);
    }
    public async Task<PagedResult<InvitationView>> GetSentInvitationsAsync(Guid tenantId, Guid? opportunityId, string? status, int page, int pageSize, CancellationToken ct)
    {
        var query = db.OpportunityInvitations.AsNoTracking().Where(x =>
            db.TradeOpportunities.Any(o => o.TradeOpportunityId == x.TradeOpportunityId && o.TenantId == tenantId));
        if (opportunityId.HasValue) query = query.Where(x => x.TradeOpportunityId == opportunityId.Value);
        if (status is not null) query = query.Where(x => x.Status == status);
        var count = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.InvitedAt).ThenBy(x => x.OpportunityInvitationId)
            .Skip(new Pagination(page, pageSize).Offset).Take(pageSize).ToListAsync(ct);
        return new(rows.Select(InvitationView.From).ToArray(), page, pageSize, count);
    }
    public async Task<PagedResult<InvitationView>> GetInvitationsAsync(Guid companyId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.OpportunityInvitations.AsNoTracking().Where(x => x.CompanyId == companyId);
        var count = await query.CountAsync(ct);
        var invitations = await query.OrderByDescending(x => x.InvitedAt).ThenBy(x => x.OpportunityInvitationId)
            .Skip(new Pagination(page, pageSize).Offset).Take(pageSize).ToListAsync(ct);
        // History is own invitation metadata only, not hidden opportunity contents.
        return new(invitations.Select(InvitationView.From).ToArray(), page, pageSize, count);
    }
    public Task<bool> HasSavedAsync(Guid accountId, Guid companyId, string type, Guid objectId, CancellationToken ct) =>
        db.SavedOpportunities.AnyAsync(x => x.AccountId == accountId && x.CompanyId == companyId && x.ObjectType == type && x.ObjectId == objectId, ct);
    public void Add(SavedOpportunity bookmark) => db.SavedOpportunities.Add(bookmark);
    public Task<SavedOpportunity?> GetSavedForMutationAsync(Guid bookmarkId, Guid accountId, Guid companyId, CancellationToken ct) =>
        db.SavedOpportunities.SingleOrDefaultAsync(x => x.SavedOpportunityId == bookmarkId && x.AccountId == accountId && x.CompanyId == companyId, ct);
    public void Remove(SavedOpportunity bookmark) => db.SavedOpportunities.Remove(bookmark);
    private IQueryable<BusinessNeed> VisibleNeeds(Guid companyId, DateTimeOffset now) =>
        BusinessNeedRepository.DiscoverableInScopes(db, null, companyId, now);

    public Task<bool> IsObjectVisibleAsync(Guid companyId, string type, Guid objectId, DateTimeOffset now, CancellationToken ct) =>
        type == "BUSINESS_NEED" ? VisibleNeeds(companyId, now).AnyAsync(x => x.BusinessNeedId == objectId, ct)
        : type == "TRADE_OPPORTUNITY" ? Visible(companyId, now).AnyAsync(x => x.TradeOpportunityId == objectId, ct)
        : Task.FromResult(false);

    public async Task<PagedResult<SavedOpportunityView>> GetSavedAsync(Guid accountId, Guid companyId, string? objectType,
        int page, int pageSize, DateTimeOffset now, CancellationToken ct)
    {
        var needs = VisibleNeeds(companyId, now);
        var opportunities = Visible(companyId, now);
        var query = db.SavedOpportunities.AsNoTracking().Where(x => x.AccountId == accountId && x.CompanyId == companyId &&
            (x.ObjectType == "BUSINESS_NEED" && needs.Any(n => n.BusinessNeedId == x.ObjectId) ||
             x.ObjectType == "TRADE_OPPORTUNITY" && opportunities.Any(o => o.TradeOpportunityId == x.ObjectId)));
        if (objectType is not null) query = query.Where(x => x.ObjectType == objectType);
        var count = await query.CountAsync(ct);
        var results = await query.OrderByDescending(x => x.SavedAt).ThenBy(x => x.SavedOpportunityId)
            .Skip(new Pagination(page, pageSize).Offset).Take(pageSize).Select(x => new SavedOpportunityView(
                x.SavedOpportunityId, x.ObjectType, x.ObjectId, x.SavedAt,
                x.ObjectType == "BUSINESS_NEED" ? needs.Where(n => n.BusinessNeedId == x.ObjectId).Select(n => n.Title).FirstOrDefault() ?? ""
                : opportunities.Where(o => o.TradeOpportunityId == x.ObjectId).Select(o => o.Title).FirstOrDefault() ?? "")).ToListAsync(ct);
        return new(results, page, pageSize, count);
    }
    private static IQueryable<TradeOpportunity> Filter(IQueryable<TradeOpportunity> query, string? keyword, string? sourceType)
    {
        if (sourceType is not null) query = query.Where(x => x.SourceType == sourceType);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim().ToLowerInvariant();
            query = query.Where(x => x.Title.ToLower().Contains(term) || x.Description.ToLower().Contains(term));
        }
        return query;
    }
    private static async Task<PagedResult<TradeOpportunityView>> PageAsync(IQueryable<TradeOpportunity> query,
        int page, int pageSize, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var opportunities = await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.TradeOpportunityId)
            .Skip(new Pagination(page, pageSize).Offset).Take(pageSize).Include(x => x.Requirements).ToListAsync(ct);
        return new(opportunities.Select(TradeOpportunityView.From).ToArray(), page, pageSize, count);
    }
}
