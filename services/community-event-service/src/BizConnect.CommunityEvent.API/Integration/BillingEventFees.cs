using BizConnect.CommunityEvent.Domain;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.CommunityEvent.API.Integration;

/// <summary>
/// Billing event-fee edge (`BillingEventFee:BaseUrl`). Service token bound to the event's tenant, audience
/// billing-payment-service. The price is the association's EVENT_FEE charge rule for the event in Billing.
/// </summary>
public sealed class BillingEventFeeClient(IHttpClientFactory clients, CommunityPrivateClient tokens, IConfiguration config,
    IHostEnvironment environment) : IEventFeeConfigurationBoundary, IEventPaymentCancellation
{
    public const string Scope = "billing.event-fee.create billing.event-fee.read";

    public sealed record InvoiceRef(Guid InvoiceId, string Status);

    public bool Configured => !string.IsNullOrWhiteSpace(config["BillingEventFee:BaseUrl"]);

    public async Task CancelUnpaidAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, CancellationToken ct)
    {
        if (registrations.Count == 0) return;
        using var response = await SendAsync(tenant, HttpMethod.Post, "api/internal/billing/event-fees/cancel-unpaid",
            new { tenantId = tenant, operationId = operation, registrationIds = registrations }, ct);
        if (response.StatusCode == HttpStatusCode.NoContent) return;
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            using var json = await Json(response, ct);
            var code = json.RootElement.TryGetProperty("code", out var value) ? value.GetString() : null;
            if (code is "EVENT_PAYMENT_ALREADY_COLLECTED" or "EVENT_PAYMENT_CANCELLATION_PENDING") throw new EventPaymentConflictException(code);
        }
        throw new ExternalDependencyUnavailableException();
    }

    public async Task<bool> HasValidConfigurationAsync(Guid tenantId, Guid eventId, CancellationToken ct)
    {
        using var response = await SendAsync(tenantId, HttpMethod.Get,
            $"api/internal/billing/event-fees/events/{eventId:D}/configuration?tenantId={tenantId:D}", null, ct);
        if (response.StatusCode != HttpStatusCode.OK) throw new ExternalDependencyUnavailableException();
        using var json = await Json(response, ct);
        return json.RootElement.GetProperty("eventId").GetGuid() == eventId && json.RootElement.GetProperty("configured").GetBoolean();
    }

    /// <summary>Invoice for one registration; null when Billing rejects it for good (no valid event fee price).</summary>
    public async Task<InvoiceRef?> CreateInvoiceAsync(Guid tenant, Guid eventId, Guid registration, Guid company, DateTimeOffset due, CancellationToken ct)
    {
        using var response = await SendAsync(tenant, HttpMethod.Post, "api/internal/billing/event-fees/invoices",
            new { tenantId = tenant, eventId, registrationId = registration, companyId = company, dueAt = due }, ct);
        if (response.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest) return null;
        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Created)) throw new ExternalDependencyUnavailableException();
        return await Invoice(response, tenant, registration, ct, company);
    }

    public async Task<InvoiceRef?> InvoiceAsync(Guid tenant, Guid registration, CancellationToken ct)
    {
        using var response = await SendAsync(tenant, HttpMethod.Get,
            $"api/internal/billing/event-fees/invoices/by-source/{registration:D}?tenantId={tenant:D}", null, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (response.StatusCode != HttpStatusCode.OK) throw new ExternalDependencyUnavailableException();
        return await Invoice(response, tenant, registration, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(Guid tenant, HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var endpoint = CommunityHttp.Endpoint(config, environment, "BillingEventFee");
        using var request = new HttpRequestMessage(method, new Uri(endpoint, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(tenant, "billing-payment-service", Scope));
        request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
        if (body is not null) request.Content = JsonContent.Create(body);
        try { return await clients.CreateClient(nameof(BillingEventFeeClient)).SendAsync(request, ct); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new ExternalDependencyUnavailableException(); }
        catch (HttpRequestException) { throw new ExternalDependencyUnavailableException(); }
    }

    private static async Task<JsonDocument> Json(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        if (text.Length > 65536) throw new ExternalDependencyUnavailableException();
        try { return JsonDocument.Parse(text); }
        catch (JsonException) { throw new ExternalDependencyUnavailableException(); }
    }

    private static async Task<InvoiceRef> Invoice(HttpResponseMessage response, Guid tenant, Guid registration, CancellationToken ct, Guid? company = null)
    {
        using var json = await Json(response, ct);
        var root = json.RootElement;
        try
        {
            if (root.GetProperty("sourceType").GetString() != "EVENT_FEE" || root.GetProperty("sourceId").GetGuid() != registration ||
                root.GetProperty("tenantId").GetGuid() != tenant || root.GetProperty("payeeType").GetString() != "TENANT" ||
                root.GetProperty("payeeId").GetGuid() != tenant || root.GetProperty("payerType").GetString() != "COMPANY" ||
                company is not null && root.GetProperty("payerId").GetGuid() != company)
                throw new ExternalDependencyUnavailableException();
            var id = root.GetProperty("invoiceId").GetGuid();
            var status = root.GetProperty("status").GetString();
            if (id == Guid.Empty || string.IsNullOrWhiteSpace(status)) throw new ExternalDependencyUnavailableException();
            return new(id, status);
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException or FormatException)
        { throw new ExternalDependencyUnavailableException(); }
    }
}

/// <summary>
/// Paid-event registrations: "EventFeeInvoiceRequested" outbox facts become Billing invoices, and pending registrations
/// are confirmed once their invoice is PAID (pull model: Billing needs no Community credentials).
/// Every Billing outcome enters through the existing Inbox-deduplicated handlers with deterministic delivery ids.
/// </summary>
public sealed class EventFeeDispatcher(CommunityEventDbContext db, BillingEventFeeClient billing, IServiceScopeFactory scopes, TimeProvider clock)
{
    public const string Requested = "EventFeeInvoiceRequested";
    public const int MaxAttempts = 10;

    private sealed record RequestedFact(Guid EventId, Guid RegistrationId, Guid TenantId, Guid AccountId, Guid CompanyId, DateTimeOffset OccurredAt);

    public Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return DispatchAsync($"""
            SELECT * FROM outbox_messages WHERE event_type = {Requested}
            AND (status = {OutboxStatus.PENDING.ToString()} OR (status = {OutboxStatus.FAILED.ToString()} AND retry_count < {MaxAttempts}
                 AND occurred_at + make_interval(secs => 15 * (power(2, retry_count) - 1)) <= {now}))
            ORDER BY occurred_at, event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """, ct);
    }

    // Locks the same durable request as the worker. Concurrent delivery skips it; Billing also deduplicates by registration.
    public Task<bool> DispatchRequestAsync(Guid requestId, CancellationToken ct) => DispatchAsync($"""
        SELECT * FROM outbox_messages WHERE event_id = {requestId} AND event_type = {Requested}
        AND status = {OutboxStatus.PENDING.ToString()} FOR UPDATE SKIP LOCKED
        """, ct);

    private async Task<bool> DispatchAsync(FormattableString query, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var message = await db.OutboxMessages.FromSqlInterpolated(query).SingleOrDefaultAsync(ct);
        if (message is null) return false;
        try
        {
            await InvoiceAsync(message, ct);
            message.MarkPublished(clock.GetUtcNow());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) { message.MarkFailed(error is ExternalDependencyUnavailableException ? "BILLING_UNAVAILABLE" : "EVENT_FEE_INVOICE_FAILED"); }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task InvoiceAsync(OutboxMessage message, CancellationToken ct)
    {
        var fact = JsonSerializer.Deserialize<RequestedFact>(message.Payload) ?? throw new ArgumentException("Invalid event fee request.");
        // This is the same event lock used by cancellation and registration changes. Invoice creation cannot arrive after cancellation.
        var e = await db.Events.FromSqlInterpolated($"SELECT * FROM events WHERE event_id = {fact.EventId} AND tenant_id = {fact.TenantId} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw new ArgumentException("Unknown event.");
        var registration = await db.EventRegistrations.SingleOrDefaultAsync(r => r.EventId == fact.EventId && r.RegistrationId == fact.RegistrationId, ct);
        if (registration is null || registration.Status != EventRegistrationStatus.PENDING_PAYMENT || e.Status is EventStatus.CANCELLED or EventStatus.COMPLETED) return;
        var now = clock.GetUtcNow();
        var due = registration.HoldExpiresAt ?? new[] { registration.RegisteredAt.AddMinutes(15), e.StartsAt }.Min();
        if (due <= now) return;
        var invoice = await billing.CreateInvoiceAsync(fact.TenantId, fact.EventId, fact.RegistrationId, fact.CompanyId, due, ct);
        var previousStatus = registration.Status;
        if (invoice is null) registration.CancelFailedPayment(now);
        else
        {
            registration.RecordInvoice(invoice.InvoiceId);
            if (invoice.Status == "PAID") registration.ConfirmVerifiedPayment(e, invoice.InvoiceId,
                await db.EventRegistrations.LongCountAsync(r => r.EventId == e.EventId && (r.Status == EventRegistrationStatus.CONFIRMED || r.Status == EventRegistrationStatus.PENDING_PAYMENT), ct));
        }
        if (previousStatus != registration.Status) db.OutboxMessages.Add(CommunityLifecycleMessages.Registration(e, registration, now));
    }

    /// <summary>Confirms up to <paramref name="batch"/> pending registrations whose invoice is PAID (or records VOID).</summary>
    public async Task<int> SettlePendingAsync(int batch, CancellationToken ct)
    {
        var pending = await (from r in db.EventRegistrations.AsNoTracking()
                             join e in db.Events.AsNoTracking() on r.EventId equals e.EventId
                             where r.Status == EventRegistrationStatus.PENDING_PAYMENT && r.BillingInvoiceId != null && e.Status != EventStatus.CANCELLED
                             orderby r.RegisteredAt
                             select new { e.TenantId, r.EventId, r.RegistrationId, r.AccountId, r.CompanyId, r.BillingInvoiceId, r.RegisteredAt })
            .Take(batch).ToListAsync(ct);
        var settled = 0;
        foreach (var r in pending)
        {
            var invoice = await billing.InvoiceAsync(r.TenantId, r.RegistrationId, ct);
            if (invoice is null || invoice.InvoiceId != r.BillingInvoiceId) continue;
            var notice = new EventFeeNotice(Guid.Empty, "", 1, r.TenantId, r.EventId, r.RegistrationId, r.AccountId, r.CompanyId,
                invoice.InvoiceId, r.RegisteredAt);
            if (await SettleAsync(notice, invoice, ct)) settled++;
        }
        return settled;
    }

    private async Task<bool> SettleAsync(EventFeeNotice notice, BillingEventFeeClient.InvoiceRef invoice, CancellationToken ct)
    {
        switch (invoice.Status)
        {
            case "PAID":
                await SendAsync(new HandleEventFeePaymentVerifiedCommand(notice with
                { IntegrationEventId = DeliveryId("paid", notice.RegistrationId, invoice.InvoiceId), Kind = "EventFeePaymentVerified" }), ct);
                return true;
            case "VOID":
                await SendAsync(new HandleEventFeePaymentFailedCommand(notice with
                { IntegrationEventId = DeliveryId("void", notice.RegistrationId, invoice.InvoiceId), Kind = "EventFeePaymentFailed" }), ct);
                return true;
            default:
                return false;
        }
    }

    // Each outcome runs in its own scope: the handlers lock the event in their own transaction.
    private async Task SendAsync(IRequest command, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMediator>().Send(command, ct);
    }

    private static Guid DeliveryId(string kind, Guid registration, Guid? invoice)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"billing-event-fee:{kind}:{registration:D}:{invoice:D}"));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50); hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash.AsSpan(0, 16));
    }
}

public sealed class EventFeeWorker(IServiceScopeFactory scopes, IConfiguration configuration, TenantWorkScopes tenants,
    ILogger<EventFeeWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Runs only when the Community → Billing event-fee edge is configured.
        if (string.IsNullOrWhiteSpace(configuration["BillingEventFee:BaseUrl"])) return;
        var cycle = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var settle = cycle++ % 4 == 0;
                await tenants.ForEachAsync(async _ =>
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var dispatcher = scope.ServiceProvider.GetRequiredService<EventFeeDispatcher>();
                    for (var i = 0; i < 20 && await dispatcher.DispatchOneAsync(stoppingToken); i++) { }
                    if (settle) await dispatcher.SettlePendingAsync(50, stoppingToken);
                }, () => logger.LogWarning("Event fee cycle failed for one association; the outbox and pending registrations are retried."), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Event fee cycle failed; the outbox and pending registrations are retried."); }
            try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
