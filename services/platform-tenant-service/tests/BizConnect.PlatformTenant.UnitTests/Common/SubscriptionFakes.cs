using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeSubscriptions : ISubscriptionReadStore, ISubscriptionDetailStore, ISubscriptionWriteStore, ISubscriptionSessionStore, ISubscriptionMaintenanceStore, ISubscriptionInvoiceCancellation
{
    public Tenant? Row { get; set; } = TestData.Tenant();
    public AssociationRegistration Registration { get; set; }
    public PlanVersion Target { get; set; }
    public List<OutboxMessage> Outbox { get; } = [];
    public List<object> Added { get; } = [];
    public List<(PlatformSubscriptionInvoiceRequested Source, string Reason)> CancellationCalls { get; } = [];
    public HashSet<Guid> CancelledInvoices { get; } = [];
    public Exception? CancellationFailure { get; set; }
    public Exception? CommitFailure { get; set; }
    public int Saves { get; private set; }
    public int Reads { get; private set; }
    public int Clears { get; private set; }
    public int Locks { get; private set; }
    private static readonly JsonSerializerOptions CopyOptions = new() { ReferenceHandler = ReferenceHandler.Preserve };
    private IEnumerable<PlanVersion> Versions => Row!.Subscriptions.Select(s => s.PlanVersion).Append(Target).DistinctBy(v => v.PlanVersionId);
    public FakeSubscriptions()
    {
        var current = TestData.Term(Row!);
        Registration = TestData.Registration(Row!);
        Target = PlanVersionRules.Create(current.PlanVersion.PlanId, 2, 120_000, BillingPeriod.YEARLY, TestData.Now, null, TestData.Now, [], []);
        Target.Plan = current.PlanVersion.Plan;
        Target.Plan.Versions.Add(Target);
    }
    public TenantSubscription Pending(bool paid = false, bool immediate = false, SubscriptionOperation operation = SubscriptionOperation.RENEW)
    {
        var current = Row!.Subscriptions[0];
        var term = TenantSubscriptionRules.CreateNext(Row.TenantId, Target.PlanVersionId, Target.BillingPeriod, immediate ? TestData.Now : current.EndsAt, TestData.Now, operation);
        Add(term);
        if (paid) term.ConfirmVerifiedPayment(Guid.NewGuid(), TestData.Now);
        Outbox.Add(SubscriptionInvoiceRequest.Create(term, Target, TestData.Now, immediate));
        Added.Clear();
        return term;
    }
    public Task<bool> ExistsAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Row?.TenantId == tenant);
    public Task<SubscriptionPageData> PageAsync(Guid tenant, int page, int size, CancellationToken ct)
    {
        Reads++;
        var rows = Row?.Subscriptions.Where(s => s.TenantId == tenant).OrderBy(s => s.SubscriptionId).ToArray() ?? [];
        return Task.FromResult(new SubscriptionPageData(rows.Skip((page - 1) * size).Take(size).ToArray(), rows.Length));
    }
    public Task<TenantSubscription?> FindAsync(Guid tenant, Guid id, CancellationToken ct) { Reads++; return Task.FromResult(Row?.Subscriptions.SingleOrDefault(s => s.TenantId == tenant && s.SubscriptionId == id)); }
    public Task<TenantSubscription[]> ActiveAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Row?.Subscriptions.Where(s => s.TenantId == tenant && s.Status == TenantSubscriptionStatus.ACTIVE).ToArray() ?? []);
    public Task<Tenant?> TenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Row?.TenantId == tenant ? Row : null);
    public Task<PlanVersion?> RenewalTargetAsync(Guid plan, DateTimeOffset now, CancellationToken ct) => Task.FromResult(Versions.Where(v => v.PlanId == plan && v.Plan.Status == CatalogStatus.ACTIVE && v.EffectiveFrom <= now && (v.EffectiveTo is null || v.EffectiveTo > now)).OrderByDescending(v => v.VersionNo).FirstOrDefault());
    public Task<PlanVersion> VersionDetailsAsync(Guid id, CancellationToken ct) => Task.FromResult(Versions.Single(v => v.PlanVersionId == id));
    public Task<SubscriptionInstructionRow[]> InstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => Task.FromResult((from message in Outbox join term in Row!.Subscriptions on message.AggregateId equals term.SubscriptionId where ids.Contains(term.SubscriptionId) && message.EventType == SubscriptionInvoiceRequest.EventType select new SubscriptionInstructionRow(message, term.TenantId, term.PlanVersionId, term.Operation)).ToArray());
    public Task<OutboxMessage?> InvoiceRequestAsync(Guid id, CancellationToken ct) => Task.FromResult(Outbox.SingleOrDefault(m => m.AggregateId == id && m.EventType == SubscriptionInvoiceRequest.EventType));
    public Task<AssociationRegistration> RegistrationAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Registration);
    public Task<string> QuotaCodeAsync(Guid id, CancellationToken ct) => Task.FromResult(Versions.SelectMany(v => v.Quotas).Select(q => q.Quota).First(q => q.QuotaId == id).Code);
    public Task<bool> NoticeExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(Outbox.Any(m => m.EventId == id));
    public Task<Tenant?> LockTenantAsync(Guid id, CancellationToken ct) { Locks++; return TenantAsync(id, ct); }
    public Task LockPlanAsync(Guid id, CancellationToken ct) { Locks++; return Task.CompletedTask; }
    public Task<PlanVersion?> LockVersionAsync(Guid id, CancellationToken ct) => Task.FromResult(Versions.SingleOrDefault(v => v.PlanVersionId == id));
    public Task<PlanVersion> TrackedVersionAsync(Guid id, CancellationToken ct) => VersionDetailsAsync(id, ct);
    public void Add(object entity)
    {
        Added.Add(entity);
        if (entity is TenantSubscription term) { term.Tenant = Row!; term.PlanVersion = Versions.Single(v => v.PlanVersionId == term.PlanVersionId); Row!.Subscriptions.Add(term); }
        if (entity is OutboxMessage message) Outbox.Add(message);
    }
    public Task SaveAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
    public void Clear() => Clears++;
    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, string? conflict = null, IsolationLevel? isolation = null)
    {
        // Like a real rolled-back DB transaction: restore persisted state while keeping external call history.
        var snapshot = JsonSerializer.Serialize(Row, CopyOptions);
        var registration = JsonSerializer.Serialize(Registration, CopyOptions);
        var addedCount = Added.Count;
        var outboxCount = Outbox.Count;
        var saves = Saves;
        try { var result = await work(); if (CommitFailure is not null) throw CommitFailure; return result; }
        catch
        {
            Row = JsonSerializer.Deserialize<Tenant>(snapshot, CopyOptions);
            Registration = JsonSerializer.Deserialize<AssociationRegistration>(registration, CopyOptions)!;
            Added.RemoveRange(addedCount, Added.Count - addedCount);
            Outbox.RemoveRange(outboxCount, Outbox.Count - outboxCount);
            Saves = saves;
            throw;
        }
    }
    public Task CancelAsync(PlatformSubscriptionInvoiceRequested source, string reason, CancellationToken ct)
    {
        CancellationCalls.Add((source, reason));
        if (CancellationFailure is not null) throw CancellationFailure;
        CancelledInvoices.Add(source.EventId);
        return Task.CompletedTask;
    }
    public Task<Guid[]> DueTenantsAsync(DateTimeOffset now, int batch, CancellationToken ct) => Task.FromResult(Row is not null && Row.Status != TenantStatus.CLOSED && Row.Subscriptions.Any(s => (s.Status == TenantSubscriptionStatus.ACTIVE || s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId is not null && s.Operation != SubscriptionOperation.INITIAL) && (s.EndsAt <= now || s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.StartsAt <= now)) ? new[] { Row.TenantId } : []);
    // A candidate can be stale by the time the handler locks the subscription.
    public SubscriptionCandidate[]? OverdueCandidates { get; set; }
    public Task<SubscriptionCandidate[]> OverdueAsync(DateTimeOffset now, DateTimeOffset cutoff, int batch, CancellationToken ct)
    {
        if (OverdueCandidates is not null) return Task.FromResult(OverdueCandidates);
        if (Row is null || Row.Status is TenantStatus.CLOSED or TenantStatus.SUSPENDED)
            return Task.FromResult(Array.Empty<SubscriptionCandidate>());

        var candidates = Row.Subscriptions
            .Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId is null && s.CreatedAt <= cutoff)
            .Where(s => Outbox.Any(m => m.AggregateId == s.SubscriptionId
                && m.EventType == SubscriptionInvoiceRequest.EventType && PaymentDue(m, s) <= now))
            .OrderBy(s => s.CreatedAt).Take(batch)
            .Select(s => new SubscriptionCandidate(s.TenantId, s.SubscriptionId)).ToArray();
        return Task.FromResult(candidates);
    }

    private static DateTimeOffset PaymentDue(OutboxMessage message, TenantSubscription term)
    {
        using var payload = JsonDocument.Parse(message.Payload);
        return payload.RootElement.TryGetProperty("paymentDueAt", out var value) && value.ValueKind != JsonValueKind.Null ? value.GetDateTimeOffset() : term.CreatedAt.AddDays(14);
    }
    public Task<TenantSubscription[]> RenewalCandidatesAsync(DateTimeOffset now, int batch, CancellationToken ct) => Task.FromResult(Row?.Status != TenantStatus.ACTIVE ? [] : Row.Subscriptions.Where(s => SubscriptionRenewalNotice.Days(s, Row.Subscriptions, now) is { } days && !Outbox.Any(m => m.AggregateId == s.SubscriptionId && m.EventType == SubscriptionRenewalNotice.EventType && m.AggregateType == "SubscriptionRenewal" + days)).Take(batch).ToArray());
}
