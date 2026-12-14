using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.EnforceRequiredDocuments;

public sealed class EnforceRequiredDocumentsCommandHandlerTests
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

    private CompanyVerificationCase OpenCase(Guid openedBy, DateTimeOffset due, VerificationSeverity severity = VerificationSeverity.NOTICE) => _store.Seed(new CompanyVerificationCase
    {
        CaseId = Guid.NewGuid(), CompanyId = TestData.CompanyId, Kind = VerificationCaseKind.REVERIFICATION, Status = VerificationCaseStatus.AWAITING_OWNER,
        Severity = severity, Reason = "Missing", RequestedDocumentTypes = ["ESTABLISHMENT"], DueAt = due, OpenedByAccountId = openedBy,
        CreatedAt = due.AddDays(-14), UpdatedAt = due.AddDays(-14)
    });

    [Fact]
    public async Task CompanyMissingARequiredTypeGetsARequestWithFourteenDays()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();

        var result = await Enforce();

        var item = Assert.Single(_store.Rows<CompanyVerificationCase>());
        Assert.Equal((1, 0), (result.Requested, result.Suspended));
        Assert.Equal((VerificationCaseKind.REVERIFICATION, VerificationCaseStatus.AWAITING_OWNER, Guid.Empty), (item.Kind, item.Status, item.OpenedByAccountId));
        Assert.Equal(["ESTABLISHMENT"], item.RequestedDocumentTypes);
        Assert.Equal(VerificationSeverity.SUSPEND, item.Severity);
        Assert.Equal(TestData.Now.AddDays(14), item.DueAt);
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(CompanyStatus.ACTIVE, Assert.Single(_store.Rows<Company>()).Status);
    }

    [Fact]
    public async Task CompanyHoldingTheTypeInItsApprovedRegistrationIsLeftAlone()
    {
        var registration = TestData.ApprovedBusiness(_store);
        _store.Seed(new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = registration.RegistrationId, DocumentType = "ESTABLISHMENT", FileName = "a.pdf", ObjectKey = "k", ContentType = "application/pdf", ChecksumSha256 = "x", UploadedAt = TestData.Now.AddDays(-35) });
        RequireEstablishment();

        var result = await Enforce();

        Assert.Equal((0, 0), (result.Requested, result.Suspended));
        Assert.Empty(_store.Rows<CompanyVerificationCase>());
    }

    [Fact]
    public async Task AnOpenReverificationIsNotDuplicated()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();
        OpenCase(TestData.AccountId, TestData.Now.AddDays(3));

        var result = await Enforce();

        Assert.Equal(0, result.Requested);
        Assert.Single(_store.Rows<CompanyVerificationCase>());
    }

    [Fact]
    public async Task OverduePlatformRequestSuspendsTheCompanyOnce()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();
        var item = OpenCase(Guid.Empty, TestData.Now.AddMinutes(-1), VerificationSeverity.SUSPEND);

        var first = await Enforce();
        var second = await Enforce();

        var company = Assert.Single(_store.Rows<Company>());
        Assert.Equal((1, 0), (first.Suspended, second.Suspended));
        Assert.Equal((CompanyStatus.SUSPENDED, EnforceRequiredDocumentsCommandHandler.SuspensionReason, (Guid?)null), (company.Status, company.StatusReason, company.StatusChangedByAccountId));
        Assert.True(item.SuspendedByCase);
        Assert.Equal(MembershipNotifications.CompanyStatusChanged, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
    }

    [Fact]
    public async Task OverdueEnforcedRequestOpenedByTheSuperAdminSuspends()
    {
        TestData.ApprovedBusiness(_store);
        var item = OpenCase(TestData.AccountId, TestData.Now.AddMinutes(-1), VerificationSeverity.SUSPEND);

        Assert.Equal(1, (await Enforce()).Suspended);
        Assert.Equal((CompanyStatus.SUSPENDED, true), (Assert.Single(_store.Rows<Company>()).Status, item.SuspendedByCase));
    }

    [Fact]
    public async Task WaitingReminderForAMandatoryTypeBecomesEnforcedWithoutAnImmediateSuspension()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();
        var item = OpenCase(TestData.AccountId, TestData.Now.AddMinutes(-1));

        var result = await Enforce();

        Assert.Equal((VerificationSeverity.SUSPEND, TestData.Now.AddDays(14), 0), (item.Severity, item.DueAt, result.Suspended));
        Assert.Equal(CompanyStatus.ACTIVE, Assert.Single(_store.Rows<Company>()).Status);
    }

    [Fact]
    public async Task OverdueNoticeOpenedByTheSuperAdminDoesNotSuspend()
    {
        TestData.ApprovedBusiness(_store);
        OpenCase(TestData.AccountId, TestData.Now.AddMinutes(-1));

        var result = await Enforce();

        Assert.Equal(0, result.Suspended);
        Assert.Equal(CompanyStatus.ACTIVE, Assert.Single(_store.Rows<Company>()).Status);
    }

    [Fact]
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

    [Fact]
    public void ARequestAlreadySentForReviewIsNotExtended()
    {
        var item = new CompanyVerificationCase { Status = VerificationCaseStatus.SUBMITTED, RequestedDocumentTypes = ["ESTABLISHMENT"], DueAt = TestData.Now.AddDays(3) };

        Assert.False(EnforceRequiredDocumentsCommandHandler.Extend(item, ["LICENSE"], TestData.Now));
        Assert.Equal(["ESTABLISHMENT"], item.RequestedDocumentTypes);
    }

    [Fact]
    public async Task ATypeNoLongerRequiredClosesThePlatformRequest()
    {
        TestData.ApprovedBusiness(_store);
        var item = OpenCase(Guid.Empty, TestData.Now.AddDays(3));

        var result = await Enforce();

        Assert.Equal(1, result.Withdrawn);
        Assert.Equal((VerificationCaseStatus.CANCELLED, EnforceRequiredDocumentsCommandHandler.WithdrawReason), (item.Status, item.DecisionReason));
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
    }

    [Fact]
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

}
