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
/// billing-payment-service. The price is the association's EVENT_FEE charge rule for the event in Billing.
/// </summary>
public sealed class BillingEventFeeClient(IHttpClientFactory clients, CommunityPrivateClient tokens, IConfiguration config, IHostEnvironment environment) : IEventBillingClient
{
    public const string Scope = "billing.event-fee.create billing.event-fee.read";
    public bool Configured => !string.IsNullOrWhiteSpace(config["BillingEventFee:BaseUrl"]);

    public async Task CancelUnpaidAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, CancellationToken ct)
    {
        if (registrations.Count == 0)
            return;
        using var response = await SendAsync(tenant, HttpMethod.Post, "api/internal/billing/event-fees/cancel-unpaid", new { tenantId = tenant, operationId = operation, registrationIds = registrations }, ct);
        if (response.StatusCode == HttpStatusCode.NoContent)
            return;
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            using var json = await Json(response, ct);
            var code = json.RootElement.TryGetProperty("code", out var value) ? value.GetString() : null;
            if (code is "EVENT_PAYMENT_ALREADY_COLLECTED" or "EVENT_PAYMENT_CANCELLATION_PENDING")
                throw new EventPaymentConflictException(code);
        }

        throw new ExternalDependencyUnavailableException();
    }

    public async Task<bool> HasValidConfigurationAsync(Guid tenantId, Guid eventId, CancellationToken ct)
    {
        using var response = await SendAsync(tenantId, HttpMethod.Get, $"api/internal/billing/event-fees/events/{eventId:D}/configuration?tenantId={tenantId:D}", null, ct);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new ExternalDependencyUnavailableException();
        using var json = await Json(response, ct);
        return json.RootElement.GetProperty("eventId").GetGuid() == eventId && json.RootElement.GetProperty("configured").GetBoolean();
    }

    /// <summary>Invoice for one registration; null when Billing rejects it for good (no valid event fee price).</summary>
    public async Task<EventInvoiceRef?> CreateInvoiceAsync(Guid tenant, Guid eventId, Guid registration, Guid company, DateTimeOffset due, CancellationToken ct)
    {
        using var response = await SendAsync(tenant, HttpMethod.Post, "api/internal/billing/event-fees/invoices", new { tenantId = tenant, eventId, registrationId = registration, companyId = company, dueAt = due }, ct);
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
