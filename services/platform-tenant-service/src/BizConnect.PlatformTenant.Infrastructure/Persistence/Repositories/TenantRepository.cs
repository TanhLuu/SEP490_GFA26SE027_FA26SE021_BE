using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class TenantRepository(PlatformTenantDbContext dbContext, ITenantIdentityGenerator identityGenerator,
    DbContextOptions<PlatformTenantDbContext> dbContextOptions) : ITenantRepository
{
    private const int TenantCodeGenerationAttempts = 5;

    public async Task<TenantApprovalPersistenceResult> ApproveRegistrationAsync(
        Guid registrationId,
        Guid reviewerAccountId,
        DateTimeOffset approvedAt,
        TenantDefaults defaults,
        CancellationToken cancellationToken)
    {
        TenantCodeCollisionException? lastCollision = null;
        for (var attempt = 0; attempt < TenantCodeGenerationAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Approval owns its unit of work. Never reuse an aborted transaction or its mutated graph.
            await using var approvalContext = new PlatformTenantDbContext(dbContextOptions);
            try
            {
                return await ApproveOnceAsync(approvalContext, registrationId, reviewerAccountId,
                    approvedAt, defaults, cancellationToken);
            }
            catch (TenantCodeCollisionException exception)
            {
                // ApproveOnce has rolled back and disposed the entire transaction before reaching here.
                lastCollision = exception;
            }
        }
        throw new ConflictException(
            $"A unique TenantCode could not be generated after {TenantCodeGenerationAttempts} attempts.", lastCollision!);
    }

    private async Task<TenantApprovalPersistenceResult> ApproveOnceAsync(
        PlatformTenantDbContext dbContext,
        Guid registrationId,
        Guid reviewerAccountId,
        DateTimeOffset approvedAt,
        TenantDefaults defaults,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var registration = await GetRegistrationWithWriteLockAsync(
                dbContext,
                registrationId,
                cancellationToken)
                ?? throw new NotFoundException(
                    $"Association registration '{registrationId}' was not found.");

            if (registration.Status == AssociationRegistrationStatus.APPROVED)
            {
                var existing = await LoadExistingApprovalAsync(dbContext, registration, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return existing;
            }

            if (registration.Status != AssociationRegistrationStatus.UNDER_REVIEW)
            {
                throw new ConflictException(
                    $"Cannot approve while registration status is {registration.Status}.");
            }

            if (registration.ApprovedTenantId.HasValue)
            {
                throw new ConflictException(
                    "Registration approval data is inconsistent: ApprovedTenantId is already set.");
            }

            if (registration.InformationRequests.Any(request =>
                request.Status == InformationRequestStatus.OPEN))
            {
                throw new ConflictException(
                    "A registration with an OPEN information request cannot be approved.");
            }

            if (!registration.RequestedPlanVersionId.HasValue)
            {
                throw new ConflictException(
                    "A selectable RequestedPlanVersion is required before approval.");
            }

            var planVersion = registration.RequestedPlanVersion
                ?? throw new NotFoundException(
                    $"PlanVersion '{registration.RequestedPlanVersionId}' was not found.");
            var now = approvedAt.ToUniversalTime();
            if (planVersion.Plan.Status != CatalogStatus.ACTIVE
                || planVersion.EffectiveFrom > now
                || (planVersion.EffectiveTo.HasValue && now >= planVersion.EffectiveTo.Value))
            {
                throw new ConflictException(
                    $"PlanVersion '{planVersion.PlanVersionId}' is not selectable at approval time.");
            }

            var (tenantId, tenantCode) = await GenerateUniqueTenantIdentityAsync(
                dbContext,
                registration,
                cancellationToken);
            var tenant = Tenant.CreatePending(
                tenantId,
                tenantCode,
                registration.LegalName,
                defaults.Timezone,
                defaults.Locale,
                reviewerAccountId,
                now);
            var profile = TenantProfile.CreateInitial(
                tenantId,
                registration.LegalName,
                registration.ShortName,
                registration.ContactEmail,
                registration.ContactPhone,
                registration.AddressText,
                now);
            var subscription = TenantSubscription.CreateInitial(
                tenantId,
                planVersion.PlanVersionId,
                planVersion.BillingPeriod,
                now);
            registration.Approve(tenantId, reviewerAccountId, now);

            dbContext.Tenants.Add(tenant);
            dbContext.TenantProfiles.Add(profile);
            dbContext.TenantSubscriptions.Add(subscription);
            dbContext.OutboxMessages.Add(BizConnect.PlatformTenant.Application.Integration.SubscriptionInvoiceRequest.Create(subscription, planVersion, now));
            dbContext.OutboxMessages.Add(AssociationAdminAccessRequest.Create(
                IntegrationEventTypes.AssociationAdminAccessPreparationRequested,
                registration.SubmittedByAccountId, tenantId, now));
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new TenantApprovalPersistenceResult(
                registration,
                tenant,
                subscription,
                WasAlreadyApproved: false);
        }
        catch (NotFoundException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        catch (ConflictException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        catch (DomainValidationException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ConflictException("Registration approval invariants were not satisfied.", exception);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ConflictException(
                "The registration changed concurrently during approval.",
                exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, TableName: "tenants", ConstraintName: "ux_tenants_tenant_code" })
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new TenantCodeCollisionException(exception);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ConflictException(
                "Tenant approval conflicts with current onboarding data.",
                exception);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<(IReadOnlyList<TenantReadResult> Items, int TotalCount)> GetPageAsync(
        TenantStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = TenantSummaryQuery();
        if (status.HasValue)
        {
            query = query.Where(tenant => tenant.Status == status.Value);
        }

        Tenant[] pageItems;
        int totalCount;
        if (dbContext.Database.IsNpgsql())
        {
            totalCount = await query.CountAsync(cancellationToken);
            pageItems = await query
                .OrderByDescending(tenant => tenant.CreatedAt)
                .ThenBy(tenant => tenant.TenantCode)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToArrayAsync(cancellationToken);
        }
        else
        {
            var all = await query.ToArrayAsync(cancellationToken);
            totalCount = all.Length;
            pageItems = all
                .OrderByDescending(tenant => tenant.CreatedAt)
                .ThenBy(tenant => tenant.TenantCode)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToArray();
        }

        var sourceRegistrationIds = await GetSourceRegistrationIdsAsync(
            pageItems.Select(tenant => tenant.TenantId).ToArray(),
            cancellationToken);
        return (
            pageItems.Select(tenant => new TenantReadResult(
                tenant,
                sourceRegistrationIds.GetValueOrDefault(tenant.TenantId))).ToArray(),
            totalCount);
    }

    public async Task<TenantReadResult?> GetDetailsAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var tenant = await TenantDetailsQuery(dbContext, tracking: false).SingleOrDefaultAsync(
            item => item.TenantId == tenantId,
            cancellationToken);
        if (tenant is null)
        {
            return null;
        }

        var sourceRegistrationId = await dbContext.AssociationRegistrations
            .AsNoTracking()
            .Where(registration => registration.ApprovedTenantId == tenantId)
            .Select(registration => (Guid?)registration.AssociationRegistrationId)
            .SingleOrDefaultAsync(cancellationToken);
        return new TenantReadResult(tenant, sourceRegistrationId);
    }

    private static async Task<AssociationRegistration?> GetRegistrationWithWriteLockAsync(
        PlatformTenantDbContext dbContext,
        Guid registrationId,
        CancellationToken cancellationToken)
    {
        IQueryable<AssociationRegistration> query = dbContext.AssociationRegistrations;
        if (dbContext.Database.IsNpgsql())
        {
            query = dbContext.AssociationRegistrations.FromSqlInterpolated(
                $"SELECT * FROM association_registrations WHERE association_registration_id = {registrationId} FOR UPDATE");
        }

        return await query
            .Include(registration => registration.RequestedPlanVersion)
                .ThenInclude(version => version!.Plan)
            .Include(registration => registration.InformationRequests)
            .SingleOrDefaultAsync(
                registration => registration.AssociationRegistrationId == registrationId,
                cancellationToken);
    }

    private static async Task<TenantApprovalPersistenceResult> LoadExistingApprovalAsync(
        PlatformTenantDbContext dbContext,
        AssociationRegistration registration,
        CancellationToken cancellationToken)
    {
        if (!registration.ApprovedTenantId.HasValue)
        {
            throw new ConflictException(
                "Approved registration is inconsistent because ApprovedTenantId is missing.");
        }

        var tenant = await TenantDetailsQuery(dbContext, tracking: false).SingleOrDefaultAsync(
            item => item.TenantId == registration.ApprovedTenantId.Value,
            cancellationToken)
            ?? throw new NotFoundException(
                $"Approved Tenant '{registration.ApprovedTenantId}' was not found.");
        if (tenant.Profile is null)
        {
            throw new ConflictException(
                "Approved registration is inconsistent because TenantProfile is missing.");
        }

        var subscription = tenant.Subscriptions
            .Where(item => item.PlanVersionId == registration.RequestedPlanVersionId)
            .OrderBy(item => item.CreatedAt)
            .FirstOrDefault()
            ?? throw new ConflictException(
                "Approved registration is inconsistent because its initial subscription is missing.");
        return new TenantApprovalPersistenceResult(
            registration,
            tenant,
            subscription,
            WasAlreadyApproved: true);
    }

    private async Task<(Guid TenantId, string TenantCode)> GenerateUniqueTenantIdentityAsync(
        PlatformTenantDbContext dbContext,
        AssociationRegistration registration,
        CancellationToken cancellationToken)
    {
        var (tenantId, tenantCode) = identityGenerator.Generate(registration.ShortName, registration.LegalName);
        if (await dbContext.Tenants.AnyAsync(tenant => tenant.TenantCode == tenantCode, cancellationToken))
        {
            throw new TenantCodeCollisionException();
        }
        return (tenantId, tenantCode);
    }

    private sealed class TenantCodeCollisionException(Exception? innerException = null)
        : Exception("Generated TenantCode is already in use.", innerException);

    private async Task<Dictionary<Guid, Guid>> GetSourceRegistrationIdsAsync(
        IReadOnlyCollection<Guid> tenantIds,
        CancellationToken cancellationToken)
    {
        if (tenantIds.Count == 0)
        {
            return [];
        }

        return await dbContext.AssociationRegistrations
            .AsNoTracking()
            .Where(registration =>
                registration.ApprovedTenantId.HasValue
                && tenantIds.Contains(registration.ApprovedTenantId.Value))
            .ToDictionaryAsync(
                registration => registration.ApprovedTenantId!.Value,
                registration => registration.AssociationRegistrationId,
                cancellationToken);
    }

    private IQueryable<Tenant> TenantSummaryQuery() =>
        dbContext.Tenants
            .AsNoTracking()
            .Include(tenant => tenant.Subscriptions.Where(subscription =>
                subscription.Status == TenantSubscriptionStatus.ACTIVE
                || (subscription.Operation == SubscriptionOperation.INITIAL
                    && subscription.Status == TenantSubscriptionStatus.PENDING_PAYMENT)));

    private static IQueryable<Tenant> TenantDetailsQuery(PlatformTenantDbContext dbContext, bool tracking)
    {
        var query = dbContext.Tenants
            .Include(tenant => tenant.Profile)
            .Include(tenant => tenant.Branding)
            .Include(tenant => tenant.Subscriptions)
            .Include(tenant => tenant.StatusHistory)
            .AsSplitQuery();
        return tracking ? query : query.AsNoTracking();
    }
}
