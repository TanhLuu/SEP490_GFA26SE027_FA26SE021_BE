using BizConnect.IAM.Application.Features.Authentication.Queries.GetMyDevices;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.UnitTests.Common;
using Xunit;
using static BizConnect.IAM.UnitTests.Common.AuthFlow;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Queries.GetMyDevices;

public sealed class GetMyDevicesQueryHandlerTests
{
    private readonly IamHarness _h = new();
    private static readonly LoginDevice Pixel = new() { Identifier = "device-1", Name = "Pixel 8", Platform = "Android" };

    [Fact]
    public async Task ListsDevices()
    {
        var account = _h.Accounts.Seed();
        await _h.Login(Credentials(device: Pixel));

        var devices = await new GetMyDevicesQueryHandler(_h.Auth).Handle(new(account.AccountId, 1, 20), default);

        Assert.Equal("Pixel 8", Assert.Single(devices).DeviceName);
    }
}
