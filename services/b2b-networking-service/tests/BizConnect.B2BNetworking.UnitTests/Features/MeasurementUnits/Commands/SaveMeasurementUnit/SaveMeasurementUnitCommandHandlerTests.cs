using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.DeleteMeasurementUnit;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.SaveMeasurementUnit;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Queries.ListMeasurementUnits;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.MeasurementUnits.Commands.SaveMeasurementUnit;

public sealed class SaveMeasurementUnitCommandHandlerTests
{
    private readonly UnitStore _units = new();
    private readonly Guid _company = Guid.NewGuid();

    [Fact]
    public async Task SuperAdminCreatesUnit()
    {
        var unit = await new SaveMeasurementUnitCommandHandler(_units, TestActor.SuperAdmin(), new FixedClock())
            .Handle(new SaveMeasurementUnitCommand(null, new MeasurementUnitInput("  Tấn  ")), default);

        Assert.Equal("Tấn", unit.Name);
        Assert.StartsWith("DVT-", unit.Code);
    }

    [Fact]
    public Task OnlySuperAdminManagesUnits() => Expect.Failure(
        () => new SaveMeasurementUnitCommandHandler(_units, TestActor.Owner(_company), new FixedClock()).Handle(new SaveMeasurementUnitCommand(null, new MeasurementUnitInput("Kg")), default),
        "MEASUREMENT_UNIT_ADMIN_REQUIRED");
}
