using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries.GetTenantApplication;

public sealed class GetTenantApplicationQueryHandlerTests
{
    private readonly MembershipApplicationWorld _w = new();

    [Fact]
    public async Task AssociationCannotSeeDossierBeforeSubmission()
    {
        var row = _w.Seed(MembershipApplicationStatus.DRAFT);

        var result = await new GetTenantApplicationQueryHandler(_w.Actions()).Handle(new(TestData.TenantId, row.ApplicationId), default);

        Assert.Equal(row.ApplicationId, result.Application.ApplicationId);
        Assert.Null(result.ApprovedBusinessRegistration);
        Assert.Equal(0, _w.Store.Saves);
    }
}
