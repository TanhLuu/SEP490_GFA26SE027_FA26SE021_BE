using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.EnforceAssociationDocuments;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.EnforceAssociationDocuments;

/// <summary>
/// Require missing evidence within fourteen days. Distinguish reminders from enforceable requests and
/// preserve pending reviews.
/// </summary>
[Trait("Scope", "Core")]
public sealed class EnforceAssociationDocumentsCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();
    private readonly FakeRequirements _requirements = new();

    private sealed class FakeRequirements : IAssociationDocumentRequirements
    {
        public List<AssociationDocumentType> Types { get; } = [new("ESTABLISHMENT", "Establishment decision", null, true)];
        public bool Unavailable { get; set; }
        public Task<IReadOnlyList<AssociationDocumentType>> ListAsync(Guid tenantId, CancellationToken ct) =>
            Unavailable ? throw new ServiceUnavailableException("The document catalog is unavailable.") : Task.FromResult<IReadOnlyList<AssociationDocumentType>>(Types);
    }

    private Task<AssociationDocumentEnforcement> Enforce() =>
        new EnforceAssociationDocumentsCommandHandler(_w.Store, _w.Store, _w.Store, _requirements, _w.Clock).Handle(new(_w.Store.Tenant.TenantId), default);

    private LegalCase OverdueRequest(AssociationVerificationSeverity severity)
    {
        var row = _w.Store.Seed(AssociationVerificationStatus.DRAFT, AssociationVerificationKind.REVERIFICATION);
        row.DueAt = TestData.Now.AddMinutes(-1);
        row.Severity = severity;
        return row;
    }

    [Fact]
    public async Task AssociationWithoutApprovedDocumentsGetsARequestWithFourteenDays()
    {
        var result = await Enforce();

        var item = Assert.Single(_w.Store.Cases);
        Assert.Equal(AssociationDocumentEnforcement.Requested, result);
        Assert.Equal((AssociationVerificationKind.REVERIFICATION, AssociationVerificationStatus.DRAFT, AssociationVerificationSeverity.SUSPEND), (item.Kind, item.Status, item.Severity));
        Assert.Equal(["ESTABLISHMENT"], item.RequestedDocumentTypes);
        Assert.Equal(TestData.Now.AddDays(14), item.DueAt);
        Assert.Equal(AssociationVerificationRules.NoticeEvent, Assert.Single(_w.Store.Outbox).EventType);
        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
    }

    [Fact]
    public async Task AssociationHoldingTheTypeInAnApprovedDossierIsLeftAlone()
    {
        var approved = _w.Store.Seed(AssociationVerificationStatus.APPROVED);
        await _w.Store.SeedDocument(approved, _w.Files, TestData.Now.AddDays(-3));

        var result = await Enforce();

        Assert.Equal(AssociationDocumentEnforcement.None, result);
        Assert.Single(_w.Store.Cases);
        Assert.Empty(_w.Store.Outbox);
    }

    [Fact]
    public async Task OverdueRequestThatMaySuspendSuspendsTheAssociationOnce()
    {
        var row = OverdueRequest(AssociationVerificationSeverity.SUSPEND);

        var first = await Enforce();
        var second = await Enforce();

        Assert.Equal((AssociationDocumentEnforcement.Suspended, AssociationDocumentEnforcement.None), (first, second));
        Assert.Equal(TenantStatus.SUSPENDED, _w.Store.Tenant.Status);
        Assert.True(row.SuspendedByCase);
        Assert.Equal("platform.tenant.status_changed.v1", Assert.Single(_w.Store.Outbox).EventType);
    }

    [Fact]
    public async Task WaitingReminderForARequiredTypeBecomesEnforcedWithoutAnImmediateSuspension()
    {
        var row = OverdueRequest(AssociationVerificationSeverity.NOTICE);

        var result = await Enforce();

        Assert.Equal(AssociationDocumentEnforcement.Requested, result);
        Assert.Equal((AssociationVerificationSeverity.SUSPEND, TestData.Now.AddDays(14)), (row.Severity, row.DueAt!.Value));
        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
    }

    [Fact]
    public async Task TypeNoLongerOfferedLeavesARequestTheSuperAdminOpened()
    {
        var row = OverdueRequest(AssociationVerificationSeverity.SUSPEND);
        row.Reason = "Nộp lại điều lệ";
        row.RequestedDocumentTypes = ["CHARTER"];

        var result = await Enforce();

        Assert.Equal(AssociationDocumentEnforcement.Withdrawn, result);
        Assert.Equal(AssociationVerificationStatus.CANCELLED, row.Status);
        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
    }

    [Fact]
    public async Task OverdueNoticeDoesNotSuspend()
    {
        _requirements.Types[0] = new("ESTABLISHMENT", "Establishment decision", null, false);
        OverdueRequest(AssociationVerificationSeverity.NOTICE);

        var result = await Enforce();

        Assert.Equal(AssociationDocumentEnforcement.None, result);
        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
    }

    [Fact]
    public async Task UnreadableCatalogAsksForNothing()
    {
        _requirements.Unavailable = true;

        await Assert.ThrowsAsync<ServiceUnavailableException>(Enforce);
        Assert.Empty(_w.Store.Cases);
        Assert.Empty(_w.Store.Outbox);
    }

    [Fact]
    public async Task ANewlyRequiredTypeJoinsTheWaitingRequestAndAsksAgain()
    {
        _requirements.Types.Add(new("LICENSE", "License", null, true));
        var row = _w.Store.Seed(AssociationVerificationStatus.DRAFT, AssociationVerificationKind.REVERIFICATION);
        row.DueAt = TestData.Now.AddDays(3);
        row.Severity = AssociationVerificationSeverity.SUSPEND;

        var first = await Enforce();
        var second = await Enforce();

        Assert.Equal((AssociationDocumentEnforcement.Requested, AssociationDocumentEnforcement.None), (first, second));
        Assert.Single(_w.Store.Cases);
        Assert.Equal(["ESTABLISHMENT", "LICENSE"], row.RequestedDocumentTypes);
        Assert.Equal(TestData.Now.AddDays(14), row.DueAt);
        Assert.Equal(AssociationVerificationRules.NoticeEvent, Assert.Single(_w.Store.Outbox).EventType);
    }

    [Fact]
    public async Task ARequestAlreadySentForReviewIsNotExtended()
    {
        _requirements.Types.Add(new("LICENSE", "License", null, true));
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);
        row.DueAt = TestData.Now.AddDays(3);
        row.Severity = AssociationVerificationSeverity.SUSPEND;

        var result = await Enforce();

        Assert.Equal(AssociationDocumentEnforcement.None, result);
        Assert.Equal(["ESTABLISHMENT"], row.RequestedDocumentTypes);
        Assert.Empty(_w.Store.Outbox);
    }

    private LegalCase PlatformRequest(params string[] types)
    {
        var row = _w.Store.Seed(AssociationVerificationStatus.DRAFT, AssociationVerificationKind.REVERIFICATION);
        row.DueAt = TestData.Now.AddDays(3);
        row.Severity = AssociationVerificationSeverity.SUSPEND;
        row.Reason = EnforceAssociationDocumentsCommandHandler.RequestReason;
        row.RequestedDocumentTypes = types;
        return row;
    }

    [Fact]
    public async Task ATypeNoLongerRequiredClosesThePlatformRequestAndLiftsItsSuspension()
    {
        _requirements.Types.Clear();
        var row = PlatformRequest("ESTABLISHMENT");
        row.SuspendedByCase = true;
        _w.Store.Tenant.SuspendAutomatically(EnforceAssociationDocumentsCommandHandler.SuspensionReason, TestData.Now);

        var result = await Enforce();

        Assert.Equal(AssociationDocumentEnforcement.Withdrawn, result);
        Assert.Equal((AssociationVerificationStatus.CANCELLED, false), (row.Status, row.SuspendedByCase));
        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
        Assert.Equal(2, _w.Store.Outbox.Count);
    }

}
