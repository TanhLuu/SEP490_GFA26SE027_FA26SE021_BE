using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipBillingRulesTests
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void OnlyActiveMembershipSatisfiesActiveCapabilities_AndClosedFinancialStatusesAreRecognized()
    {
        foreach (var status in Enum.GetValues<MembershipStatus>())
            Assert.Equal(status == MembershipStatus.ACTIVE, MembershipBillingRules.ActiveCapability(status));
        foreach (var status in new[] { "DRAFT", "ISSUED", "OVERDUE", "PARTIALLY_PAID", "PAID", "VOID", "REFUNDED" }) Assert.True(MembershipBillingRules.InvoiceStatus(status));
        Assert.False(MembershipBillingRules.InvoiceStatus("browser-success")); Assert.False(MembershipBillingRules.InvoiceStatus("paid"));
        var persisted = new DateTimeOffset(2026, 10, 4, 0, 0, 0, TimeSpan.Zero);
        Assert.True(MembershipBillingRules.SamePersistedInstant(persisted, persisted.AddTicks(9)));
        Assert.False(MembershipBillingRules.SamePersistedInstant(persisted, persisted.AddTicks(10)));
        Assert.False(MembershipBillingRules.SamePersistedInstant(persisted.AddTicks(9), persisted.AddTicks(10)));
        Assert.False(MembershipBillingRules.SamePersistedInstant(persisted, persisted.ToOffset(TimeSpan.FromHours(1))));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void InvoiceCorrelationRejectsEveryMaterialMismatchWithoutFinancialAuthority()
    {
        var request = new MembershipFeeInvoiceRequestV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(1));
        var invoice = new BillingInvoiceReference(Guid.NewGuid(), request.TenantId, "MEMBERSHIP_FEE", request.MembershipFeeObligationId, "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt);
        MembershipBillingRules.Correlate(invoice, request);
        foreach (var invalid in new[] { invoice with { InvoiceId = Guid.Empty }, invoice with { TenantId = Guid.NewGuid() }, invoice with { SourceType = "EVENT_FEE" },
            invoice with { SourceId = Guid.NewGuid() }, invoice with { PayerType = "ACCOUNT" }, invoice with { PayerId = Guid.NewGuid() },
            invoice with { PayeeType = "PLATFORM" }, invoice with { PayeeId = Guid.NewGuid() }, invoice with { DueAt = request.DueAt.AddDays(1) } })
            Assert.Equal("BILLING_CORRELATION_CONFLICT", Assert.Throws<BusinessException>(() => MembershipBillingRules.Correlate(invalid, request)).Code);
    }
}
