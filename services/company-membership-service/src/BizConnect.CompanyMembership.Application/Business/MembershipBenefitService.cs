using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipBenefitService(ICompanyStore store, IBusinessActor actor, TimeProvider clock,
    MembershipBenefitClock options, ITargetTenantValidation tenants)
{
    public async Task<IReadOnlyList<MembershipBenefitDefinition>> DefinitionsAsync(CancellationToken ct)
    {
        await actor.ApplicantAsync(ct);
        return (await store.ListAsync<MembershipBenefitDefinition>(_ => true, ct))
            .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Code).ToArray();
    }
    public async Task<IReadOnlyList<AdminBenefitDefinition>> AdminDefinitionsAsync(CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var definitions = await store.ListAsync<MembershipBenefitDefinition>(_ => true, ct);
        var packages = await store.ListAsync<MembershipPackage>(x => x.Status == ActiveStatus.ACTIVE && x.CurrentVersionId != null, ct);
        var current = packages.ToDictionary(x => x.CurrentVersionId!.Value, x => x.TenantId);
        var versionIds = current.Keys.ToArray();
        // A package restricts a benefit when its current version excludes it or caps it; unlimited rows change nothing.
        var restricting = await store.ListAsync<MembershipPackageVersionBenefit>(x => versionIds.Contains(x.PackageVersionId)
            && (!x.Included || x.LimitValue != null), ct);
        var rows = new List<AdminBenefitDefinition>();
        foreach (var d in definitions.OrderBy(x => x.DisplayOrder).ThenBy(x => x.Code))
        {
            var own = restricting.Where(x => x.BenefitCode == d.Code).ToArray();
            var uses = await store.CountAsync<MembershipBenefitUsage>(x => x.BenefitCode == d.Code && x.Allowed
                && x.Quantity > 0 && x.ReleasesUsageId == null, ct);
            rows.Add(new(d.Code, d.Name, d.Description, d.Unit, d.MeasureKind, d.ResetPeriod, d.DefaultWhenUnset,
                d.EnforcedBy, d.Status, d.DisplayOrder, d.Version, own.Length,
                own.Select(x => current[x.PackageVersionId]).Distinct().Count(), (int)Math.Min(uses, int.MaxValue)));
        }
        return rows;
    }
    public Task<MembershipBenefitDefinition> UpdateDefinitionAsync(string code, BenefitDefinitionUpdateInput input, CancellationToken ct) =>
        store.SerializedAsync(Guid.Empty, async () =>
        {
            await actor.SuperAdminAsync(ct);
            var order = input.DisplayOrder ?? throw new BusinessException(400, "INVALID_BENEFIT_DEFINITION");
            Rules.Require(!string.IsNullOrWhiteSpace(input.Name) && !string.IsNullOrWhiteSpace(input.Unit),
                400, "INVALID_BENEFIT_DEFINITION");
            var row = await store.FindAsync<MembershipBenefitDefinition>(x => x.Code == code, ct)
                ?? throw new BusinessException(404, "BENEFIT_NOT_FOUND");
            Rules.Version(row.Version, input.Version);
            row.Name = input.Name.Trim(); row.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
            row.Unit = input.Unit.Trim(); row.DisplayOrder = order; row.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(ct); return row;
        }, ct);
    /// <summary>INACTIVE = no longer offered: associations cannot configure it on packages any more, while packages
    /// and purchased terms keep the configuration they already have.</summary>
    public Task<MembershipBenefitDefinition> SetDefinitionStatusAsync(string code, long version, ActiveStatus status, CancellationToken ct) =>
        store.SerializedAsync(Guid.Empty, async () =>
        {
            await actor.SuperAdminAsync(ct);
            var row = await store.FindAsync<MembershipBenefitDefinition>(x => x.Code == code, ct)
                ?? throw new BusinessException(404, "BENEFIT_NOT_FOUND");
            Rules.Version(row.Version, version); row.Status = status; row.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(ct); return row;
        }, ct);

    private async Task<(Membership Member, MembershipPackageSubscription Term)> ActiveAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        await MembershipRules.TenantAsync(tenants, tenant, ct);
        var now = clock.GetUtcNow();
        Rules.Require(await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct) is not null,
            403, "ACTIVE_COMPANY_REQUIRED");
        var member = await store.FindAsync<Membership>(x => x.TenantId == tenant && x.CompanyId == company
            && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now)
            && (x.EndsAt == null || x.EndsAt > now), ct) ?? throw new BusinessException(403, "MEMBERSHIP_NOT_ACTIVE");
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId
            && x.Status == "PAID" && x.StartsAt <= now && x.EndsAt > now, ct)
            ?? throw new BusinessException(403, "MEMBERSHIP_NOT_ACTIVE");
        return (member, term);
    }
    private static string OperationKey(string service, string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(service + "\n" + key))).ToLowerInvariant();
    private static BenefitDecision Decision(MembershipBenefitUsage row) =>
        new(row.Allowed, row.LimitSnapshot, row.UsedSnapshot, row.RemainingSnapshot, row.PeriodEnd, row.DenialCode, ConsumptionId: row.Id);
    private static void Validate(BenefitConsumeInput input)
    {
        Rules.Require(input.TenantId != Guid.Empty && input.CompanyId != Guid.Empty && input.Quantity > 0
            && !string.IsNullOrWhiteSpace(input.BenefitCode) && input.BenefitCode.Length <= 80
            && !string.IsNullOrWhiteSpace(input.IdempotencyKey) && input.IdempotencyKey.Length <= 128
            && !string.IsNullOrWhiteSpace(input.SourceReference) && input.SourceReference.Length <= 200
            && !string.IsNullOrWhiteSpace(input.SourceService) && input.SourceService.Length <= 100,
            400, "INVALID_BENEFIT_REQUEST");
    }
    public Task<BenefitDecision> ConsumeAsync(BenefitConsumeInput input, CancellationToken ct)
    {
        Validate(input);
        return store.SerializedAsync(input.TenantId, async () =>
        {
            await MembershipRules.TenantAsync(tenants, input.TenantId, ct);
            var operation = OperationKey(input.SourceService, input.IdempotencyKey);
            var attempts = await store.ListAsync<MembershipBenefitUsage>(x => x.OperationKey == operation && x.ReleasesUsageId == null, ct);
            var previous = attempts.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.IdempotencyKey).FirstOrDefault();
            if (previous is not null)
            {
                Rules.Require(previous.TenantId == input.TenantId && previous.CompanyId == input.CompanyId
                    && previous.BenefitCode == input.BenefitCode && previous.SourceReference == input.SourceReference
                    && previous.RequestedQuantity == input.Quantity, 409, "BENEFIT_IDEMPOTENCY_CONFLICT");
                if (!previous.Allowed || await store.FindAsync<MembershipBenefitUsage>(x => x.ReleasesUsageId == previous.Id, ct) is null)
                    return Decision(previous) with { Duplicate = true };
                // A compensating release permits a retry reservation; ordinary replays never consume again.
            }
            var (member, term) = await ActiveAsync(input.TenantId, input.CompanyId, ct);
            var definition = await store.FindAsync<MembershipBenefitDefinition>(x => x.Code == input.BenefitCode, ct)
                ?? throw new BusinessException(503, "MEMBERSHIP_BENEFIT_NOT_CONFIGURED");
            Rules.Require(definition.EnforcedBy == input.SourceService, 403, "BENEFIT_CALLER_FORBIDDEN");
            var offer = await store.FindAsync<MembershipPackageVersionBenefit>(x =>
                x.PackageVersionId == term.PackageVersionId && x.BenefitCode == definition.Code, ct);
            var included = offer?.Included ?? definition.DefaultWhenUnset == BenefitDefaultWhenUnset.UNLIMITED;
            var limit = offer?.LimitValue;
            var period = MembershipBenefitPeriods.Resolve(offer?.MeasureKind ?? definition.MeasureKind,
                offer?.ResetPeriod ?? definition.ResetPeriod, member, term, clock.GetUtcNow(), options.TimeZone);
            var used = (await store.ListAsync<MembershipBenefitUsage>(x => x.MembershipId == member.MembershipId
                && x.BenefitCode == definition.Code && x.PeriodStart == period.Start, ct)).Sum(x => x.Quantity);
            Rules.Require(used >= 0, 503, "BENEFIT_USAGE_INVALID");
            var allowed = included && (limit is null || input.Quantity <= limit.Value - used);
            var after = allowed ? checked(used + input.Quantity) : used;
            var row = new MembershipBenefitUsage { Id = Guid.NewGuid(), TenantId = input.TenantId, CompanyId = input.CompanyId,
                MembershipId = member.MembershipId, SubscriptionId = term.SubscriptionId, BenefitCode = definition.Code,
                PeriodStart = period.Start, PeriodEnd = period.End, Quantity = allowed ? input.Quantity : 0, RequestedQuantity = input.Quantity,
                SourceService = input.SourceService, SourceReference = input.SourceReference, OperationKey = operation,
                IdempotencyKey = operation + ":" + attempts.Count.ToString("D10"), Allowed = allowed,
                DenialCode = allowed ? null : included ? "MEMBERSHIP_BENEFIT_LIMIT_REACHED" : "MEMBERSHIP_BENEFIT_NOT_INCLUDED",
                LimitSnapshot = limit, UsedSnapshot = after, RemainingSnapshot = limit is null ? null : Math.Max(0, limit.Value - after),
                CreatedAt = clock.GetUtcNow() };
            store.Add(row); await store.SaveAsync(ct); return Decision(row);
        }, ct);
    }
    public Task<int> RegisterExistingConcurrentAsync(BenefitBaselineInput input, CancellationToken ct) =>
        store.SerializedAsync(input.TenantId, async () =>
        {
            var references = input.SourceReferences ?? throw new BusinessException(400, "INVALID_BENEFIT_REQUEST");
            Rules.Require(references.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 200),
                400, "INVALID_BENEFIT_REQUEST");
            var (member, term) = await ActiveAsync(input.TenantId, input.CompanyId, ct);
            var definition = await store.FindAsync<MembershipBenefitDefinition>(x => x.Code == input.BenefitCode, ct)
                ?? throw new BusinessException(503, "MEMBERSHIP_BENEFIT_NOT_CONFIGURED");
            Rules.Require(definition.EnforcedBy == input.SourceService && definition.MeasureKind == BenefitMeasureKind.CONCURRENT,
                403, "BENEFIT_CALLER_FORBIDDEN");
            var period = MembershipBenefitPeriods.Resolve(definition.MeasureKind, definition.ResetPeriod, member, term,
                clock.GetUtcNow(), options.TimeZone);
            var rows = (await store.ListAsync<MembershipBenefitUsage>(x => x.MembershipId == member.MembershipId
                && x.BenefitCode == input.BenefitCode && x.SourceService == input.SourceService, ct)).ToList();
            var count = 0;
            foreach (var reference in references.Distinct())
            {
                if (rows.Any(x => x.SourceReference == reference && (x.Quantity > 0 || x.IsReleaseTombstone))) continue;
                // Source-owned resources already ACTIVE before rollout are accounted for even above a new limit.
                // Never remove in-flight reservations while reconciling a source snapshot.
                var operation = OperationKey(input.SourceService, $"baseline:{input.TenantId:N}:{input.CompanyId:N}:{input.BenefitCode}:{reference}");
                var row = new MembershipBenefitUsage { Id = Guid.NewGuid(), TenantId = input.TenantId, CompanyId = input.CompanyId,
                    MembershipId = member.MembershipId, SubscriptionId = term.SubscriptionId, BenefitCode = definition.Code,
                    PeriodStart = period.Start, PeriodEnd = period.End, Quantity = 1, RequestedQuantity = 1,
                    SourceService = input.SourceService, SourceReference = reference, OperationKey = operation,
                    IdempotencyKey = operation + ":" + rows.Count(x => x.OperationKey == operation).ToString("D10"),
                    Allowed = true, UsedSnapshot = rows.Where(x => x.PeriodStart == period.Start).Sum(x => x.Quantity) + 1,
                    CreatedAt = clock.GetUtcNow() };
                store.Add(row); rows.Add(row); count++;
            }
            await store.SaveAsync(ct); return count;
        }, ct);
    public Task<BenefitDecision> ReleaseAsync(BenefitConsumeInput input, CancellationToken ct)
    {
        Validate(input);
        return store.SerializedAsync(input.TenantId, async () =>
        {
            var operation = OperationKey(input.SourceService, input.IdempotencyKey);
            var previous = await store.FindAsync<MembershipBenefitUsage>(x => x.OperationKey == operation && (x.ReleasesUsageId != null || x.IsReleaseTombstone), ct);
            if (previous is not null)
            {
                Rules.Require(previous.TenantId == input.TenantId && previous.CompanyId == input.CompanyId
                    && previous.BenefitCode == input.BenefitCode && previous.SourceReference == input.SourceReference
                    && previous.RequestedQuantity == input.Quantity, 409, "BENEFIT_IDEMPOTENCY_CONFLICT");
                return Decision(previous);
            }
            var rows = await store.ListAsync<MembershipBenefitUsage>(x => x.TenantId == input.TenantId
                && x.CompanyId == input.CompanyId && x.BenefitCode == input.BenefitCode
                && x.SourceService == input.SourceService && x.SourceReference == input.SourceReference, ct);
            var released = rows.Where(x => x.ReleasesUsageId != null).Select(x => x.ReleasesUsageId).ToHashSet();
            var origin = rows.Where(x => x.Quantity > 0 && !released.Contains(x.Id) && (input.ConsumptionId == null || x.Id == input.ConsumptionId))
                .OrderByDescending(x => x.CreatedAt).FirstOrDefault();
            if (origin is null)
            {
                var old = rows.Where(x => x.ReleasesUsageId != null || x.IsReleaseTombstone)
                    .OrderByDescending(x => x.CreatedAt).FirstOrDefault();
                if (old is not null) return Decision(old);
                var definition = await store.FindAsync<MembershipBenefitDefinition>(x => x.Code == input.BenefitCode, ct);
                Rules.Require(definition is null || definition.EnforcedBy == input.SourceService, 403, "BENEFIT_CALLER_FORBIDDEN");
                if (definition?.MeasureKind != BenefitMeasureKind.CONCURRENT) return new(true, null, 0, null, null);
                var member = await store.FindAsync<Membership>(x => x.TenantId == input.TenantId && x.CompanyId == input.CompanyId, ct);
                var terms = member is null ? [] : await store.ListAsync<MembershipPackageSubscription>(x =>
                    x.MembershipId == member.MembershipId && x.Status == "PAID", ct);
                var term = terms.OrderByDescending(x => x.StartsAt).FirstOrDefault();
                if (member is null || term is null) return new(true, null, 0, null, null);
                // A resource closed before initial reconciliation cannot be resurrected by a stale source snapshot.
                var tombstone = new MembershipBenefitUsage { Id = Guid.NewGuid(), TenantId = input.TenantId,
                    CompanyId = input.CompanyId, MembershipId = member.MembershipId, SubscriptionId = term.SubscriptionId,
                    BenefitCode = input.BenefitCode, PeriodStart = member.CreatedAt, RequestedQuantity = input.Quantity,
                    SourceService = input.SourceService, SourceReference = input.SourceReference, OperationKey = operation,
                    IdempotencyKey = operation + ":retired", Allowed = true, IsReleaseTombstone = true, CreatedAt = clock.GetUtcNow() };
                store.Add(tombstone); await store.SaveAsync(ct); return Decision(tombstone);
            }
            Rules.Require(input.Quantity == origin.Quantity, 400, "BENEFIT_RELEASE_QUANTITY_MISMATCH");
            var used = (await store.ListAsync<MembershipBenefitUsage>(x => x.MembershipId == origin.MembershipId
                && x.BenefitCode == origin.BenefitCode && x.PeriodStart == origin.PeriodStart, ct)).Sum(x => x.Quantity) - origin.Quantity;
            Rules.Require(used >= 0, 503, "BENEFIT_USAGE_INVALID");
            var release = new MembershipBenefitUsage { Id = Guid.NewGuid(), TenantId = origin.TenantId, CompanyId = origin.CompanyId,
                MembershipId = origin.MembershipId, SubscriptionId = origin.SubscriptionId, BenefitCode = origin.BenefitCode,
                PeriodStart = origin.PeriodStart, PeriodEnd = origin.PeriodEnd, Quantity = -origin.Quantity, RequestedQuantity = input.Quantity,
                SourceService = origin.SourceService, SourceReference = origin.SourceReference, ReleasesUsageId = origin.Id,
                OperationKey = operation, IdempotencyKey = origin.Id.ToString("N") + ":release",
                Allowed = true, LimitSnapshot = origin.LimitSnapshot, UsedSnapshot = used,
                RemainingSnapshot = origin.LimitSnapshot is null ? null : Math.Max(0, origin.LimitSnapshot.Value - used),
                CreatedAt = clock.GetUtcNow() };
            store.Add(release); await store.SaveAsync(ct); return Decision(release);
        }, ct);
    }
    public async Task<MembershipBenefitsView> UsageAsync(Guid tenant, Guid company, bool association, CancellationToken ct)
    {
        if (association) await actor.AssociationAsync(tenant, ct); else await actor.OwnerAsync(company, ct);
        return await ReadUsageAsync(tenant, company, ct);
    }
    public async Task<MembershipBenefitsView> ReadUsageAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        var (member, term) = await ActiveAsync(tenant, company, ct);
        var definitions = await store.ListAsync<MembershipBenefitDefinition>(_ => true, ct);
        var offers = await store.ListAsync<MembershipPackageVersionBenefit>(x => x.PackageVersionId == term.PackageVersionId, ct);
        var entries = await store.ListAsync<MembershipBenefitUsage>(x => x.MembershipId == member.MembershipId, ct);
        var views = definitions.OrderBy(x => x.DisplayOrder).ThenBy(x => x.Code).Select(d =>
        {
            var offer = offers.SingleOrDefault(x => x.BenefitCode == d.Code);
            var kind = offer?.MeasureKind ?? d.MeasureKind; var reset = offer?.ResetPeriod ?? d.ResetPeriod;
            var period = MembershipBenefitPeriods.Resolve(kind, reset, member, term, clock.GetUtcNow(), options.TimeZone);
            var used = entries.Where(x => x.BenefitCode == d.Code && x.PeriodStart == period.Start).Sum(x => x.Quantity);
            return new MembershipBenefitView(d.Code, d.Name, d.Description, d.Unit, kind, reset,
                offer?.Included ?? d.DefaultWhenUnset == BenefitDefaultWhenUnset.UNLIMITED, offer?.LimitValue,
                used, offer?.LimitValue is { } limit ? Math.Max(0, limit - used) : null, period.End);
        }).ToArray();
        return new(tenant, company, member.MembershipId, term.SubscriptionId, views);
    }
}
