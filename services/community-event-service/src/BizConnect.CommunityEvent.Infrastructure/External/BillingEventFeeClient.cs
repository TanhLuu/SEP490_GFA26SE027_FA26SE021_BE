using BizConnect.CommunityEvent.Domain.Enums;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.CommunityEvent.Infrastructure.External;
/// <summary>
/// Billing event-fee edge (`BillingEventFee:BaseUrl`). Service token bound to the event's tenant, audience
/// billing-payment-service. The price is the immutable fee of the event in Community.
/// </summary>
public sealed class BillingEventFeeClient(IHttpClientFactory clients, CommunityPrivateClient tokens, IConfiguration config, IHostEnvironment environment) : IEventBillingClient, IEventFeeRefunds
{
    public const string Scope = "billing.event-fee.create billing.event-fee.read";
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    public bool Configured => !string.IsNullOrWhiteSpace(config["BillingEventFee:BaseUrl"]);

    public Task CancelUnpaidAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, CancellationToken ct) =>
        CancelFeesAsync(tenant, operation, registrations, false, ct);

    public Task CancelEventFeesAsync(Guid tenant, Guid eventId, IReadOnlyList<Guid> registrations, CancellationToken ct) =>
        CancelFeesAsync(tenant, eventId, registrations, true, ct);

    private async Task CancelFeesAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, bool keepCollected, CancellationToken ct)
    {
        if (registrations.Count == 0)
            return;
        using var response = await SendAsync(tenant, HttpMethod.Post, "api/internal/billing/event-fees/cancel-unpaid", new { tenantId = tenant, operationId = operation, registrationIds = registrations, keepCollected }, ct);
        if (response.StatusCode == HttpStatusCode.NoContent)
            return;
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            using var json = await Json(response, ct);
            var code = json.RootElement.TryGetProperty("code", out var value) ? value.GetString() : null;
            if (code is "EVENT_PAYMENT_ALREADY_COLLECTED" or "EVENT_PAYMENT_CANCELLATION_PENDING")
                throw new EventPaymentConflictException(code);
        }
        // Billing answered but PayOS did not confirm the closure: only the registrations of this call wait for the next try.
        if (response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable)
            throw new EventPaymentConflictException("EVENT_PAYMENT_CANCELLATION_PENDING");

        throw new ExternalDependencyUnavailableException();
    }

    /// <summary>Invoice for one registration; null when Billing rejects it for good (no valid event fee price).</summary>
    public async Task<EventInvoiceRef?> CreateInvoiceAsync(Guid tenant, Guid eventId, string eventTitle, Guid registration, Guid company, DateTimeOffset due, decimal amount, CancellationToken ct)
    {
        using var response = await SendAsync(tenant, HttpMethod.Post, "api/internal/billing/event-fees/invoices", new { tenantId = tenant, eventId, eventTitle, registrationId = registration, companyId = company, dueAt = due, amount }, ct);
        if (response.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest)
            return null;
        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Created))
            throw new ExternalDependencyUnavailableException();
        return await Invoice(response, tenant, registration, ct, company);
    }

    public async Task<EventInvoiceRef?> InvoiceAsync(Guid tenant, Guid registration, CancellationToken ct)
    {
        using var response = await SendAsync(tenant, HttpMethod.Get, $"api/internal/billing/event-fees/invoices/by-source/{registration:D}?tenantId={tenant:D}", null, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        if (response.StatusCode != HttpStatusCode.OK)
            throw new ExternalDependencyUnavailableException();
        return await Invoice(response, tenant, registration, ct);
    }

    public async Task<bool> CanReceiveAsync(Guid tenant, CancellationToken ct)
    {
        using var response = await SendAsync(tenant, HttpMethod.Get, $"api/internal/billing/event-fees/receiving?tenantId={tenant:D}", null, ct);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new ExternalDependencyUnavailableException();
        using var json = await Json(response, ct);
        return json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("available", out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : throw new ExternalDependencyUnavailableException();
    }

    public async Task<IReadOnlyList<EventFeePayment>> PaymentsAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct)
    {
        using var response = await SendAsync(tenant, HttpMethod.Post, "api/internal/billing/event-fees/payments/lookup", new { tenantId = tenant, registrationIds = registrations }, ct);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new ExternalDependencyUnavailableException();
        return await Read<EventFeePayment[]>(response, ct);
    }

    public Task<EventFeePayment> RecordAsync(Guid tenant, Guid registration, Guid account, EventFeeRefundRequest request, CancellationToken ct) =>
        RefundAsync(tenant, "api/internal/billing/event-fees/refunds", new { tenantId = tenant, registrationId = registration, accountId = account, refundedOn = request.RefundedOn, note = request.Note }, ct);

    public Task<EventFeePayment> RevokeAsync(Guid tenant, Guid registration, Guid account, Guid eventFeeRefundId, string reason, CancellationToken ct) =>
        RefundAsync(tenant, "api/internal/billing/event-fees/refunds/revoke", new { tenantId = tenant, registrationId = registration, accountId = account, eventFeeRefundId, reason }, ct);

    public async Task<IReadOnlyList<EventFeeRefundHistoryEntry>> HistoryAsync(Guid tenant, Guid registration, CancellationToken ct)
    {
        using var response = await SendAsync(tenant, HttpMethod.Post, "api/internal/billing/event-fees/refunds/history", new { tenantId = tenant, registrationId = registration }, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new NotFoundException();
        if (response.StatusCode != HttpStatusCode.OK)
            throw new ExternalDependencyUnavailableException();
        return await Read<EventFeeRefundHistoryEntry[]>(response, ct);
    }

    private async Task<EventFeePayment> RefundAsync(Guid tenant, string path, object body, CancellationToken ct)
    {
        using var response = await SendAsync(tenant, HttpMethod.Post, path, body, ct);
        if (response.StatusCode == HttpStatusCode.OK)
            return await Read<EventFeePayment>(response, ct);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.Conflict)
        {
            // Billing's rule codes (for example EVENT_FEE_REFUND_ALREADY_RECORDED) reach the caller unchanged.
            using var json = await Json(response, ct);
            var code = json.RootElement.TryGetProperty("code", out var value) ? value.GetString() : null;
            if (!string.IsNullOrWhiteSpace(code) && code.Length <= 100)
                throw new EventFeeRefundException((int)response.StatusCode, code);
        }

        throw new ExternalDependencyUnavailableException();
    }

    private static async Task<T> Read<T>(HttpResponseMessage response, CancellationToken ct)
    {
        using var json = await Json(response, ct);
        try
        {
            return json.RootElement.Deserialize<T>(WebJson) ?? throw new ExternalDependencyUnavailableException();
        }
        catch (Exception e)when (e is JsonException or NotSupportedException or InvalidOperationException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    private async Task<HttpResponseMessage> SendAsync(Guid tenant, HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var endpoint = CommunityHttp.Endpoint(config, environment, "BillingEventFee");
        using var request = new HttpRequestMessage(method, new Uri(endpoint, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(tenant, "billing-payment-service", Scope));
        request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
        if (body is not null)
            request.Content = JsonContent.Create(body);
        try
        {
            return await clients.CreateClient(nameof(BillingEventFeeClient)).SendAsync(request, ct);
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new ExternalDependencyUnavailableException();
        }
        catch (HttpRequestException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    private static async Task<JsonDocument> Json(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        if (text.Length > 65536)
            throw new ExternalDependencyUnavailableException();
        try
        {
            return JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    private static async Task<EventInvoiceRef> Invoice(HttpResponseMessage response, Guid tenant, Guid registration, CancellationToken ct, Guid? company = null)
    {
        using var json = await Json(response, ct);
        var root = json.RootElement;
        try
        {
            if (root.GetProperty("sourceType").GetString() != "EVENT_FEE" || root.GetProperty("sourceId").GetGuid() != registration || root.GetProperty("tenantId").GetGuid() != tenant || root.GetProperty("payeeType").GetString() != "TENANT" || root.GetProperty("payeeId").GetGuid() != tenant || root.GetProperty("payerType").GetString() != "COMPANY" || company is not null && root.GetProperty("payerId").GetGuid() != company)
                throw new ExternalDependencyUnavailableException();
            var id = root.GetProperty("invoiceId").GetGuid();
            var status = root.GetProperty("status").GetString();
            if (id == Guid.Empty || string.IsNullOrWhiteSpace(status))
                throw new ExternalDependencyUnavailableException();
            return new(id, status);
        }
        catch (Exception e)when (e is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
