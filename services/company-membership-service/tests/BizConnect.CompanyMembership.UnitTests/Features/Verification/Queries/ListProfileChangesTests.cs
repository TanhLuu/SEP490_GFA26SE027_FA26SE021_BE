using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListProfileChanges;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-020-01 View and edit company profile
public sealed class ListProfileChangesTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeDocuments _files=new();
    private CompanySuspensionActions Suspension() => new(new BillingInvoiceStatusHandlerActions(_store,_clock,new FakeBilling(),new FakeMemberships(_store)),_store,_actor,_clock);
    private CompanyVerificationActions Actions() => new(Suspension(),_store,_actor,_clock,_files,_store,new FakeRegistrations(_store),new FakeVerifications(_store));

    [Fact, UnitCase("FN-020-01", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN020_01_UTCID06_ReturnsOwnProfileAuditWithoutModification()
    {
        TestData.ApprovedBusiness(_store);
        _store.Seed(new CompanyProfileChange { ChangeId = Guid.NewGuid(), CompanyId = TestData.CompanyId, Field = "DISPLAY_NAME", NewValue = "New name", Source = ProfileChangeSource.CASE_APPROVED, ChangedAt = TestData.Now });

        var result = await new ListProfileChangesQueryHandler(Actions(), _store, _actor).Handle(new(TestData.CompanyId, false), default);

        Assert.Equal(("DISPLAY_NAME", "New name"), (Assert.Single(result).Field, result[0].NewValue));
        Assert.Equal(0, _store.Saves);
    }
}
