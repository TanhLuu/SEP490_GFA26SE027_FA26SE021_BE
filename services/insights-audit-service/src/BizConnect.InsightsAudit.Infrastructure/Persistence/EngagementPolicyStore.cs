using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence;

public sealed class EngagementPolicyStore(InsightsAuditDbContext db, TimeProvider clock) : IEngagementPolicyStore, IEngagementSignalSources
{
    public IReadOnlyCollection<string> Sources => EngagementPolicyModel.Sources;
    private DateTimeOffset Now => new(clock.GetUtcNow().UtcTicks / 10 * 10, TimeSpan.Zero);

    private static SignalDefinitionView View(EngagementSignalDefinition s) =>
        new(s.Code, s.Name, s.Description, s.SourceService, s.Direction, s.Status, s.DisplayOrder, s.Version);
    private static EngagementPolicyView View(EngagementRiskPolicy p, Guid? tenant, bool inherited) =>
        new(tenant, inherited, p.WindowDays, p.BaseScore, p.LowThreshold, p.MediumThreshold, p.ExpiringWithinDays, p.AutoAnalysisEnabled,
            p.AnalysisIntervalHours, p.NotifyOnHighRisk, p.Version, p.UpdatedAt,
            p.Weights.OrderBy(x => x.SignalCode, StringComparer.Ordinal).Select(x => new SignalWeightView(x.SignalCode, x.Weight, x.Cap)).ToArray());

    private Task<EngagementRiskPolicy?> Find(Guid? tenant, bool track = false)
    {
        var query = db.EngagementPolicies.Include(x => x.Weights).Where(x => x.TenantId == tenant);
        return (track ? query : query.AsNoTracking()).SingleOrDefaultAsync();
    }
    private async Task<EngagementRiskPolicy> Platform(bool track = false) =>
        await Find(null, track) ?? throw new InsightsFailure(503, "ENGAGEMENT_POLICY_NOT_CONFIGURED");
    private async Task Lock(string key, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);

    public async Task<IReadOnlyList<SignalDefinitionView>> SignalsAsync(CancellationToken ct) =>
        (await db.EngagementSignals.AsNoTracking().OrderBy(x => x.DisplayOrder).ThenBy(x => x.Code).ToListAsync(ct)).Select(View).ToArray();

    public async Task<SignalDefinitionView> SaveSignalAsync(string code, SignalDefinitionInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Lock("engagement-signal:" + code, ct);
        var row = await db.EngagementSignals.SingleOrDefaultAsync(x => x.Code == code, ct);
        ReportingRules.Require(row is not null, "SIGNAL_NOT_FOUND", 404);
        ReportingRules.Require(input.ExpectedVersion == row!.Version, "SIGNAL_CHANGED", 409);
        row.Version++;
        row.Name = input.Name; row.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description;
        row.SourceService = input.SourceService; row.Direction = input.Direction; row.Status = input.Status;
        row.DisplayOrder = input.DisplayOrder; row.UpdatedAt = Now;
        await Save(ct, "SIGNAL_CHANGED");
        await tx.CommitAsync(ct);
        return View(row);
    }

    public async Task<EngagementPolicyView> PolicyAsync(Guid? tenant, CancellationToken ct)
    {
        if (tenant is not null && await Find(tenant) is { } own) return View(own, tenant, false);
        return View(await Platform(), tenant, tenant is not null);
    }

    public async Task<EngagementPolicyView> SavePolicyAsync(Guid? tenant, EngagementPolicyInput input, Guid actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Lock("engagement-policy:" + (tenant?.ToString("D") ?? "PLATFORM"), ct);
        var known = await db.EngagementSignals.AsNoTracking().Select(x => x.Code).ToListAsync(ct);
        ReportingRules.Require(input.Weights.All(x => known.Contains(x.Code)), "POLICY_SIGNAL_UNKNOWN");
        var row = tenant is null ? await Platform(true) : await Find(tenant, true);
        if (row is null)
        {
            // First override of an association; it starts from the submitted values, not a copy kept in sync.
            ReportingRules.Require(input.ExpectedVersion is null, "POLICY_CHANGED", 409);
            row = new() { EngagementRiskPolicyId = Guid.NewGuid(), TenantId = tenant, Version = 1 };
            db.EngagementPolicies.Add(row);
        }
        else
        {
            ReportingRules.Require(input.ExpectedVersion == row.Version, "POLICY_CHANGED", 409);
            row.Version++;
            db.RemoveRange(row.Weights);
            row.Weights.Clear();
        }
        row.WindowDays = input.WindowDays; row.BaseScore = input.BaseScore; row.LowThreshold = input.LowThreshold;
        row.MediumThreshold = input.MediumThreshold; row.ExpiringWithinDays = input.ExpiringWithinDays;
        row.AutoAnalysisEnabled = input.AutoAnalysisEnabled; row.AnalysisIntervalHours = input.AnalysisIntervalHours;
        row.NotifyOnHighRisk = input.NotifyOnHighRisk; row.UpdatedByAccountId = actor; row.UpdatedAt = Now;
        foreach (var weight in input.Weights)
            row.Weights.Add(new() { EngagementRiskPolicyId = row.EngagementRiskPolicyId, SignalCode = weight.Code, Weight = weight.Weight, Cap = weight.Cap });
        await Save(ct, "POLICY_CHANGED");
        await tx.CommitAsync(ct);
        return View(row, tenant, false);
    }

    public async Task<EngagementPolicyView> ResetPolicyAsync(Guid tenant, long expectedVersion, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Lock("engagement-policy:" + tenant.ToString("D"), ct);
        var row = await Find(tenant, true);
        ReportingRules.Require(row is not null, "POLICY_NOT_OVERRIDDEN", 404);
        ReportingRules.Require(row!.Version == expectedVersion, "POLICY_CHANGED", 409);
        db.EngagementPolicies.Remove(row);
        await Save(ct, "POLICY_CHANGED");
        await tx.CommitAsync(ct);
        return View(await Platform(), tenant, true);
    }

    public async Task<EffectivePolicy> EffectiveAsync(Guid tenant, CancellationToken ct)
    {
        var policy = await Find(tenant) ?? await Platform();
        var weights = policy.Weights.Where(x => x.Weight > 0).ToDictionary(x => x.SignalCode, StringComparer.Ordinal);
        var signals = await db.EngagementSignals.AsNoTracking().Where(x => x.Status == "ACTIVE" && weights.Keys.Contains(x.Code))
            .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Code).ToListAsync(ct);
        return new(policy.TenantId, policy.Version, policy.WindowDays, policy.BaseScore, policy.LowThreshold, policy.MediumThreshold,
            policy.ExpiringWithinDays, policy.AutoAnalysisEnabled, policy.AnalysisIntervalHours, policy.NotifyOnHighRisk,
            signals.Select(s => new EffectiveSignal(s.Code, s.Name, s.SourceService, s.Direction, weights[s.Code].Weight, weights[s.Code].Cap)).ToArray());
    }

    private async Task Save(CancellationToken ct, string conflict)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new InsightsFailure(409, conflict); }
        catch (DbUpdateException) { throw new InsightsFailure(409, conflict); }
    }
}
