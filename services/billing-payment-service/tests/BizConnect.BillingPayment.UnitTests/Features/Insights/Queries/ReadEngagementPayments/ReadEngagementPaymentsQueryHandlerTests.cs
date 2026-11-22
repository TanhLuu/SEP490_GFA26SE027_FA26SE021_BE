using BizConnect.BillingPayment.Application.Features.Insights;
using BizConnect.BillingPayment.Application.Features.Insights.Queries.ReadEngagementPayments;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Insights.Queries.ReadEngagementPayments;

public sealed class ReadEngagementPaymentsQueryHandlerTests
{
    private sealed class Store : IEngagementPaymentStore
    {
        public Task<EngagementPaymentFacts> ReadAsync(Guid tenant, Guid company, CancellationToken ct) =>
            Task.FromResult(new EngagementPaymentFacts(tenant, company, TestData.T0, 2, TestData.T0.AddDays(-40)));
    }

    [Fact]
    public async Task ReturnsOverdueFactsOfCompany()
    {
        var (tenant, company) = (Guid.NewGuid(), Guid.NewGuid());

        var facts = await new ReadEngagementPaymentsQueryHandler(new Store()).Handle(new(tenant, company), default);

        Assert.Equal((tenant, company, 2), (facts.TenantId, facts.CompanyId, facts.OverdueInvoices));
    }
}
