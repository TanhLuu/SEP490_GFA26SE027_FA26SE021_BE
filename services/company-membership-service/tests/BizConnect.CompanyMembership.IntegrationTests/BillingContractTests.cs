using System.Net;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

public sealed class BillingContractTests
{
    private static MembershipFeeInvoiceRequestV1 Request() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(2));
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task InvoiceWireContract_UsesDistinctCreateAndReadAuthPurposes()
    {
        using var handler = new ControlledBilling(); using var client = handler.Client(); var request = Request();
        foreach (var status in new[] { HttpStatusCode.Created, HttpStatusCode.OK })
        { handler.CreateStatus = status; Assert.Equal(handler.InvoiceId, (await client.CreateAsync(request, default)).InvoiceId); }
        handler.LookupStatus = HttpStatusCode.OK;
        Assert.Equal(handler.InvoiceId, (await client.FindBySourceAsync(request.TenantId, request.MembershipFeeObligationId, default))!.InvoiceId);
        handler.LookupStatus = HttpStatusCode.NotFound; Assert.Null(await client.FindBySourceAsync(request.TenantId, request.MembershipFeeObligationId, default));
        foreach (var call in handler.Calls.Where(x => x.Json is not null))
        {
            Assert.Equal("/api/internal/billing/membership-fee-invoices", call.Path);
            using var json = JsonDocument.Parse(call.Json!);
            // Exactly the V1 contract record (pricing fields were added for Billing to compute the amount), camelCase on the wire.
            var contract = typeof(MembershipFeeInvoiceRequestV1).GetProperties().Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]).Order().ToArray();
            Assert.Equal(contract, json.RootElement.EnumerateObject().Select(x => x.Name).Order().ToArray());
            Assert.Equal(request.MembershipFeeObligationId, json.RootElement.GetProperty("membershipFeeObligationId").GetGuid());
        }
        // Two operations each; every operation asks for a purpose-bound credential for the gRPC attempt and again for the
        // REST fallback (this controlled Billing serves REST only). Purposes are never shared between create and read.
        Assert.Equal(2 * 2, handler.Auth.Calls.Count(x => x.Purpose == BillingCredentialPurpose.ServiceInvoiceCreate));
        Assert.Equal(2 * 2, handler.Auth.Calls.Count(x => x.Purpose == BillingCredentialPurpose.ServiceInvoiceRead));
        Assert.DoesNotContain(handler.Calls, x => x.Path.Contains("charge-rules", StringComparison.Ordinal));
        Assert.All(handler.Auth.Calls, x => Assert.Equal(request.TenantId, x.Tenant));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task StatusFailures_TimeoutAndMalformedEvidence_AreSafeAndNeverBecomeFree()
    {
        using var handler = new ControlledBilling(); using var client = handler.Client(); var request = Request();
        foreach (var (status, expectedStatus, code) in new[] { (400, 400, "BILLING_REQUEST_REJECTED"), (401, 503, "BILLING_AUTHENTICATION_FAILED"),
            (403, 503, "BILLING_AUTHENTICATION_FAILED"), (404, 503, "BILLING_CONTRACT_NOT_FOUND"), (409, 409, "BILLING_OBLIGATION_CONFLICT"),
            (422, 422, "BILLING_RULE_UNAVAILABLE"), (500, 503, "BILLING_DEPENDENCY_UNAVAILABLE") })
        {
            handler.CreateStatus = (HttpStatusCode)status;
            var error = await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(request, default));
            Assert.Equal(expectedStatus, error.Status); Assert.Equal(code, error.Code); Assert.DoesNotContain("private", error.Message);
        }
        handler.TimeoutAll = true;
        Assert.Equal("BILLING_TIMEOUT", (await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(request, default))).Code);
        handler.TimeoutAll = false; handler.Malformed = true;
        Assert.Equal("BILLING_INVALID_RESPONSE", (await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(request, default))).Code);
        handler.Malformed = false; handler.CreateStatus = HttpStatusCode.Created; handler.WrongCorrelation = true;
        Assert.Equal("BILLING_CORRELATION_CONFLICT", (await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(request, default))).Code);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task RuntimeCredentialAndDestinationBoundaries_FailClosedWithoutSending()
    {
        using var handler = new ControlledBilling(); var request = Request();
        using var missing = new BillingMembershipFeeClient(new HttpClient(handler, false), new UnconfiguredBillingCallCredentials(), "https://localhost:5600");
        Assert.Equal("BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED", (await Assert.ThrowsAsync<BusinessException>(() => missing.CreateAsync(request, default))).Code);
        foreach (var destination in new[] { "http://localhost:5600", "https://example.invalid:5105", "https://localhost:5600/path", "https://localhost:5600/?q=value" })
        {
            using var invalid = new BillingMembershipFeeClient(new HttpClient(handler, false), handler.Auth, destination);
            Assert.Equal("BILLING_DEPENDENCY_NOT_CONFIGURED", (await Assert.ThrowsAsync<BusinessException>(() => invalid.CreateAsync(request, default))).Code);
        }
        Assert.Empty(handler.Calls);
    }
    private sealed class UnconfiguredBillingCallCredentials : IBillingCallCredentials
    {
        public Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose, Guid tenantId, CancellationToken ct) =>
            throw new BusinessException(503, "BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED");
    }
}
