using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.EnforceRequiredDocuments;

/// <summary>
/// Every active verified company must hold each currently required document type. Missing companies get a fourteen-day request, overdue requests suspend the company once and withdrawn requirements close or restore the request.
/// </summary>
[Trait("Scope", "Core")]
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
        CaseId = Guid.NewGuid(),
        CompanyId = TestData.CompanyId,
        Kind = VerificationCaseKind.REVERIFICATION,
        Status = VerificationCaseStatus.AWAITING_OWNER,
        Severity = severity,
        Reason = "Missing",
        RequestedDocumentTypes = ["ESTABLISHMENT"],
        DueAt = due,
        OpenedByAccountId = openedBy,
        CreatedAt = due.AddDays(-14),
        UpdatedAt = due.AddDays(-14)
    });

    [Trait("Type", "N")]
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

    [Trait("Type", "N")]
    [Fact]
    public async Task AnOpenReverificationIsNotDuplicated()
    {
        TestData.ApprovedBusiness(_store);
        RequireEstablishment();
        OpenCase(TestData.AccountId, TestData.Now.AddDays(3), VerificationSeverity.SUSPEND);

        var result = await Enforce();

        Assert.Equal(0, result.Requested);
        Assert.Single(_store.Rows<CompanyVerificationCase>());
    }

    [Trait("Type", "N")]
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

    [Trait("Type", "N")]
    [Fact]
    public async Task OverdueNoticeClosesWithoutSuspending()
    {
        TestData.ApprovedBusiness(_store);
        var item = OpenCase(TestData.AccountId, TestData.Now.AddMinutes(-1));

        var result = await Enforce();

        Assert.Equal(0, result.Suspended);
        Assert.Equal((VerificationCaseStatus.CANCELLED, EnforceRequiredDocumentsCommandHandler.ExpiredReason), (item.Status, item.DecisionReason));
        Assert.Equal(CompanyStatus.ACTIVE, Assert.Single(_store.Rows<Company>()).Status);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ATypeNoLongerRequiredClosesThePlatformRequest()
    {
        TestData.ApprovedBusiness(_store);
        var item = OpenCase(Guid.Empty, TestData.Now.AddDays(3), VerificationSeverity.SUSPEND);

        var result = await Enforce();

        Assert.Equal(1, result.Withdrawn);
        Assert.Equal((VerificationCaseStatus.CANCELLED, EnforceRequiredDocumentsCommandHandler.WithdrawReason), (item.Status, item.DecisionReason));
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
    }
}
