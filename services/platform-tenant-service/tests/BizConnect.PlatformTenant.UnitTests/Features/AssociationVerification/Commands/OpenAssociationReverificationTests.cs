using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.OpenAssociationReverification;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-014-05 Request reverification of the legal dossier
public sealed class OpenAssociationReverificationTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Open(int days = 14) =>
        new OpenAssociationReverificationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, new() { DocumentTypes = ["ESTABLISHMENT"], Reason = "Please renew legal evidence", DueDays = days }), default);

    [Fact, UnitCase("FN-014-05", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN014_05_UTCID03_CreatesDeadlineAndNotifiesAssociation()
    {
        _w.Actor.IsSuperAdmin = true;

        var result = await Open();

        Assert.Equal((AssociationVerificationKind.REVERIFICATION, TestData.Now.AddDays(14)), (result.Current!.Verification.Kind, result.Current.Verification.DueAt));
        Assert.Single(_w.Store.History);
        Assert.Single(_w.Store.Outbox);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-05", "UTCID04", "A", Pre = "An open dossier exists", Input = "Valid request",
        Return = "No second dossier", Exception = "ConflictException")]
    public async Task FN014_05_UTCID04_DoesNotOpenSecondDossier()
    {
        _w.Actor.IsSuperAdmin = true;
        _w.Store.Seed();

        await Assert.ThrowsAsync<ConflictException>(() => Open());
        Assert.Single(_w.Store.Cases);
        Assert.Empty(_w.Store.Outbox);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-05", "UTCID05", "B", Pre = "Valid stored state", Input = "DueDays=91",
        Return = "No dossier created", Exception = "ApplicationValidationException")]
    public async Task FN014_05_UTCID05_RejectsDeadlineBeyondNinetyDays()
    {
        _w.Actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Open(91));
        Assert.Empty(_w.Store.Cases);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-05", "UTCID08", "B", Pre = "Valid stored state", Input = "DueDays=90 (the maximum)", Return = "Dossier due in 90 days", Exception = "None")]
    public async Task FN014_05_UTCID08_NinetyDayDeadlineIsAllowed()
    {
        _w.Actor.IsSuperAdmin = true;

        Assert.Equal(TestData.Now.AddDays(90), (await Open(90)).Current!.Verification.DueAt);
    }

    [Fact, UnitCase("FN-014-05", "UTCID09", "A", Pre = "Valid stored state", Input = "Same document type listed twice", Return = "No dossier created",
        Exception = "ApplicationValidationException LEGAL_DOCUMENT_TYPES_INVALID")]
    public async Task FN014_05_UTCID09_DuplicateDocumentTypesAreRejected()
    {
        _w.Actor.IsSuperAdmin = true;

        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() =>
            new OpenAssociationReverificationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog)
                .Handle(new(TestData.TenantId, new() { DocumentTypes = ["ESTABLISHMENT", "ESTABLISHMENT"], Reason = "Please renew legal evidence", DueDays = 14 }), default));

        Assert.Equal("LEGAL_DOCUMENT_TYPES_INVALID", error.Code);
        Assert.Empty(_w.Store.Cases);
    }
}
