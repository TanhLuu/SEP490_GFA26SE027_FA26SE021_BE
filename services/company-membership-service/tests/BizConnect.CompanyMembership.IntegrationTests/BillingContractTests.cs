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
    public async Task ActualV1WireContract_UsesFiveFields_InternalPolicy_AndDistinctAuthPurposes()
    {
        using var handler = new ControlledBilling(); using var client = handler.Client(); var request = Request();
        foreach (var count in new[] { 0, 1 })
        { handler.RuleCount = count; Assert.Equal(count, await client.ApplicableRuleCountAsync(request.TenantId, request.MembershipTierId, DateTimeOffset.UtcNow, default)); }
        handler.RuleCount = 2;
        Assert.Equal("BILLING_POLICY_AMBIGUOUS", (await Assert.ThrowsAsync<BusinessException>(() => client.ApplicableRuleCountAsync(request.TenantId, request.MembershipTierId, DateTimeOffset.UtcNow, default))).Code);
        foreach (var status in new[] { HttpStatusCode.Created, HttpStatusCode.OK })
        { handler.CreateStatus = status; Assert.Equal(handler.InvoiceId, (await client.CreateAsync(request, default)).InvoiceId); }
        handler.LookupStatus = HttpStatusCode.OK;
        Assert.Equal(handler.InvoiceId, (await client.FindBySourceAsync(request.TenantId, request.MembershipFeeObligationId, default))!.InvoiceId);
        handler.LookupStatus = HttpStatusCode.NotFound; Assert.Null(await client.FindBySourceAsync(request.TenantId, request.MembershipFeeObligationId, default));
        foreach (var call in handler.Calls.Where(x => x.Json is not null))
        {
            Assert.Equal("/api/internal/billing/membership-fee-invoices", call.Path);
            using var json = JsonDocument.Parse(call.Json!);
            Assert.Equal(new[] { "companyId", "dueAt", "membershipFeeObligationId", "membershipTierId", "tenantId" }, json.RootElement.EnumerateObject().Select(x => x.Name).Order().ToArray());
            Assert.Equal(request.MembershipFeeObligationId, json.RootElement.GetProperty("membershipFeeObligationId").GetGuid());
        }
        Assert.Equal(2, handler.Auth.Calls.Count(x => x.Purpose == BillingCredentialPurpose.ServiceInvoiceCreate));
        Assert.Equal(3, handler.Auth.Calls.Count(x => x.Purpose == BillingCredentialPurpose.ServicePolicyRead));
        Assert.Equal(2, handler.Auth.Calls.Count(x => x.Purpose == BillingCredentialPurpose.ServiceInvoiceRead));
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
        handler.RuleStatus = HttpStatusCode.ServiceUnavailable;
        Assert.Equal(503, (await Assert.ThrowsAsync<BusinessException>(() => client.ApplicableRuleCountAsync(request.TenantId, request.MembershipTierId, DateTimeOffset.UtcNow, default))).Status);
        handler.TimeoutAll = true;
        Assert.Equal("BILLING_TIMEOUT", (await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(request, default))).Code);
        handler.TimeoutAll = false; handler.Malformed = true;
        Assert.Equal("BILLING_INVALID_RESPONSE", (await Assert.ThrowsAsync<BusinessException>(() => client.ApplicableRuleCountAsync(request.TenantId, request.MembershipTierId, DateTimeOffset.UtcNow, default))).Code);
        Assert.Equal("BILLING_INVALID_RESPONSE", (await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(request, default))).Code);
        handler.Malformed = false; handler.CreateStatus = HttpStatusCode.Created; handler.WrongCorrelation = true;
        Assert.Equal("BILLING_CORRELATION_CONFLICT", (await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(request, default))).Code);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task RuntimeCredentialAndDestinationBoundaries_FailClosedWithoutSending()
    {
        using var handler = new ControlledBilling(); var request = Request();
        using var missing = new BillingMembershipFeeClient(new HttpClient(handler, false), new UnconfiguredBillingCallCredentials(), "https://localhost:5105");
        Assert.Equal("BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED", (await Assert.ThrowsAsync<BusinessException>(() => missing.CreateAsync(request, default))).Code);
        foreach (var destination in new[] { "http://localhost:5105", "https://example.invalid:5105", "https://localhost:5105/path", "https://localhost:5105/?q=value" })
        {
            using var invalid = new BillingMembershipFeeClient(new HttpClient(handler, false), handler.Auth, destination);
            Assert.Equal("BILLING_DEPENDENCY_NOT_CONFIGURED", (await Assert.ThrowsAsync<BusinessException>(() => invalid.CreateAsync(request, default))).Code);
        }
        Assert.Empty(handler.Calls);
    }
}
