using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class EventFeeInvoiceTests
{
    private static readonly Guid Tenant = Guid.NewGuid(), Event = Guid.NewGuid(), Registration = Guid.NewGuid(), Company = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 10, 13, 8, 0, 0, TimeSpan.Zero);
    private const string Create = "billing.event-fee.create", Read = "billing.event-fee.read";

    private static (EventFeeInvoiceService Service, Store Store) Build(string service = "community-event-service", Guid? tenant = null,
        params ChargeRule[] rules)
    {
        var caller = new BillingServiceActor();
        caller.SetVerifiedIdentity(new BillingServiceIdentity(service, tenant ?? Tenant, [Create, Read]));
        var store = new Store(rules);
        return (new EventFeeInvoiceService(store, caller, new FixedClock()), store);
    }

    private static ChargeRule Rule(decimal amount = 150000) => new()
    {
        ChargeRuleId = Guid.NewGuid(), TenantId = Tenant, ChargeType = ChargeType.EVENT_FEE, SourceRefId = Event, Amount = amount,
        BillingCycle = BillingCycle.ONE_TIME, EffectiveFrom = Now.AddDays(-1), Status = ActiveStatus.ACTIVE, CreatedAt = Now.AddDays(-1)
    };

    private static EventFeeInvoiceRequestV1 Request() => new(Tenant, Event, Registration, Company, Now.AddDays(3));

    [Fact]
    public async Task InvoicesTheRegistrationAtTheEventPriceOnceAndReturnsTheSnapshotOnRetry()
    {
        var (service, store) = Build(rules: Rule());
        var first = await service.CreateAsync(Request(), CancellationToken.None);
        Assert.True(first.Created);
        Assert.Equal((InvoiceSourceType.EVENT_FEE, Registration, PayerType.COMPANY, Company, PayeeType.TENANT, (Guid?)Tenant, 150000m, InvoiceStatus.ISSUED),
            (first.Invoice.SourceType, first.Invoice.SourceId, first.Invoice.PayerType, first.Invoice.PayerId, first.Invoice.PayeeType,
             first.Invoice.PayeeId, first.Invoice.TotalAmount, first.Invoice.Status));
        var retry = await service.CreateAsync(Request(), CancellationToken.None);
        Assert.False(retry.Created);
        Assert.Equal(first.Invoice.InvoiceId, retry.Invoice.InvoiceId);
        Assert.Single(store.Invoices);
        Assert.Equal(first.Invoice.InvoiceId, (await service.BySourceAsync(Registration, Tenant, CancellationToken.None)).InvoiceId);
    }

    [Fact]
    public async Task ConfigurationNeedsExactlyOneValidEventFeeRule()
    {
        Assert.Equal(150000m, (await Build(rules: Rule()).Service.ConfigurationAsync(Tenant, Event, CancellationToken.None)).Amount);
        Assert.False((await Build().Service.ConfigurationAsync(Tenant, Event, CancellationToken.None)).Configured);
        Assert.False((await Build(rules: [Rule(), Rule()]).Service.ConfigurationAsync(Tenant, Event, CancellationToken.None)).Configured);
        var missing = await Assert.ThrowsAsync<BillingException>(() => Build().Service.CreateAsync(Request(), CancellationToken.None));
        Assert.Equal((422, "EVENT_FEE_CHARGE_RULE_NOT_AVAILABLE"), (missing.Status, missing.Code));
    }

    [Theory]
    [InlineData("company-membership-service", false)]
    [InlineData("community-event-service", true)]
    public async Task OnlyCommunityBoundToTheSameTenantMayCall(string service, bool otherTenant)
    {
        var (fees, _) = Build(service, otherTenant ? Guid.NewGuid() : Tenant, Rule());
        var error = await Assert.ThrowsAsync<BillingException>(() => fees.CreateAsync(Request(), CancellationToken.None));
        Assert.Equal((403, "EVENT_FEE_CALLER_FORBIDDEN"), (error.Status, error.Code));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Store(ChargeRule[] rules) : IInvoiceStore
    {
        public List<Invoice> Invoices { get; } = [];
        private readonly List<InvoiceLine> _lines = [];
        public Task<T> InSourceTransactionAsync<T>(InvoiceSourceType type, Guid source, Guid tenant, Func<Task<T>> operation, CancellationToken ct) => operation();
        public Task<T> InInvoiceTransactionAsync<T>(Guid id, Func<Task<T>> operation, CancellationToken ct) => operation();
        public Task<IReadOnlyList<Invoice>> BySourceAsync(InvoiceSourceType type, Guid source, Guid? tenant, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Invoice>>(Invoices.Where(x => x.SourceType == type && x.SourceId == source && (tenant == null || x.TenantId == tenant)).ToArray());
        public Task<Invoice?> ByIdAsync(Guid id, Guid? tenant, CancellationToken ct) => Task.FromResult(Invoices.SingleOrDefault(x => x.InvoiceId == id));
        public Task<Page<Invoice>> ListAsync(InvoiceQuery query, Guid? authorizedTenant, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<InvoiceLine>> LinesAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<InvoiceLine>>(_lines.Where(x => x.InvoiceId == id).ToArray());
        public Task<IReadOnlyList<InvoiceStatusHistory>> HistoryAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceStatusHistory>>([]);
        public Task<IReadOnlyList<ChargeRule>> EffectiveMembershipRulesAsync(Guid tenant, Guid package, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ChargeRule>> EffectiveEventRulesAsync(Guid tenant, Guid eventId, DateTimeOffset now, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ChargeRule>>(rules.Where(x => x.TenantId == tenant && x.SourceRefId == eventId).Take(2).ToArray());
        public void AddInvoice(Invoice invoice, IReadOnlyList<InvoiceLine> lines, InvoiceStatusHistory initial) { Invoices.Add(invoice); _lines.AddRange(lines); }
        public void AddHistory(InvoiceStatusHistory history) { }
        public void AddEvent(OutboxMessage message) { }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
