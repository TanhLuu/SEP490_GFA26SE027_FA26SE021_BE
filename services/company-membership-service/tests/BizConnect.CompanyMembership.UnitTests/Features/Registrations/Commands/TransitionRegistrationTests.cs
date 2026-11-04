using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Commands;

// FN-019-02 Submit, resubmit and track progress
// FN-019-03 Receive, request more information or approve (SA)
public sealed class TransitionRegistrationTests
{
    private readonly RegistrationWorld _w = new();
    private async Task<BusinessRegistrationDocument> Evidence(BusinessRegistration registration)
    {
        _w.Store.Seed(TestData.DocumentType());
        using var bytes=new MemoryStream(FakeDocuments.Png); var stored=await _w.Files.PutAsync("registration",registration.RegistrationId,bytes,"image/png",default);
        return _w.Store.Seed(new BusinessRegistrationDocument { DocumentId=Guid.NewGuid(),RegistrationId=registration.RegistrationId,DocumentType="ESTABLISHMENT",FileName="decision.png",ObjectKey=stored.ObjectKey,ChecksumSha256=stored.ChecksumSha256,ContentType=stored.ContentType,UploadedAt=TestData.Now });
    }

    private Task<RegistrationView> Execute(BusinessRegistration row, BusinessRegistrationStatus target = BusinessRegistrationStatus.SUBMITTED, bool admin = false, bool resubmit = false) =>
        new TransitionRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files, _w.Store).Handle(new(row.RegistrationId, target, new() { Version = row.Version, Reason = "Please supplement the certificate" }, admin, resubmit), default);

    [Fact, UnitCase("FN-019-02", "UTCID02", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN019_02_UTCID02_ApplicantSubmitsCompleteDraft()
    {
        var row = _w.Seed();

        await Evidence(row);
        var result = await Execute(row);

        Assert.Equal(BusinessRegistrationStatus.SUBMITTED, result.Registration.Status);
        Assert.Equal(TestData.Now, result.Registration.SubmittedAt);
        Assert.Single(_w.Store.Rows<BusinessRegistrationHistory>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-019-03", "UTCID01", "N", Pre = "Under-review dossier and valid evidence", Input = "Platform approval",
        Return = "Company active and authoritative owner event committed", Exception = "None")]
    public async Task FN019_03_UTCID01_ApprovalActivatesCompanyAndWritesOwnershipOutbox()
    {
        var row = _w.Seed(BusinessRegistrationStatus.UNDER_REVIEW);

        await Evidence(row);
        var result = await Execute(row, BusinessRegistrationStatus.APPROVED, admin: true);

        Assert.Equal((BusinessRegistrationStatus.APPROVED, CompanyStatus.ACTIVE), (result.Registration.Status, result.Company.Status));
        var message = Assert.Single(_w.Store.Rows<OutboxMessage>());

        Assert.Equal("BusinessRegistrationApproved", message.EventType);
        using var payload = JsonDocument.Parse(message.Payload);

        Assert.Equal(result.Company.Version, payload.RootElement.GetProperty("lifecycleVersion").GetInt64());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-019-02", "UTCID03", "A", Pre = "Mandatory certificate missing", Input = "Valid request",
        Return = "No submission", Exception = "BusinessException:400")]
    public async Task FN019_02_UTCID03_MissingRequiredDocumentBlocksSubmission()
    {
        var row = _w.Seed();
        var type = TestData.DocumentType();
        type.IsRequired = true;
        _w.Store.Seed(type);

        await Expect.Failure(() => Execute(row), "REGISTRATION_DOCUMENTS_REQUIRED");
        Assert.Equal(BusinessRegistrationStatus.DRAFT, _w.Store.Rows<BusinessRegistration>().Single().Status);
        Assert.Empty(_w.Store.Added);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-019-03", "UTCID02", "N", Pre = "Under-review dossier", Input = "Request supplementation with reason",
        Return = "Reason and decision history stored", Exception = "None")]
    public async Task FN019_03_UTCID02_AdministrativeReturnRecordsReasonAndHistory()
    {
        var row = _w.Seed(BusinessRegistrationStatus.UNDER_REVIEW);

        var result = await Execute(row, BusinessRegistrationStatus.NEED_MORE_INFO, admin: true);

        Assert.Equal("Please supplement the certificate", result.Registration.DecisionReason);
        Assert.Equal(BusinessRegistrationStatus.NEED_MORE_INFO, Assert.Single(_w.Store.Rows<BusinessRegistrationHistory>()).ToStatus);
        Assert.Equal(1, _w.Store.Saves);
    }

    private Task<RegistrationView> Decide(BusinessRegistration row, BusinessRegistrationStatus target, string? reason, long? version = null) =>
        new TransitionRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files, _w.Store).Handle(new(row.RegistrationId, target, new() { Version = version ?? row.Version, Reason = reason }, true, false), default);

    [Fact, UnitCase("FN-019-03", "UTCID03", "A", Pre = "Under-review dossier", Input = "Request supplementation with blank reason",
        Return = "Dossier unchanged; nothing saved", Exception = "BusinessException:400 REASON_REQUIRED")]
    public async Task FN019_03_UTCID03_ReturnWithoutReasonIsRejected()
    {
        var row = _w.Seed(BusinessRegistrationStatus.UNDER_REVIEW);

        await Expect.Failure(() => Decide(row, BusinessRegistrationStatus.NEED_MORE_INFO, "   "), "REASON_REQUIRED", 400);
        Assert.Equal(BusinessRegistrationStatus.UNDER_REVIEW, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-019-03", "UTCID04", "A", Pre = "Caller is not a Super Admin", Input = "Platform approval",
        Return = "Dossier unchanged", Exception = "BusinessException:403 SUPER_ADMIN_REQUIRED")]
    public async Task FN019_03_UTCID04_OnlySuperAdminDecides()
    {
        var row = _w.Seed(BusinessRegistrationStatus.UNDER_REVIEW);
        _w.Actor.SuperAdmin = false;

        await Expect.Failure(() => Decide(row, BusinessRegistrationStatus.APPROVED, null), "SUPER_ADMIN_REQUIRED", 403);
        Assert.Equal(BusinessRegistrationStatus.UNDER_REVIEW, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-019-03", "UTCID05", "A", Pre = "Under-review dossier at version 2", Input = "Approval with version 1 (stale)",
        Return = "Dossier unchanged", Exception = "BusinessException:409 CONCURRENCY_CONFLICT")]
    public async Task FN019_03_UTCID05_StaleDecisionIsRejected()
    {
        var row = _w.Seed(BusinessRegistrationStatus.UNDER_REVIEW);

        await Expect.Failure(() => Decide(row, BusinessRegistrationStatus.APPROVED, null, 1), "CONCURRENCY_CONFLICT", 409);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-019-03", "UTCID06", "A", Pre = "Dossier SUBMITTED (not yet received)", Input = "Platform approval",
        Return = "Company stays pending", Exception = "BusinessException:409 INVALID_REGISTRATION_TRANSITION")]
    public async Task FN019_03_UTCID06_ApprovalRequiresReviewFirst()
    {
        var row = _w.Seed(BusinessRegistrationStatus.SUBMITTED);

        await Expect.Failure(() => Decide(row, BusinessRegistrationStatus.APPROVED, null), "INVALID_REGISTRATION_TRANSITION", 409);
        Assert.Equal(CompanyStatus.PENDING_VERIFICATION, _w.Store.Rows<Company>().Single().Status);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-019-03", "UTCID07", "N", Pre = "Dossier SUBMITTED", Input = "Receive for review",
        Return = "UNDER_REVIEW, reviewer recorded, no decision or event", Exception = "None")]
    public async Task FN019_03_UTCID07_ReceivingRecordsReviewerWithoutDecision()
    {
        var row = _w.Seed(BusinessRegistrationStatus.SUBMITTED);

        var result = await Decide(row, BusinessRegistrationStatus.UNDER_REVIEW, null);

        Assert.Equal(BusinessRegistrationStatus.UNDER_REVIEW, result.Registration.Status);
        Assert.Equal(TestData.AccountId, result.Registration.ReviewedByAccountId);
        Assert.Null(result.Registration.ReviewedAt);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(1, _w.Store.Saves);
    }
}
