using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListProfileChanges;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries.ListProfileChanges;

public sealed class ListProfileChangesQueryHandlerTests
{
    private readonly VerificationWorld _world = new();

    private Task<IReadOnlyList<ProfileChangeView>> Handle(Guid companyId, bool admin = false) =>
        new ListProfileChangesQueryHandler(_world.Actions(), _world.Store, _world.Actor).Handle(new(companyId, admin), default);

    [Fact]
    public async Task ReturnsPendingProfileChanges()
    {
        TestData.ApprovedBusiness(_world.Store);
        _world.Store.Seed(new CompanyProfileChange
        {
            ChangeId = Guid.NewGuid(),
            CompanyId = TestData.CompanyId,
            Field = "DisplayName",
            OldValue = "Old",
            NewValue = "New",
            Source = ProfileChangeSource.OWNER_EDIT,
            ChangedAt = TestData.Now
        });

        var result = await Handle(TestData.CompanyId);

        Assert.Single(result);
    }

    [Fact]
    public async Task UnauthorizedThrows()
    {
        _world.Actor.Company = Guid.NewGuid();

        await Expect.Failure(() => Handle(TestData.CompanyId), "COMPANY_OWNER_REQUIRED", 403);
    }
}
