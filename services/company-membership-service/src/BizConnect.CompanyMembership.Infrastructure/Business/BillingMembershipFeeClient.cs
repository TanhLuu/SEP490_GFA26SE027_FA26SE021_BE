using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class UnconfiguredBillingCallCredentials : IBillingCallCredentials
{
    public Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose, Guid tenantId, CancellationToken ct) =>
        throw new BusinessException(503, "BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED");
}
// A narrow HTTP consumer, not Billing entities/EF or an alternative financial authority.
public sealed class BillingMembershipFeeClient(HttpClient client, IBillingCallCredentials credentials, string? baseUrl, string? allowedAuthority = null) : IBillingMembershipFeeClient, IDisposable
{
    private Uri Destination(string path)
    {
        // Credential-bearing egress requires the deployment's explicit authority allowlist.
        // A caller cannot override either setting. Existing approved local authority remains default.
        var authority = allowedAuthority ?? "localhost:5105";
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new BusinessException(503, "BILLING_DEPENDENCY_NOT_CONFIGURED");
        return new(uri, path);
    }
    private async Task<JsonDocument?> SendAsync(HttpMethod method, string path, Guid tenant, BillingCredentialPurpose purpose, object? input, bool missingAllowed, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, Destination(path));
            var credential = await credentials.GetAsync(purpose, tenant, ct);
            Rules.Require(credential.Scheme == "Bearer" && !string.IsNullOrWhiteSpace(credential.Value) &&
                credential.Value.Length <= 16384 && !credential.Value.Any(char.IsWhiteSpace), 503, "BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED");
            request.Headers.Authorization = new AuthenticationHeaderValue(credential.Scheme, credential.Value);
            if (input is not null) request.Content = JsonContent.Create(input);
            using var response = await client.SendAsync(request, ct);
            if (missingAllowed && response.StatusCode == HttpStatusCode.NotFound) return null;
            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Created))
                throw response.StatusCode switch
                {
                    HttpStatusCode.BadRequest => new BusinessException(400, "BILLING_REQUEST_REJECTED"),
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new BusinessException(503, "BILLING_AUTHENTICATION_FAILED"),
                    HttpStatusCode.NotFound => new BusinessException(503, "BILLING_CONTRACT_NOT_FOUND"),
                    HttpStatusCode.Conflict => new BusinessException(409, purpose == BillingCredentialPurpose.ServicePolicyRead ? "BILLING_POLICY_AMBIGUOUS" : "BILLING_OBLIGATION_CONFLICT"),
                    HttpStatusCode.UnprocessableEntity => new BusinessException(422, "BILLING_RULE_UNAVAILABLE"),
                    _ => new BusinessException(503, "BILLING_DEPENDENCY_UNAVAILABLE")
                };
            return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new BusinessException(503, "BILLING_TIMEOUT"); }
        catch (HttpRequestException) { throw new BusinessException(503, "BILLING_DEPENDENCY_UNAVAILABLE"); }
        catch (JsonException) { throw new BusinessException(503, "BILLING_INVALID_RESPONSE"); }
    }
    private static BusinessException Invalid() => new(503, "BILLING_INVALID_RESPONSE");
    private static Guid Id(JsonElement e, string key) => e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String && p.TryGetGuid(out var id) && id != Guid.Empty ? id : throw Invalid();
    private static string Text(JsonElement e, string key) => e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()! : throw Invalid();
    private static DateTimeOffset At(JsonElement e, string key) => e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String && p.TryGetDateTimeOffset(out var at) && at.Offset == TimeSpan.Zero ? at : throw Invalid();
    public async Task<int> ApplicableRuleCountAsync(Guid tenantId, Guid tierId, DateTimeOffset at, CancellationToken ct)
    {
        // Retain the application port's 0/1 contract; only Billing chooses evaluation time.
        var path = $"/api/internal/billing/membership-fee-policy?tenantId={tenantId:D}&membershipTierId={tierId:D}";
        using var json = await SendAsync(HttpMethod.Get, path, tenantId, BillingCredentialPurpose.ServicePolicyRead, null, false, ct);
        var root = json!.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 3 ||
            !root.TryGetProperty("feeRequired", out var required) || required.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            !root.TryGetProperty("chargeRuleId", out var rule) || !root.TryGetProperty("evaluatedAt", out _)) throw Invalid();
        if (At(root, "evaluatedAt") == default) throw Invalid();
        if (required.GetBoolean()) { _ = Id(root, "chargeRuleId"); return 1; }
        if (rule.ValueKind != JsonValueKind.Null) throw Invalid();
        return 0;
    }
    private static BillingInvoiceReference Reference(JsonElement invoice)
    {
        if (invoice.ValueKind != JsonValueKind.Object) throw Invalid();
        return new(Id(invoice, "invoiceId"), Id(invoice, "tenantId"), Text(invoice, "sourceType"), Id(invoice, "sourceId"),
            Text(invoice, "payerType"), Id(invoice, "payerId"), Text(invoice, "payeeType"), Id(invoice, "payeeId"), At(invoice, "dueAt"), Text(invoice, "status"));
    }
    public async Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        using var json = await SendAsync(HttpMethod.Post, "/api/internal/billing/membership-fee-invoices", request.TenantId,
            BillingCredentialPurpose.ServiceInvoiceCreate, request, false, ct);
        var invoice = Reference(json!.RootElement); MembershipBillingRules.Correlate(invoice, request); return invoice;
    }
    public async Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct)
    {
        using var json = await SendAsync(HttpMethod.Get, $"/api/internal/billing/membership-fee-invoices/by-source/{obligationId:D}?tenantId={tenantId:D}", tenantId,
            BillingCredentialPurpose.ServiceInvoiceRead, null, true, ct);
        if (json is null) return null;
        if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("invoice", out var invoice)) throw Invalid();
        return Reference(invoice);
    }
    public void Dispose() => client.Dispose();
}
