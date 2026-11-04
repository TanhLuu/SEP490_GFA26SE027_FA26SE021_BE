using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount.Commands.AccountFactsRead;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistantAccount.Commands;

// FN-031-06 Ask association AI assistant and resolve requesting account
public sealed class AccountFactsReadTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestClock _clock=new();
    private readonly FakePlatformQuota _quota=new();
    private void Seed() { TestData.ApprovedBusiness(_store); TestData.Member(_store); }
    private readonly FakeBilling _billing=new();

    private Task<AiAssistantAccountSnapshot> Execute() =>
        new AccountFactsReadCommandHandler(_store, _clock, _billing, _quota).Handle(new(TestData.TenantId, TestData.AccountId, new(TestData.CompanyId)), default);

    [Fact, UnitCase("FN-031-06", "UTCID07", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_06_UTCID07_ReturnsVerifiedCurrentPackageAndBillingStatus()
    {
        Seed();
        var term = _store.Rows<MembershipPackageSubscription>().Single();
        _billing.Invoices[term.SubscriptionId] = new(term.BillingInvoiceId!.Value, TestData.TenantId, "MEMBERSHIP_FEE", term.SubscriptionId, "COMPANY", TestData.CompanyId, "TENANT", TestData.TenantId, term.DueAt, "PAID");

        var result = await Execute();

        Assert.Equal(("Standard", "PAID", TestData.CompanyId), (result.PackageName, result.MembershipFeeStatus, result.CompanyId));
        Assert.NotEmpty(result.Packages!);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-031-06", "UTCID08", "A", Pre = "Billing lookup unavailable", Input = "Valid request",
        Return = "Package returned; payment status unknown", Exception = "None")]
    public async Task FN031_06_UTCID08_UnavailableBillingStaysUnknown()
    {
        Seed();
        _billing.ReadFailure = new BusinessException(503, "BILLING_UNAVAILABLE");

        var result = await Execute();

        Assert.Null(result.MembershipFeeStatus);
        Assert.Equal("Standard", result.PackageName);
        Assert.Single(_billing.Reads);
    }
}
