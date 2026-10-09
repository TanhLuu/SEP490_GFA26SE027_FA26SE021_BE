using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.Contracts.Billing.V1;
using Grpc.Core;
using Grpc.Net.Client;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class UnconfiguredBillingCallCredentials : IBillingCallCredentials
{
    public Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose, Guid tenantId, CancellationToken ct) =>
        throw new BusinessException(503, "BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED");
}

public sealed class BillingMembershipFeeClient(HttpClient client, IBillingCallCredentials credentials, string? baseUrl, string? allowedAuthority = null) : IBillingMembershipFeeClient, IDisposable
{
    private Uri Destination(string path = "")
    {
        var authority = allowedAuthority ?? "localhost:5105";
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new BusinessException(503, "BILLING_DEPENDENCY_NOT_CONFIGURED");
        return string.IsNullOrEmpty(path) ? uri : new(uri, path);
    }

    private async Task<Metadata> GetHeadersAsync(Guid tenant, BillingCredentialPurpose purpose, CancellationToken ct)
    {
        var credential = await credentials.GetAsync(purpose, tenant, ct);
        Rules.Require(credential.Scheme == "Bearer" && !string.IsNullOrWhiteSpace(credential.Value) &&
            credential.Value.Length <= 16384 && !credential.Value.Any(char.IsWhiteSpace), 503, "BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED");
        return new Metadata { { "Authorization", $"{credential.Scheme} {credential.Value}" } };
    }

    public async Task<int> ApplicableRuleCountAsync(Guid tenantId, Guid tierId, DateTimeOffset at, CancellationToken ct)
    {
        try
        {
            using var channel = GrpcChannel.ForAddress(Destination(), new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
            var billingClient = new BillingMembershipFeeService.BillingMembershipFeeServiceClient(channel);
            var headers = await GetHeadersAsync(tenantId, BillingCredentialPurpose.ServicePolicyRead, ct);

            var response = await billingClient.GetMembershipFeePolicyAsync(new GetMembershipFeePolicyRequest
            {
                TenantId = tenantId.ToString("D"),
                MembershipTierId = tierId.ToString("D")
            }, headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);

            using var policyJson = JsonDocument.Parse(JsonSerializer.Serialize(new { feeRequired = response.FeeRequired,
                chargeRuleId = string.IsNullOrEmpty(response.ChargeRuleId) ? null : response.ChargeRuleId, evaluatedAt = response.EvaluatedAt }));
            return Policy(policyJson.RootElement);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied || ex.StatusCode == StatusCode.Unauthenticated)
        {
            throw new BusinessException(503, "BILLING_AUTHENTICATION_FAILED");
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            return await ApplicableRuleCountRestAsync(tenantId, tierId, at, ct);
        }
        catch (RpcException error) { throw RpcFailure(error, BillingCredentialPurpose.ServicePolicyRead); }
    }

    private async Task<int> ApplicableRuleCountRestAsync(Guid tenantId, Guid tierId, DateTimeOffset at, CancellationToken ct)
    {
        var path = $"/api/internal/billing/membership-fee-policy?tenantId={tenantId:D}&membershipTierId={tierId:D}";
        using var json = await SendRestAsync(HttpMethod.Get, path, tenantId, BillingCredentialPurpose.ServicePolicyRead, null, false, ct);
        return Policy(json!.RootElement);
    }

    private static int Policy(JsonElement root)
    {

        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 3 ||
            !root.TryGetProperty("feeRequired", out var required) || required.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            !root.TryGetProperty("chargeRuleId", out var rule) || !root.TryGetProperty("evaluatedAt", out _)) throw Invalid();
        if (At(root, "evaluatedAt") == default) throw Invalid();
        if (required.GetBoolean()) { _ = Id(root, "chargeRuleId"); return 1; }
        if (rule.ValueKind != JsonValueKind.Null) throw Invalid();
        return 0;
    }

    public async Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        try
        {
            using var channel = GrpcChannel.ForAddress(Destination(), new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
            var billingClient = new BillingMembershipFeeService.BillingMembershipFeeServiceClient(channel);
            var headers = await GetHeadersAsync(request.TenantId, BillingCredentialPurpose.ServiceInvoiceCreate, ct);

            var response = await billingClient.CreateMembershipFeeInvoiceAsync(new CreateMembershipFeeInvoiceRequest
            {
                TenantId = request.TenantId.ToString("D"),
                ObligationId = request.MembershipFeeObligationId.ToString("D"),
                CompanyId = request.CompanyId.ToString("D"),
                TierId = request.MembershipTierId.ToString("D"),
                DueAt = request.DueAt.ToString("O")
            }, headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);

            var invoice = Reference(response);
            MembershipBillingRules.Correlate(invoice, request);
            return invoice;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied || ex.StatusCode == StatusCode.Unauthenticated)
        {
            throw new BusinessException(503, "BILLING_AUTHENTICATION_FAILED");
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            return await CreateRestAsync(request, ct);
        }
        catch (RpcException error) { throw RpcFailure(error, BillingCredentialPurpose.ServiceInvoiceCreate); }
    }

