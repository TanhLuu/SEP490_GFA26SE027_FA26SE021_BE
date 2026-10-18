using System.Net;
using System.Text;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

// Pure test of the cancel wire contract: no factory, database, container or network.
public sealed class BillingCancelConflictTests
{
    [Theory]
    [InlineData("SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED", "PACKAGE_PAYMENT_ALREADY_COLLECTED")]
    [InlineData("SUBSCRIPTION_PAYMENT_CANCELLATION_PENDING", "PACKAGE_PAYMENT_CANCELLATION_PENDING")]
    [InlineData("INVALID_INVOICE_TRANSITION", "BILLING_OBLIGATION_CONFLICT")]
    [InlineData(null, "BILLING_OBLIGATION_CONFLICT")]
    public async Task Cancel_conflict_tells_collected_money_apart(string? billingCode, string expected)
    {
        using var handler = new Conflict(billingCode);
        using var client = new BillingMembershipFeeClient(new HttpClient(handler, false), new ControlledBilling.Credentials(), "https://localhost:5600");
        var error = await Assert.ThrowsAsync<BusinessException>(() => client.CancelAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Quá hạn thanh toán", default));
        Assert.Equal((409, expected), (error.Status, error.Code));
    }

    private sealed class Conflict(string? code) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)
            {
                Content = new StringContent(code is null ? "not json" : $$"""{"status":409,"title":"{{code}}","code":"{{code}}"}""", Encoding.UTF8, "application/json")
            });
    }
}
