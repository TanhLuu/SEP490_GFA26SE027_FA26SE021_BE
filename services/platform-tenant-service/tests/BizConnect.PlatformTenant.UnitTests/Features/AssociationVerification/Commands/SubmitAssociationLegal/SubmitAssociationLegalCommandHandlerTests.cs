using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SubmitAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.SubmitAssociationLegal;

/// <summary>
/// Validate tax identity and required evidence. A returned dossier may reuse accepted files but must
/// contain a change.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SubmitAssociationLegalCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Submit(LegalCase row, string? taxId = "0101248141") =>
        new SubmitAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, row.Version, taxId), default);

    [Fact]
    public async Task SubmitsCompleteChecklistAndNotifiesPlatform()
    {
        var row = _w.Store.Seed();

        await _w.Store.SeedDocument(row, _w.Files);
        var result = await Submit(row);

        Assert.Equal(AssociationVerificationStatus.SUBMITTED, result.Current!.Verification.Status);
        Assert.Equal(TestData.Now, result.Current.Verification.SubmittedAt);
        Assert.Single(_w.Store.History);
        Assert.Single(_w.Store.Outbox);
    }

    [Fact]
    public async Task FirstDossierDeclaresTheAssociationsTaxId()
    {
        var row = _w.Store.Seed();
        await _w.Store.SeedDocument(row, _w.Files);

        var result = await Submit(row, " 0101248141001 ");

        Assert.Equal("0101248141-001", _w.Store.Tenant.TaxId);
        Assert.Equal("0101248141-001", result.TaxId);
    }

    [Fact]
    public async Task FirstDossierNeedsATaxId()
    {
        var row = _w.Store.Seed();
        await _w.Store.SeedDocument(row, _w.Files);

        var failure = await Assert.ThrowsAsync<ApplicationValidationException>(() => Submit(row, null));

        Assert.Equal("TENANT_TAX_ID_REQUIRED", failure.Code);
        Assert.Equal(AssociationVerificationStatus.DRAFT, row.Status);
    }

    [Theory]
    [InlineData("0101248142", "TENANT_TAX_ID_INVALID")]
    [InlineData("0300588569", "TENANT_TAX_ID_IN_USE")]
    public async Task DeclaredTaxIdMustBeIssuableAndFree(string taxId, string code)
    {
        _w.Store.TakenTaxIds.Add("0300588569");
        var row = _w.Store.Seed();
        await _w.Store.SeedDocument(row, _w.Files);

        var failure = await Record.ExceptionAsync(() => Submit(row, taxId));

        Assert.Equal(code, failure switch { ApplicationValidationException v => v.Code, ConflictException c => c.Code, _ => null });
        Assert.Null(_w.Store.Tenant.TaxId);
        Assert.Equal(AssociationVerificationStatus.DRAFT, row.Status);
    }

    [Fact]
    public async Task AReverificationKeepsTheDeclaredTaxId()
    {
        _w.Store.Tenant.TaxId = "0101248141";
        var row = _w.Store.Seed(kind: AssociationVerificationKind.REVERIFICATION);
        await _w.Store.SeedDocument(row, _w.Files);

        var failure = await Assert.ThrowsAsync<ConflictException>(() => Submit(row, "0300588569"));

        Assert.Equal("TENANT_TAX_ID_LOCKED", failure.Code);
        Assert.Equal("0101248141", _w.Store.Tenant.TaxId);
        Assert.Equal(AssociationVerificationStatus.SUBMITTED, (await Submit(row, null)).Current!.Verification.Status);
    }

    [Fact]
    public async Task MissingRequiredTypePreventsSubmission()
    {
        var row = _w.Store.Seed();

        var file = await _w.Store.SeedDocument(row, _w.Files);
        file.DocumentTypeCode = "OPTIONAL";

        await Assert.ThrowsAsync<ConflictException>(() => Submit(row));
        Assert.Equal(AssociationVerificationStatus.DRAFT, _w.Store.Cases.Single().Status);
        Assert.Empty(_w.Store.Outbox);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task EmptyDossierCannotBeSubmitted()
    {
        var row = _w.Store.Seed();

        var error = await Assert.ThrowsAsync<ConflictException>(() => Submit(row));

        Assert.Equal("LEGAL_DOCUMENTS_REQUIRED", error.Code);
        Assert.Equal(AssociationVerificationStatus.DRAFT, Assert.Single(_w.Store.Cases).Status);
        Assert.Empty(_w.Store.Outbox);
    }

    private LegalCase Returned(params string[] requested)
    {
        _w.Store.Tenant.TaxId = "0101248141";
        var row = _w.Store.Seed(AssociationVerificationStatus.NEED_MORE_INFO, AssociationVerificationKind.REVERIFICATION);
        row.RequestedDocumentTypes = requested;
        row.SubmittedAt = TestData.Now.AddDays(-1);
        _w.Store.History.Add(new() { HistoryId = Guid.NewGuid(), VerificationId = row.VerificationId, FromStatus = AssociationVerificationStatus.SUBMITTED, ToStatus = AssociationVerificationStatus.NEED_MORE_INFO, Reason = "Giấy chứng nhận bị mờ", ChangedByAccountId = TestData.AccountId, ChangedAt = TestData.Now.AddHours(-12) });
        return row;
    }

    [Fact]
    public async Task AReturnedDossierKeepsAFileThatWasRightAndReplacesTheOther()
    {
        var row = Returned("ESTABLISHMENT", "CERTIFICATE");
        await _w.Store.SeedDocument(row, _w.Files, TestData.Now.AddDays(-1));
        var blurred = await _w.Store.SeedDocument(row, _w.Files, TestData.Now.AddDays(-1));
        blurred.DocumentTypeCode = "CERTIFICATE";
        blurred.RemovedAt = TestData.Now.AddHours(-1);
        (await _w.Store.SeedDocument(row, _w.Files, TestData.Now.AddHours(-1))).DocumentTypeCode = "CERTIFICATE";

        var result = await Submit(row, null);

        Assert.Equal(AssociationVerificationStatus.SUBMITTED, result.Current!.Verification.Status);
    }

    [Fact]
    public async Task AReturnedDossierSentBackUnchangedIsRefused()
    {
        var row = Returned("ESTABLISHMENT");
        await _w.Store.SeedDocument(row, _w.Files, TestData.Now.AddDays(-1));

        var failure = await Assert.ThrowsAsync<ConflictException>(() => Submit(row, null));

        Assert.Equal(("LEGAL_SUPPLEMENT_REQUIRED", AssociationVerificationStatus.NEED_MORE_INFO), (failure.Code, _w.Store.Cases.Single().Status));
    }

    [Fact]
    public async Task ARemovedFileNoLongerCoversItsRequestedType()
    {
        _w.Store.Tenant.TaxId = "0101248141";
        var row = _w.Store.Seed(AssociationVerificationStatus.NEED_MORE_INFO, AssociationVerificationKind.REVERIFICATION);
        var document = await _w.Store.SeedDocument(row, _w.Files, TestData.Now.AddMinutes(1));
        document.RemovedAt = TestData.Now.AddMinutes(2);

        await Assert.ThrowsAsync<ConflictException>(() => Submit(row, null));
        Assert.Equal(AssociationVerificationStatus.NEED_MORE_INFO, row.Status);
    }

    [Fact]
    public async Task ResubmissionIncludesEvidenceWhenUploadAndSubmitUseTheSameClockReading()
    {
        _w.Store.Tenant.TaxId = "0101248141";
        var row = _w.Store.Seed(AssociationVerificationStatus.NEED_MORE_INFO, AssociationVerificationKind.REVERIFICATION);
        row.SubmittedAt = TestData.Now;
        var document = await _w.Store.SeedDocument(row, _w.Files, TestData.Now.AddTicks(10));

        var result = await Submit(row, null);

        Assert.Equal(document.UploadedAt, result.Current!.Verification.SubmittedAt);
        Assert.True(result.Current.Documents.Single().Submitted);
    }
}
