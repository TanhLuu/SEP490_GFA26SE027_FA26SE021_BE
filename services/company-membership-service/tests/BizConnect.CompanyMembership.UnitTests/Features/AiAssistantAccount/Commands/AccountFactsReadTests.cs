using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount.Commands.AccountFactsRead;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistantAccount.Commands;

// FN-063-01 Create conversation and send assistant question
public sealed class AccountFactsReadTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestClock _clock=new();
    private readonly FakePlatformQuota _quota=new();
    private void Seed() { TestData.ApprovedBusiness(_store); TestData.Member(_store); }
    private readonly FakeBilling _billing=new();

    private Task<AiAssistantAccountSnapshot> Execute() =>
        new AccountFactsReadCommandHandler(_store, _clock, _billing, _quota).Handle(new(TestData.TenantId, TestData.AccountId, new(TestData.CompanyId)), default);

    [Fact, UnitCase("FN-063-01", "UTCID09", "A", Pre = "Active member; billing lookup unavailable", Input = "Assistant reads the company's account facts",
        Return = "Package 'Standard' returned; membership fee status unknown", Exception = "None")]
    public async Task FN063_01_UTCID09_UnavailableBillingStaysUnknown()
    {
        Seed();
        _billing.ReadFailure = new BusinessException(503, "BILLING_UNAVAILABLE");

        var result = await Execute();

        Assert.Null(result.MembershipFeeStatus);
        Assert.Equal("Standard", result.PackageName);
        Assert.Equal(("Standard", 100_000m), (result.CurrentPackage!.Name, result.CurrentPackage.Price));
        Assert.Single(_billing.Reads);
    }
}
