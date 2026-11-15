using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-02 Required platform documents for existing companies: request, then suspension past the deadline.
public sealed class EnforceRequiredDocumentsTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestClock _clock = new();

    private Task<RequiredDocumentsEnforcement> Enforce() => new EnforceRequiredDocumentsCommandHandler(_store, _clock).Handle(new(), default);

    private void RequireEstablishment()
    {
        var type = TestData.DocumentType();
        type.IsRequired = true;
        _store.Seed(type);
    }

    private CompanyVerificationCase OpenCase(Guid openedBy, DateTimeOffset due) => _store.Seed(new CompanyVerificationCase
    {
        CaseId = Guid.NewGuid(), CompanyId = TestData.CompanyId, Kind = VerificationCaseKind.REVERIFICATION, Status = VerificationCaseStatus.AWAITING_OWNER,
        Severity = VerificationSeverity.NOTICE, Reason = "Missing", RequestedDocumentTypes = ["ESTABLISHMENT"], DueAt = due, OpenedByAccountId = openedBy,
        CreatedAt = due.AddDays(-14), UpdatedAt = due.AddDays(-14)
    });

    [Fact, UnitCase("FN-022-02", "UTCID04", "N", Pre = "Verified ACTIVE company without a required document type", Input = "Enforcement pass",
        Return = "Platform reverification AWAITING_OWNER for the missing type, due in 14 days; owner notified", Exception = "None")]
    public async Task CompanyMissingARequiredTypeGetsARequestWithFourteenDays()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();

        var result = await Enforce();

        var item = Assert.Single(_store.Rows<CompanyVerificationCase>());
        Assert.Equal((1, 0), (result.Requested, result.Suspended));
        Assert.Equal((VerificationCaseKind.REVERIFICATION, VerificationCaseStatus.AWAITING_OWNER, Guid.Empty), (item.Kind, item.Status, item.OpenedByAccountId));
        Assert.Equal(["ESTABLISHMENT"], item.RequestedDocumentTypes);
        Assert.Equal(TestData.Now.AddDays(14), item.DueAt);
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(CompanyStatus.ACTIVE, Assert.Single(_store.Rows<Company>()).Status);
    }

    [Fact, UnitCase("FN-022-02", "UTCID05", "N", Pre = "Required type held in the approved registration", Input = "Enforcement pass",
        Return = "No request opened", Exception = "None")]
    public async Task CompanyHoldingTheTypeInItsApprovedRegistrationIsLeftAlone()
    {
        var registration = TestData.ApprovedBusiness(_store);
        _store.Seed(new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = registration.RegistrationId, DocumentType = "ESTABLISHMENT", FileName = "a.pdf", ObjectKey = "k", ContentType = "application/pdf", ChecksumSha256 = "x", UploadedAt = TestData.Now.AddDays(-35) });
        RequireEstablishment();

        var result = await Enforce();

        Assert.Equal((0, 0), (result.Requested, result.Suspended));
        Assert.Empty(_store.Rows<CompanyVerificationCase>());
    }

    [Fact, UnitCase("FN-022-02", "UTCID06", "B", Pre = "Reverification already waiting with the required type", Input = "Enforcement pass",
        Return = "No second request", Exception = "None")]
    public async Task AnOpenReverificationIsNotDuplicated()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();
        OpenCase(TestData.AccountId, TestData.Now.AddDays(3));

        var result = await Enforce();

        Assert.Equal(0, result.Requested);
        Assert.Single(_store.Rows<CompanyVerificationCase>());
    }

    [Fact, UnitCase("FN-022-02", "UTCID07", "N", Pre = "Platform request past its deadline", Input = "Two enforcement passes",
        Return = "Company SUSPENDED once with the overdue reason; one status notice", Exception = "None")]
    public async Task OverduePlatformRequestSuspendsTheCompanyOnce()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();
        var item = OpenCase(Guid.Empty, TestData.Now.AddMinutes(-1));

        var first = await Enforce();
        var second = await Enforce();

        var company = Assert.Single(_store.Rows<Company>());
        Assert.Equal((1, 0), (first.Suspended, second.Suspended));
        Assert.Equal((CompanyStatus.SUSPENDED, EnforceRequiredDocumentsCommandHandler.SuspensionReason, (Guid?)null), (company.Status, company.StatusReason, company.StatusChangedByAccountId));
        Assert.True(item.SuspendedByCase);
        Assert.Equal(MembershipNotifications.CompanyStatusChanged, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
    }

    [Fact, UnitCase("FN-022-02", "UTCID08", "B", Pre = "Overdue NOTICE reverification opened by the Super Admin", Input = "Enforcement pass",
        Return = "Company stays ACTIVE", Exception = "None")]
    public async Task OverdueNoticeOpenedByTheSuperAdminDoesNotSuspend()
    {
        TestData.ApprovedBusiness(_store);
        OpenCase(TestData.AccountId, TestData.Now.AddMinutes(-1));

        var result = await Enforce();

        Assert.Equal(0, result.Suspended);
        Assert.Equal(CompanyStatus.ACTIVE, Assert.Single(_store.Rows<Company>()).Status);
    }

    [Fact, UnitCase("FN-022-02", "UTCID09", "N", Pre = "Waiting platform request; a second type becomes required", Input = "Two enforcement passes",
        Return = "Type added once, deadline pushed to 14 days, owner notified again", Exception = "None")]
    public async Task ANewlyRequiredTypeJoinsTheWaitingRequestAndAsksAgain()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();
        var license = TestData.DocumentType();
        license.DocumentTypeId = Guid.NewGuid();
        license.Code = "LICENSE";
        license.Name = "License";
        license.IsRequired = true;
        _store.Seed(license);
        var item = OpenCase(Guid.Empty, TestData.Now.AddDays(3));

        var first = await Enforce();
        var second = await Enforce();

        Assert.Equal((1, 0), (first.Requested, second.Requested));
        Assert.Single(_store.Rows<CompanyVerificationCase>());
        Assert.Equal(["ESTABLISHMENT", "LICENSE"], item.RequestedDocumentTypes);
        Assert.Equal(TestData.Now.AddDays(14), item.DueAt);
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
    }

    [Fact, UnitCase("FN-022-02", "UTCID10", "B", Pre = "Request SUBMITTED for review", Input = "Extend with a newly required type",
        Return = "Request unchanged", Exception = "None")]
    public void ARequestAlreadySentForReviewIsNotExtended()
    {
        var item = new CompanyVerificationCase { Status = VerificationCaseStatus.SUBMITTED, RequestedDocumentTypes = ["ESTABLISHMENT"], DueAt = TestData.Now.AddDays(3) };

        Assert.False(EnforceRequiredDocumentsCommandHandler.Extend(item, ["LICENSE"], TestData.Now));
        Assert.Equal(["ESTABLISHMENT"], item.RequestedDocumentTypes);
    }

    [Fact, UnitCase("FN-022-02", "UTCID11", "N", Pre = "Platform request for a type that is no longer required", Input = "Enforcement pass",
        Return = "Request CANCELLED with the withdrawal reason; owner notified", Exception = "None")]
    public async Task ATypeNoLongerRequiredClosesThePlatformRequest()
    {
        TestData.ApprovedBusiness(_store);
        var item = OpenCase(Guid.Empty, TestData.Now.AddDays(3));

        var result = await Enforce();

        Assert.Equal(1, result.Withdrawn);
        Assert.Equal((VerificationCaseStatus.CANCELLED, EnforceRequiredDocumentsCommandHandler.WithdrawReason), (item.Status, item.DecisionReason));
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
    }

    [Fact, UnitCase("FN-022-02", "UTCID12", "N", Pre = "Platform request for one required and one no longer required type", Input = "Enforcement pass",
        Return = "Only the required type stays; request still waiting", Exception = "None")]
    public async Task OnlyTheTypesNoLongerRequiredLeaveThePlatformRequest()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();
        var item = OpenCase(Guid.Empty, TestData.Now.AddDays(3));
        item.RequestedDocumentTypes = ["ESTABLISHMENT", "LICENSE"];

        var result = await Enforce();

        Assert.Equal(1, result.Withdrawn);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, item.Status);
        Assert.Equal(["ESTABLISHMENT"], item.RequestedDocumentTypes);
    }

    [Fact, UnitCase("FN-022-02", "UTCID13", "B", Pre = "Super Admin request for a type that is not required", Input = "Enforcement pass",
        Return = "Request and its types unchanged", Exception = "None")]
    public async Task ARequestOpenedByTheSuperAdminKeepsItsTypes()
    {
        TestData.ApprovedBusiness(_store);
        var item = OpenCase(TestData.AccountId, TestData.Now.AddDays(3));

        var result = await Enforce();

        Assert.Equal(0, result.Withdrawn);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, item.Status);
        Assert.Equal(["ESTABLISHMENT"], item.RequestedDocumentTypes);
    }
}
