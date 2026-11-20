using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class VerificationWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal readonly FakeDocuments Files=new();
    internal CompanySuspensionActions Suspension() => new(new BillingInvoiceStatusHandlerActions(Store,Clock,new FakeBilling(),new FakeMemberships(Store)),Store,Actor,Clock);
    internal CompanyVerificationActions Actions() => new(Suspension(),Store,Actor,Clock,Files,Store,new FakeRegistrations(Store),new FakeVerifications(Store));
    internal CompanyVerificationCase Seed(VerificationCaseStatus status=VerificationCaseStatus.AWAITING_OWNER,VerificationCaseKind kind=VerificationCaseKind.CHANGE_REQUEST)
    {
        if(!Store.Rows<Company>().Any()) TestData.ApprovedBusiness(Store);
        if(!Store.Rows<RegistrationDocumentType>().Any()) Store.Seed(TestData.DocumentType());
        return Store.Seed(new CompanyVerificationCase { CaseId=Guid.NewGuid(),CompanyId=TestData.CompanyId,Kind=kind,Status=status,Reason="Update verified business information",ProposedDisplayName=kind==VerificationCaseKind.CHANGE_REQUEST ? "New business name" : null,RequestedDocumentTypes=kind==VerificationCaseKind.REVERIFICATION ? ["ESTABLISHMENT"] : [],OpenedByAccountId=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-2),UpdatedAt=TestData.Now.AddDays(-2),SubmittedAt=status==VerificationCaseStatus.SUBMITTED ? TestData.Now.AddDays(-1) : null,Version=2 });
    }
}
