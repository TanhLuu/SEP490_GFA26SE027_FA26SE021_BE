using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class SupportRepository(
    PlatformTenantDbContext dbContext,
    ILogger<SupportRepository> logger) : ISupportRepository
{
    public async Task<SupportRequestResponse> CreateAsync(Guid tenantId, Guid requesterId, CreateSupportRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants.AsNoTracking().SingleOrDefaultAsync(item => item.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        if (tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED))
            throw new ConflictException($"Support requests cannot be created while Tenant status is {tenant.Status}.");
        if (request.RecipientTenantId is not null) throw new ApplicationValidationException("Association requests are sent to the platform.");
        var entity = SupportRequest.Create(tenantId, requesterId, request.Category, request.Subject, request.Description, now,
            request.RelatedObjectId, request.SourceScreen, request.OccurredAt);
        dbContext.SupportRequests.Add(entity);
        SupportConversationRepository.AddActivity(dbContext, entity, requesterId, "AA", "CREATED", "Hiệp hội đã gửi yêu cầu hỗ trợ.", now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task<SupportRequestResponse> CreateForCompanyAsync(Guid companyId, Guid requesterId, CreateSupportRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var entity = SupportRequest.CreateForCompany(companyId, requesterId, request.Category, request.Subject, request.Description, now, request.RecipientTenantId,
            request.RelatedObjectId, request.SourceScreen, request.OccurredAt);
        dbContext.SupportRequests.Add(entity);
        SupportConversationRepository.AddActivity(dbContext, entity, requesterId, "BUSINESS", "CREATED", "Doanh nghiệp đã gửi yêu cầu hỗ trợ.", now);
        await dbContext.SaveChangesAsync(cancellationToken);
        var name = entity.RecipientTenantId is { } recipient ? await dbContext.TenantProfiles.Where(x => x.TenantId == recipient).Select(x => x.DisplayName).SingleOrDefaultAsync(cancellationToken) : null;
        return Map(entity) with { RecipientName = name };
    }

    public async Task<SupportRequestResponse?> GetCompanyRequestAsync(Guid companyId, Guid requestId, CancellationToken cancellationToken)
    {
        var entity = await Query().SingleOrDefaultAsync(item => item.RequesterCompanyId == companyId && item.SupportRequestId == requestId, cancellationToken);
        if (entity is null) return null;
        var name = entity.RecipientTenantId is { } recipient ? await dbContext.TenantProfiles.Where(x => x.TenantId == recipient).Select(x => x.DisplayName).SingleOrDefaultAsync(cancellationToken) : null;
        return Map(entity) with { RecipientName = name };
    }

    public async Task<SupportRequestResponse?> GetTenantRequestAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken)
    {
        var entity = await Query().SingleOrDefaultAsync(item => item.TenantId == tenantId && item.SupportRequestId == requestId, cancellationToken);
        return entity is null ? null : Map(entity);
    }

    public async Task<SupportRequestResponse?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var entity = await Query().SingleOrDefaultAsync(item => item.SupportRequestId == requestId && item.RecipientTenantId == null, cancellationToken);
        return entity is null ? null : Map(entity);
    }

    public async Task<SupportAccessGrantResponse> GrantAccessAsync(Guid requestId, CreateSupportAccessGrantRequest request, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var supportRequest = await LoadRequestWithLockAsync(requestId, cancellationToken)
                ?? throw new NotFoundException($"SupportRequest '{requestId}' was not found.");
            // Access grants open an association's data to support staff; a company request has none to open.
            if (supportRequest.TenantId is null) throw new ConflictException("Access grants apply only to association requests.");
            if (supportRequest.Status is not (SupportRequestStatus.OPEN or SupportRequestStatus.IN_PROGRESS))
                throw new ConflictException("Access can only be granted for an OPEN or IN_PROGRESS request.");
            if (supportRequest.AccessGrants.Any(item => item.IsValidAt(request.GrantedToAccountId, request.ScopeCode, now)))
                throw new ConflictException("An active grant already exists for this account and scope.");
            var grant = SupportAccessGrant.Create(requestId, request.GrantedToAccountId, request.ScopeCode, request.Reason, now, request.ExpiresAt);
            dbContext.SupportAccessGrants.Add(grant);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation("Support access granted. ActorAccountId={ActorAccountId} TenantId={TenantId} SupportRequestId={SupportRequestId} GrantId={GrantId} AccountId={AccountId} Scope={Scope} ExpiresAt={ExpiresAt}",
                actorId, supportRequest.TenantId, requestId, grant.GrantId, grant.GrantedToAccountId, grant.ScopeCode, grant.ExpiresAt);
            return Map(grant);
        }
        catch { await transaction.RollbackAsync(CancellationToken.None); throw; }
    }

    public async Task<SupportAccessGrantResponse> RevokeAccessAsync(Guid requestId, Guid grantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var grant = await dbContext.SupportAccessGrants.Include(item => item.SupportRequest)
            .SingleOrDefaultAsync(item => item.SupportRequestId == requestId && item.GrantId == grantId, cancellationToken)
            ?? throw new NotFoundException($"SupportAccessGrant '{grantId}' was not found.");
        grant.Revoke(now);
        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Support access revoked. ActorAccountId={ActorAccountId} TenantId={TenantId} SupportRequestId={SupportRequestId} GrantId={GrantId} AccountId={AccountId} Scope={Scope} ExpiresAt={ExpiresAt}",
            actorId, grant.SupportRequest.TenantId, requestId, grant.GrantId, grant.GrantedToAccountId, grant.ScopeCode, grant.ExpiresAt);
        return Map(grant);
    }

    public async Task<bool> IsAccessGrantedAsync(Guid accountId, Guid tenantId, string scopeCode, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var grants = await dbContext.SupportAccessGrants.AsNoTracking().Include(item => item.SupportRequest)
            .Where(item => item.GrantedToAccountId == accountId && item.ScopeCode == scopeCode && item.SupportRequest.TenantId == tenantId)
            .ToArrayAsync(cancellationToken);
        return grants.Any(item => item.IsValidAt(accountId, scopeCode, now));
    }

    private IQueryable<SupportRequest> Query() => dbContext.SupportRequests.AsNoTracking().Include(item => item.AccessGrants).AsSplitQuery();

    private async Task<SupportRequest?> LoadRequestWithLockAsync(Guid requestId, CancellationToken cancellationToken)
    {
        IQueryable<SupportRequest> query = dbContext.SupportRequests;
        if (dbContext.Database.IsNpgsql()) query = dbContext.SupportRequests.FromSqlInterpolated($"SELECT * FROM support_requests WHERE support_request_id = {requestId} FOR UPDATE");
        return await query.Include(item => item.AccessGrants).SingleOrDefaultAsync(item => item.SupportRequestId == requestId && item.RecipientTenantId == null, cancellationToken);
    }

    internal static SupportRequestResponse Map(SupportRequest item) =>
        new(item.SupportRequestId, item.TenantId, item.RequesterAccountId, item.Category.ToString(), item.Subject, item.Description,
            item.Status, item.CreatedAt, item.ResolvedAt, item.AccessGrants.OrderBy(grant => grant.GrantedAt).Select(Map).ToArray(),
            item.Version, item.ResolutionText, item.AutoCloseAt, item.ReminderSentAt, item.ClosedAt, item.ClosureReason, item.RequesterCompanyId, item.RecipientTenantId,
            RelatedObjectId: item.RelatedObjectId, SourceScreen: item.SourceScreen, OccurredAt: item.OccurredAt);
    private static SupportAccessGrantResponse Map(SupportAccessGrant item) =>
        new(item.GrantId, item.SupportRequestId, item.GrantedToAccountId, item.ScopeCode, item.Reason, item.GrantedAt, item.ExpiresAt, item.RevokedAt);
}
