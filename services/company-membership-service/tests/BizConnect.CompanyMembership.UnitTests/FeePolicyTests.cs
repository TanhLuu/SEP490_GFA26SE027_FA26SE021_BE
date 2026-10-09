using System.Net;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class FeePolicyTests
{
    private sealed class Credentials : IBillingCallCredentials
    { public Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose, Guid tenantId, CancellationToken ct) => Task.FromResult(new BillingCallCredential("Bearer", "controlled-unit-handle")); }
    private sealed class Response : HttpMessageHandler
    {
        public object Body = new { feeRequired = false, chargeRuleId = (Guid?)null, evaluatedAt = DateTimeOffset.UtcNow };
        public HttpStatusCode Status = HttpStatusCode.OK;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if(request.Content?.Headers.ContentType?.MediaType=="application/grpc") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable){Version=HttpVersion.Version20});

            Assert.Equal("/api/internal/billing/membership-fee-policy", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(Status) { Content = JsonContent.Create(Body) });
        }
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Policy_ExactZeroOneDto_RejectsContradictionsMalformedFieldsAndFailureStatuses()
    {
        using var handler = new Response(); using var client = new BillingMembershipFeeClient(new HttpClient(handler), new Credentials(), "https://localhost:5600");
        var tenant = Guid.NewGuid(); var tier = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        Assert.Equal(0, await client.ApplicableRuleCountAsync(tenant, tier, now, default));
        handler.Body = new { feeRequired = true, chargeRuleId = Guid.NewGuid(), evaluatedAt = now }; Assert.Equal(1, await client.ApplicableRuleCountAsync(tenant, tier, now, default));
        foreach (var invalid in new object[] { new { feeRequired = true, chargeRuleId = (Guid?)null, evaluatedAt = now },
            new { feeRequired = false, chargeRuleId = Guid.NewGuid(), evaluatedAt = now }, new { feeRequired = false, chargeRuleId = (Guid?)null },
            new { feeRequired = false, chargeRuleId = (Guid?)null, evaluatedAt = now, amount = 1 },
            new { feeRequired = false, chargeRuleId = (Guid?)null, evaluatedAt = now.ToOffset(TimeSpan.FromHours(7)) } })
        { handler.Body = invalid; Assert.Equal("BILLING_INVALID_RESPONSE", (await Assert.ThrowsAsync<BusinessException>(() => client.ApplicableRuleCountAsync(tenant, tier, now, default))).Code); }
        foreach (var (status, code) in new[] { (409, "BILLING_POLICY_AMBIGUOUS"), (401, "BILLING_AUTHENTICATION_FAILED"), (403, "BILLING_AUTHENTICATION_FAILED"), (503, "BILLING_DEPENDENCY_UNAVAILABLE") })
        { handler.Status = (HttpStatusCode)status; Assert.Equal(code, (await Assert.ThrowsAsync<BusinessException>(() => client.ApplicableRuleCountAsync(tenant, tier, now, default))).Code); }
    }
}
