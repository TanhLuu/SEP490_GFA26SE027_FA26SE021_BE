using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class BillingEventFeeClientTests
{
    private static readonly Guid Tenant = Guid.NewGuid(), Registration = Guid.NewGuid(), Company = Guid.NewGuid();
    [Fact]
    public async Task InvoiceUsesTenantBoundServiceTokenAndRejectsForeignResponse()
    {
        var handler = new Handler(HttpStatusCode.Created);
        var client = Client(handler);
        Assert.NotNull(await client.CreateInvoiceAsync(Tenant, Guid.NewGuid(), Registration, Company, DateTimeOffset.UtcNow.AddDays(1), default));
        var token = new JsonWebToken(handler.Authorization!);
        Assert.Equal("community-event-service", token.Subject);
        Assert.Contains("billing-payment-service", token.Audiences);
        Assert.Equal(Tenant.ToString("D"), token.GetPayloadValue<string>("tenant_id"));
        Assert.Contains("billing.event-fee.create", token.GetPayloadValue<string>("scope"));
        handler.ForeignTenant = true;
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => client.InvoiceAsync(Tenant, Registration, default));
    }
    [Theory]
    [InlineData(422, false)]
    [InlineData(400, false)]
    [InlineData(503, true)]
    [InlineData(401, true)]
    [InlineData(409, true)]
    public async Task OnlyPermanentValidationRejectionsReleaseRegistration(int status, bool retry)
    {
        var client = Client(new Handler((HttpStatusCode)status));
        var operation = () => client.CreateInvoiceAsync(Tenant, Guid.NewGuid(), Registration, Company, DateTimeOffset.UtcNow.AddDays(1), default);
        if (retry) await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(operation);
        else Assert.Null(await operation());
    }
    [Theory]
    [InlineData("EVENT_PAYMENT_ALREADY_COLLECTED")]
    [InlineData("EVENT_PAYMENT_CANCELLATION_PENDING")]
    public async Task CancellationKeepsFinancialConflictsVisible(string code)
    {
        var client = Client(new Handler(HttpStatusCode.Conflict) { ErrorCode = code });
        var failure = await Assert.ThrowsAsync<BizConnect.CommunityEvent.Application.Events.EventPaymentConflictException>(
            () => client.CancelUnpaidAsync(Tenant, Guid.NewGuid(), [Registration], default));
        Assert.Equal(code, failure.Code);
        if (code == "EVENT_PAYMENT_ALREADY_COLLECTED")
            Assert.Equal("Sự kiện đã có khoản phí được thanh toán nên không thể hủy.", failure.Message);
    }
    private static BillingEventFeeClient Client(Handler handler)
    {
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["BillingEventFee:BaseUrl"] = "https://billing.example/", ["BillingEventFee:AllowedAuthority"] = "billing.example",
            ["CommunityLookupServiceAuthentication:Issuer"] = "test-community", ["CommunityLookupServiceAuthentication:KeyId"] = "test-key",
            ["CommunityLookupServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        var http = new HttpClient(handler);
        var environment = new Host();
        var tokens = new CommunityPrivateClient(http, new HttpContextAccessor(), config, environment,
            new ClaimsCurrentActor(new ClaimsPrincipal()), TimeProvider.System);
        return new(new Factory(http), tokens, config, environment);
    }
    private sealed class Factory(HttpClient http) : IHttpClientFactory { public HttpClient CreateClient(string name) => http; }
    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class Handler(HttpStatusCode status) : HttpMessageHandler
    {
        public string? Authorization { get; private set; }
        public bool ForeignTenant { get; set; }
        public string? ErrorCode { get; set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Authorization = request.Headers.Authorization?.Parameter;
            if (ErrorCode is not null) return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(JsonSerializer.Serialize(new { code = ErrorCode })) });
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(JsonSerializer.Serialize(new {
                invoiceId = Guid.NewGuid(), sourceType = "EVENT_FEE", sourceId = Registration, tenantId = ForeignTenant ? Guid.NewGuid() : Tenant,
                payerType = "COMPANY", payerId = Company, payeeType = "TENANT", payeeId = Tenant, status = "ISSUED"
            })) });
        }
    }
}
