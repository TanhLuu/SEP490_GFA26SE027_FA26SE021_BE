using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.RequestVerificationInfo;

public sealed class RequestVerificationInfoCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Request(CompanyVerificationCase row) =>
        new RequestVerificationInfoCommandHandler(_w.Actions(), _w.Store).Handle(new(row.CaseId, new() { Version = row.Version, Reason = "Please provide a newer certificate", DueDays = 7 }), default);

    [Fact]
    public async Task ReturnsReverificationAndRestartsDeadline()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);

        var result = await Request(row);

        Assert.Equal((VerificationCaseStatus.AWAITING_OWNER, TestData.Now.AddDays(7)), (result.Case.Status, result.Case.DueAt));
        Assert.Equal("Please provide a newer certificate", result.Case.DecisionReason);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(1, _w.Store.Saves);
    }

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

    [Fact]
    public async Task MissingCaseThrowsBusinessException()
    {
        await Assert.ThrowsAnyAsync<BusinessException>(() =>
            new RequestVerificationInfoCommandHandler(_w.Actions(), _w.Store).Handle(new(Guid.NewGuid(), new() { Version = 1, Reason = "Missing docs", DueDays = 7 }), default));
    }
}
