using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Queries.ListRegistrations;

public sealed class ListRegistrationsQueryHandlerTests
{
    private readonly RegistrationWorld _world = new();

    private Task<RegistrationPage> Handle(BusinessRegistrationStatus? status = null, string? search = null, int page = 1, int size = 20) =>
        new ListRegistrationsQueryHandler(_world.Actor, new FakeRegistrations(_world.Store)).Handle(new(status, search, page, size), default);

    [Fact]
    public async Task ReturnsRegistrationsForAdmin()
    {
        _world.Seed(BusinessRegistrationStatus.SUBMITTED);

        var result = await Handle();

        Assert.Single(result.Items);
    }

    [Fact]
    public async Task InvalidPageThrows()
    {
        await Expect.Failure(() => Handle(page: 0), "INVALID_PAGINATION");
    }

    [Fact]
    public async Task InvalidStatusThrows()
    {
        await Expect.Failure(() => Handle(status: (BusinessRegistrationStatus)999), "INVALID_STATUS");
    }
}