    private async Task<BillingInvoiceReference> CreateRestAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        using var json = await SendRestAsync(HttpMethod.Post, "/api/internal/billing/membership-fee-invoices", request.TenantId,
            BillingCredentialPurpose.ServiceInvoiceCreate, request, false, ct);
        var invoice = Reference(json!.RootElement);
        MembershipBillingRules.Correlate(invoice, request);
        return invoice;
    }

    public async Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct)
    {
        try
        {
            using var channel = GrpcChannel.ForAddress(Destination(), new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
            var billingClient = new BillingMembershipFeeService.BillingMembershipFeeServiceClient(channel);
            var headers = await GetHeadersAsync(tenantId, BillingCredentialPurpose.ServiceInvoiceRead, ct);

            var response = await billingClient.GetMembershipFeeInvoiceBySourceAsync(new GetMembershipFeeInvoiceBySourceRequest
            {
                TenantId = tenantId.ToString("D"),
                SourceId = obligationId.ToString("D")
            }, headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);

            if (response.Invoice is null) throw Invalid();
            var invoice = Reference(response.Invoice);
            if (invoice.TenantId != tenantId || invoice.SourceType != "MEMBERSHIP_FEE" || invoice.SourceId != obligationId)
                throw Invalid();
            return invoice;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied || ex.StatusCode == StatusCode.Unauthenticated)
        {
            throw new BusinessException(503, "BILLING_AUTHENTICATION_FAILED");
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            return await FindBySourceRestAsync(tenantId, obligationId, ct);
        }
        catch (RpcException error) { throw RpcFailure(error, BillingCredentialPurpose.ServiceInvoiceRead); }
    }

    private async Task<BillingInvoiceReference?> FindBySourceRestAsync(Guid tenantId, Guid obligationId, CancellationToken ct)
    {
        using var json = await SendRestAsync(HttpMethod.Get, $"/api/internal/billing/membership-fee-invoices/by-source/{obligationId:D}?tenantId={tenantId:D}", tenantId,
            BillingCredentialPurpose.ServiceInvoiceRead, null, true, ct);
        if (json is null) return null;
        if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("invoice", out var invoice)) throw Invalid();
        var reference = Reference(invoice);
        if (reference.TenantId != tenantId || reference.SourceType != "MEMBERSHIP_FEE" || reference.SourceId != obligationId) throw Invalid();
        return reference;
    }

    private async Task<JsonDocument?> SendRestAsync(HttpMethod method, string path, Guid tenant, BillingCredentialPurpose purpose, object? input, bool missingAllowed, CancellationToken ct)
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

    private static BusinessException RpcFailure(RpcException error, BillingCredentialPurpose purpose)
    {
        var status = error.StatusCode switch { StatusCode.InvalidArgument => 400, StatusCode.NotFound => 404,
            StatusCode.AlreadyExists or StatusCode.FailedPrecondition => 409, _ => 503 };
        var trailer = error.Trailers.FirstOrDefault(x => x.Key == "http-status")?.Value;
        if (int.TryParse(trailer, NumberStyles.None, CultureInfo.InvariantCulture, out var original) && original is 400 or 404 or 409 or 422)
            status = original;
        return status switch
        {
            400 => new BusinessException(400, "BILLING_REQUEST_REJECTED"),
            404 => new BusinessException(503, "BILLING_CONTRACT_NOT_FOUND"),
            409 => new BusinessException(409, purpose == BillingCredentialPurpose.ServicePolicyRead ? "BILLING_POLICY_AMBIGUOUS" : "BILLING_OBLIGATION_CONFLICT"),
            422 => new BusinessException(422, "BILLING_RULE_UNAVAILABLE"),
            _ => new BusinessException(503, "BILLING_DEPENDENCY_UNAVAILABLE")
        };
    }

    private static BusinessException Invalid() => new(503, "BILLING_INVALID_RESPONSE");
    private static Guid Id(JsonElement e, string key) => e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String && p.TryGetGuid(out var id) && id != Guid.Empty ? id : throw Invalid();
    private static string Text(JsonElement e, string key) => e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()! : throw Invalid();
    private static DateTimeOffset At(JsonElement e, string key) => e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String && p.TryGetDateTimeOffset(out var at) && at.Offset == TimeSpan.Zero ? at : throw Invalid();

    private static BillingInvoiceReference Reference(MembershipFeeInvoiceResponse response)
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(new { invoiceId = response.InvoiceId, tenantId = response.TenantId,
            sourceType = response.SourceType, sourceId = response.SourceId, payerType = response.PayerType, payerId = response.PayerId,
            payeeType = response.PayeeType, payeeId = response.PayeeId, dueAt = response.DueAt, status = response.Status }));
        return Reference(json.RootElement);
    }

    private static BillingInvoiceReference Reference(JsonElement invoice)
    {
        if (invoice.ValueKind != JsonValueKind.Object) throw Invalid();
        if (!MembershipBillingRules.InvoiceStatus(Text(invoice, "status"))) throw Invalid();
        return new(Id(invoice, "invoiceId"), Id(invoice, "tenantId"), Text(invoice, "sourceType"), Id(invoice, "sourceId"),
            Text(invoice, "payerType"), Id(invoice, "payerId"), Text(invoice, "payeeType"), Id(invoice, "payeeId"), At(invoice, "dueAt"), Text(invoice, "status"));
    }

    public void Dispose() => client.Dispose();
}
