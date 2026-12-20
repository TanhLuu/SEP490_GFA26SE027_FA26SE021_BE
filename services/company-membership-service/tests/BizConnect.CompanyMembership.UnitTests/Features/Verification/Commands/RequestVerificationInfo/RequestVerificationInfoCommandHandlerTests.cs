using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.RequestVerificationInfo;

/// <summary>
/// A submitted case can be returned for information by a Super Admin with a reason. Returned requests get a fresh fourteen-day deadline and mandatory types stay enforced.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RequestVerificationInfoCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Request(CompanyVerificationCase row) =>
        new RequestVerificationInfoCommandHandler(_w.Actions(), _w.Store).Handle(new(row.CaseId, new() { Version = row.Version, Reason = "Please provide a newer certificate" }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ReturnedReverificationGetsFourteenDays()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);

        var result = await Request(row);

        Assert.Equal((VerificationCaseStatus.AWAITING_OWNER, TestData.Now.AddDays(14)), (result.Case.Status, result.Case.DueAt));
        Assert.Equal("Please provide a newer certificate", result.Case.DecisionReason);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonAdminCannotReturnDossier()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);
        _w.Actor.SuperAdmin = false;

        var error = await Assert.ThrowsAsync<BusinessException>(() => Request(row));

        Assert.Equal(403, error.Status);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RequestingAMandatoryTypeKeepsItEnforced()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        _w.Store.Rows<RegistrationDocumentType>().Single().IsRequired = true;

        var result = await new RequestVerificationInfoCommandHandler(_w.Actions(), _w.Store).Handle(new(row.CaseId,
            new() { Version = row.Version, Reason = "Please provide a newer certificate", DocumentTypes = ["ESTABLISHMENT"] }), default);

        Assert.Equal((VerificationSeverity.SUSPEND, TestData.Now.AddDays(14)), (result.Case.Severity, result.Case.DueAt));
        Assert.Equal(["ESTABLISHMENT"], _w.Store.Rows<CompanyVerificationCase>().Single().RequestedDocumentTypes);
    }
}
