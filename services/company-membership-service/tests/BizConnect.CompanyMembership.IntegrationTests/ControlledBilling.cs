using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.AspNetCore.WebUtilities;

namespace BizConnect.CompanyMembership.IntegrationTests;

// Real Billing wire shapes over a controlled HTTP handler, never an unsecured live Billing server.
public sealed class ControlledBilling : HttpMessageHandler
{
    public sealed class Credentials : IBillingCallCredentials
    {
        public ConcurrentQueue<(BillingCredentialPurpose Purpose, Guid Tenant)> Calls { get; } = new();
        private readonly string handle = "controlled-billing-" + Guid.NewGuid().ToString("N");
        public Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose, Guid tenantId, CancellationToken ct)
        { Calls.Enqueue((purpose, tenantId)); return Task.FromResult(new BillingCallCredential("Bearer", handle)); }
    }
    public Credentials Auth { get; } = new();
    public ConcurrentQueue<(string Path, string? Json)> Calls { get; } = new();
    public ConcurrentQueue<MembershipFeeInvoiceRequestV1> Requests { get; } = new();
    public int RuleCount { get; set; } = 1;
    public HttpStatusCode RuleStatus { get; set; } = HttpStatusCode.OK;
    public HttpStatusCode CreateStatus { get; set; } = HttpStatusCode.Created;
    public HttpStatusCode LookupStatus { get; set; } = HttpStatusCode.NotFound;
    public bool TimeoutCreate { get; set; }
    public bool TimeoutAll { get; set; }
    public bool Malformed { get; set; }
    public bool WrongCorrelation { get; set; }
    public string InvoiceStatus { get; set; } = "ISSUED";
    public Guid InvoiceId { get; } = Guid.NewGuid();
    public MembershipFeeInvoiceRequestV1? Original { get; private set; }
    public BillingMembershipFeeClient Client() => new(new HttpClient(this, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(2) }, Auth, "https://localhost:5600");
    public object Invoice(MembershipFeeInvoiceRequestV1 request) => new
    {
        invoiceId = InvoiceId, invoiceNumber = "controlled-reference", tenantId = request.TenantId,
        sourceType = "MEMBERSHIP_FEE", sourceId = WrongCorrelation ? Guid.NewGuid() : request.MembershipFeeObligationId,
        payerType = "COMPANY", payerId = request.CompanyId, payeeType = "TENANT", payeeId = request.TenantId,
        currency = "VND", subtotal = 120000m, totalAmount = 120000m, paidAmount = 0m, status = InvoiceStatus,
        issuedAt = DateTimeOffset.UtcNow, dueAt = request.DueAt, version = 0
    };
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // This controlled dependency implements REST only; exercise the permitted transport fallback.
        if (request.Content?.Headers.ContentType?.MediaType == "application/grpc") return new(HttpStatusCode.ServiceUnavailable) { Version = HttpVersion.Version20 };

        var text = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        Calls.Enqueue((request.RequestUri!.PathAndQuery, text));
        Xunit.Assert.NotNull(request.Headers.Authorization);
        if (TimeoutAll) throw new TaskCanceledException("private controlled failure");
        if (Malformed) return new(HttpStatusCode.OK) { Content = new StringContent("{}") };
        if (request.RequestUri.AbsolutePath == "/api/internal/billing/membership-fee-policy")
        {
            if (RuleStatus != HttpStatusCode.OK) return Failure(RuleStatus);
            var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            Xunit.Assert.NotEqual(Guid.Empty, Guid.Parse(query["tenantId"]!));
            Xunit.Assert.NotEqual(Guid.Empty, Guid.Parse(query["membershipTierId"]!));
            Xunit.Assert.Equal(2, query.Count);
            if (RuleCount > 1) return Failure(HttpStatusCode.Conflict);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { feeRequired = RuleCount == 1,
                chargeRuleId = RuleCount == 1 ? (Guid?)Guid.NewGuid() : null, evaluatedAt = DateTimeOffset.UtcNow }) };
        }
        if (request.Method == HttpMethod.Post)
        {
            var command = JsonSerializer.Deserialize<MembershipFeeInvoiceRequestV1>(text!, BusinessApi.Json)!;
            Original ??= command; Requests.Enqueue(command);
            if (TimeoutCreate) throw new TaskCanceledException("private controlled failure");
            return CreateStatus is HttpStatusCode.OK or HttpStatusCode.Created ? new(CreateStatus) { Content = JsonContent.Create(Invoice(command)) } : Failure(CreateStatus);
        }
        return LookupStatus == HttpStatusCode.OK && Original is not null
            ? new(HttpStatusCode.OK) { Content = JsonContent.Create(new { invoice = Invoice(Original), lines = Array.Empty<object>(), history = Array.Empty<object>() }) }
            : Failure(LookupStatus);
    }
    private static HttpResponseMessage Failure(HttpStatusCode status) => new(status) { Content = new StringContent("private provider message must never be surfaced") };
}
