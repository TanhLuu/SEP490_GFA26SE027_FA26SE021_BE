using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Registrations.Queries.GetRegistration;

public sealed class GetRegistrationQueryHandlerTests
{
    private readonly RegistrationWorld _world = new();

    private Task<RegistrationView> Handle(Guid registrationId, bool admin = false) =>
        new GetRegistrationQueryHandler(_world.Actions()).Handle(new(registrationId, admin), default);

    [Fact]
    public async Task ReturnsRegistration()
    {
        var reg = _world.Seed();

        var result = await Handle(reg.RegistrationId);

        Assert.Equal(reg.RegistrationId, result.Registration.RegistrationId);
    }

    [Fact]
    public async Task MissingRegistrationThrowsNotFound()
    {
        await Expect.Failure(() => Handle(Guid.NewGuid()), "REGISTRATION_NOT_FOUND");
    }
}
