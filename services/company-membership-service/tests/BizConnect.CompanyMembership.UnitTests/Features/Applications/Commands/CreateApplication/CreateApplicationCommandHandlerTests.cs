using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands.CreateApplication;

/// <summary>
/// A verified company may apply to join an association. One open request is allowed and each request gets a thirty-day review deadline.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateApplicationCommandHandlerTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Create() =>
        new CreateApplicationCommandHandler(_w.Actions(), _w.Store).Handle(new(TestData.CompanyId, new() { TenantId = TestData.TenantId }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task SendsTheRequestWithAThirtyDayReviewDeadline()
    {
        TestData.ApprovedBusiness(_w.Store);

        var result = await Create();

        Assert.Equal((MembershipApplicationStatus.SUBMITTED, TestData.CompanyId), (result.Application.Status, result.Company.CompanyId));
        Assert.Equal(TestData.Now, result.Application.SubmittedAt);
        Assert.Equal(MembershipApplicationRules.ReviewDeadline(TestData.Now), result.Application.ExpiresAt);
        Assert.NotNull(result.ApprovedBusinessRegistration);
        Assert.Single(_w.Store.Rows<MembershipApplication>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AnExpiredRequestDoesNotBlockANewOne()
    {
        TestData.ApprovedBusiness(_w.Store);
        var old = _w.Seed();
        old.ExpiresAt = TestData.Now.AddSeconds(-1);

        var result = await Create();

        Assert.Equal(MembershipApplicationStatus.SUBMITTED, result.Application.Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AWaitingRequestBlocksASecondOne()
    {
        TestData.ApprovedBusiness(_w.Store);
        _w.Seed();

        await Expect.Failure(() => Create(), "MEMBERSHIP_APPLICATION_ALREADY_EXISTS", 409);
    }
}
