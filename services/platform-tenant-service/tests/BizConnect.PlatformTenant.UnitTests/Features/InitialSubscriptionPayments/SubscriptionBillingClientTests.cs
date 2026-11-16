using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;
using BizConnect.PlatformTenant.Infrastructure.External;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.InitialSubscriptionPayments;

public sealed class SubscriptionBillingClientTests
{
    [Fact]
    public async Task Adapter_preserves_invoice_payment_and_refresh_transport_contracts()
    {
        using var setup = new Setup();
        var tenant = Guid.NewGuid(); var subscription = Guid.NewGuid(); var intent = Guid.NewGuid();
        var request = new InitialPaymentRequest(Guid.NewGuid(), "https://portal.example", "/registration", Guid.NewGuid());
        await setup.Client.GetInvoiceAsync(tenant, subscription, default);
        await setup.Client.CreatePaymentAsync(tenant, subscription, request, default);
        await setup.Client.RefreshPaymentAsync(tenant, subscription, intent, default);

        var calls = setup.Transport.Calls;
        Assert.Equal(3, calls.Count);
        var root = $"/api/internal/billing/platform-subscription-invoices/by-source/{subscription:D}";
        Assert.Equal(new[] { root, root + "/payment-intents", root + $"/payment-intents/{intent:D}/refresh" }, calls.Select(x => x.Path.AbsolutePath));
        Assert.Equal(new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Post }, calls.Select(x => x.Method));
        Assert.All(calls, call => Assert.Equal($"?tenantId={tenant:D}", call.Path.Query));
        Assert.All(calls, call => Assert.Equal(tenant.ToString(), call.Tenant));
        Assert.Equal("billing.platform-subscription.read", calls[0].Scope);
        Assert.All(calls.Skip(1), call => Assert.Equal("billing.platform-subscription.read billing.platform-subscription.pay", call.Scope));
        using var body = JsonDocument.Parse(calls[1].Body!);
        Assert.Equal(request.ClientRequestId, body.RootElement.GetProperty("clientRequestId").GetGuid());
        Assert.Equal(request.RegistrationId, body.RootElement.GetProperty("registrationId").GetGuid());
        Assert.Null(calls[0].Body);
        Assert.Null(calls[2].Body);
    }

    [Fact]
    public async Task Upstream_http_failure_is_translated_to_application_unavailability()
    {
        using var setup = new Setup();
        setup.Transport.Status = HttpStatusCode.BadGateway;
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => setup.Client.GetInvoiceAsync(Guid.NewGuid(), Guid.NewGuid(), default));
        Assert.Contains("Billing returned 502", Assert.Single(setup.Log.Messages));
    }

    [Fact]
    public async Task Rejected_service_token_is_logged_with_its_code_and_the_fix()
    {
        using var setup = new Setup();
        setup.Transport.Status = HttpStatusCode.Unauthorized;
        setup.Transport.Content = "{\"title\":\"UNAUTHENTICATED\",\"code\":\"UNAUTHENTICATED\"}";
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => setup.Client.CreatePaymentAsync(Guid.NewGuid(), Guid.NewGuid(),
            new InitialPaymentRequest(Guid.NewGuid(), "https://portal.example", "/registration", Guid.NewGuid()), default));
        var message = Assert.Single(setup.Log.Messages);
        Assert.Contains("Billing returned 401 (UNAUTHENTICATED)", message);
        Assert.Contains("Configure-LocalDevelopment.ps1", message);
    }

    [Fact]
    public async Task Unreachable_billing_is_logged_as_a_connection_problem()
    {
        using var setup = new Setup();
        setup.Transport.Unreachable = true;
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => setup.Client.GetInvoiceAsync(Guid.NewGuid(), Guid.NewGuid(), default));
        Assert.Contains("Billing is unreachable", Assert.Single(setup.Log.Messages));
    }

    private sealed class Setup : IDisposable
    {
        private readonly string _key = Path.Combine(Path.GetTempPath(), "bizconnect-billing-test-" + Guid.NewGuid().ToString("N") + ".pem");
        private readonly HttpClient _http;
        public Transport Transport { get; } = new();
        public SubscriptionBillingClient Client { get; }
        public CapturingLogger Log { get; } = new();
        public Setup()
        {
            using var rsa = RSA.Create(2048);
            File.WriteAllText(_key, rsa.ExportRSAPrivateKeyPem());
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PlatformIntegration:BillingBaseUrl"] = "https://billing.example/",
                ["PlatformServiceCredentials:Issuer"] = "test-platform",
                ["PlatformServiceCredentials:KeyId"] = "test-key",
                ["PlatformServiceCredentials:PrivateKeyPath"] = _key
            }).Build();
            _http = new(Transport);
            Client = new(new PlatformMachineClient(_http, config), Log);
        }
        public void Dispose() { _http.Dispose(); File.Delete(_key); }
    }
    private sealed class Transport : HttpMessageHandler
    {
        public HttpStatusCode Status = HttpStatusCode.OK;
        public string Content = "{\"invoiceId\":\"test-invoice\"}";
        public bool Unreachable;
        public List<(HttpMethod Method, Uri Path, string? Body, string Scope, string Tenant)> Calls = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (Unreachable)
                throw new HttpRequestException("Connection refused");
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(request.Headers.Authorization!.Parameter);
            Calls.Add((request.Method, request.RequestUri!, request.Content is null ? null : await request.Content.ReadAsStringAsync(ct),
                jwt.Claims.Single(x => x.Type == "scope").Value, jwt.Claims.Single(x => x.Type == "tenant_id").Value));
            return new(Status) { Content = new StringContent(Content) };
        }
    }

    private sealed class CapturingLogger : ILogger<SubscriptionBillingClient>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
}
