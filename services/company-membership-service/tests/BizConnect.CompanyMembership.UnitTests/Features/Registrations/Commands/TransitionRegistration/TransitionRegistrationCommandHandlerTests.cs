using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Commands.TransitionRegistration;

/// <summary>
/// Only the applicant submits or resubmits a registration and only a Super Admin returns or approves it. Approval activates the company and emits the ownership outbox event once.
/// </summary>
[Trait("Scope", "Core")]
public sealed class TransitionRegistrationCommandHandlerTests
{
    private readonly RegistrationWorld _w = new();
    private async Task<BusinessRegistrationDocument> Evidence(BusinessRegistration registration)
    {
        _w.Store.Seed(TestData.DocumentType());
        using var bytes = new MemoryStream(FakeDocuments.Png); var stored = await _w.Files.PutAsync("registration", registration.RegistrationId, bytes, "image/png", default);
        return _w.Store.Seed(new BusinessRegistrationDocument
        {
            DocumentId = Guid.NewGuid(),
            RegistrationId = registration.RegistrationId,
            DocumentType = "ESTABLISHMENT",
            FileName = "decision.png",
            ObjectKey = stored.ObjectKey,
            ChecksumSha256 = stored.ChecksumSha256,
            ContentType = stored.ContentType,
            UploadedAt = TestData.Now
        });
    }

    private Task<RegistrationView> Execute(BusinessRegistration row, BusinessRegistrationStatus target = BusinessRegistrationStatus.SUBMITTED, bool admin = false, bool resubmit = false) =>
        new TransitionRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files, _w.Store, new FakeRegistrations(_w.Store)).Handle(new(row.RegistrationId, target, new() { Version = row.Version, Reason = "Please supplement the certificate" }, admin, resubmit), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ApplicantSubmitsCompleteDraft()
    {
        var row = _w.Seed();

        await Evidence(row);
        var result = await Execute(row);

        Assert.Equal(BusinessRegistrationStatus.SUBMITTED, result.Registration.Status);
        Assert.Equal(TestData.Now, result.Registration.SubmittedAt);
        Assert.Single(_w.Store.Rows<BusinessRegistrationHistory>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ApprovalActivatesCompanyAndWritesOwnershipOutbox()
    {
        var row = _w.Seed(BusinessRegistrationStatus.SUBMITTED);

        await Evidence(row);
        var result = await Execute(row, BusinessRegistrationStatus.APPROVED, admin: true);

        Assert.Equal((BusinessRegistrationStatus.APPROVED, CompanyStatus.ACTIVE), (result.Registration.Status, result.Company.Status));
        // The approval also queues the applicant's result notice.
        var message = Assert.Single(_w.Store.Rows<OutboxMessage>(), x => x.EventType == "BusinessRegistrationApproved");

        using var payload = JsonDocument.Parse(message.Payload);

        Assert.Equal(result.Company.Version, payload.RootElement.GetProperty("lifecycleVersion").GetInt64());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task MissingRequiredDocumentBlocksSubmission()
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

    private Task<RegistrationView> Decide(BusinessRegistration row, BusinessRegistrationStatus target, string? reason, long? version = null) =>
        new TransitionRegistrationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Files, _w.Store, new FakeRegistrations(_w.Store)).Handle(new(row.RegistrationId, target, new() { Version = version ?? row.Version, Reason = reason }, true, false), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task ReturnWithoutReasonIsRejected()
    {
        var row = _w.Seed(BusinessRegistrationStatus.SUBMITTED);

        await Expect.Failure(() => Decide(row, BusinessRegistrationStatus.NEED_MORE_INFO, "   "), "REASON_REQUIRED", 400);
        Assert.Equal(BusinessRegistrationStatus.SUBMITTED, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ResubmissionRequiresNewSupplement()
    {
        var row = _w.Seed(BusinessRegistrationStatus.NEED_MORE_INFO);
        _w.Store.Seed(new BusinessRegistrationHistory
        {
            HistoryId = Guid.NewGuid(),
            RegistrationId = row.RegistrationId,
            ToStatus = BusinessRegistrationStatus.NEED_MORE_INFO,
            ChangedAt = TestData.Now.AddDays(-1)
        });

        await Expect.Failure(() => Execute(row, BusinessRegistrationStatus.SUBMITTED, admin: false, resubmit: true), "REGISTRATION_SUPPLEMENT_REQUIRED", 400);
        Assert.Equal(BusinessRegistrationStatus.NEED_MORE_INFO, _w.Store.Rows<BusinessRegistration>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }
}
