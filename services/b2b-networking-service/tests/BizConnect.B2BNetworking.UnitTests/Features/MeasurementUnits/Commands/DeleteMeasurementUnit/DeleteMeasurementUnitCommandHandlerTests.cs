using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.DeleteMeasurementUnit;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.MeasurementUnits.Commands.DeleteMeasurementUnit;

public sealed class DeleteMeasurementUnitCommandHandlerTests
{
    private readonly UnitStore _store = new();

    private Task Delete(long version, TestActor? actor = null) =>
        new DeleteMeasurementUnitCommandHandler(_store, actor ?? TestActor.SuperAdmin()).Handle(new(_store.Units[0].MeasurementUnitId, version), default);

    [Fact]
    public async Task SuperAdminDeletesUnit()
    {
        await Delete(0);

        Assert.Equal(_store.Units[0].MeasurementUnitId, _store.Deleted);
    }

    [Fact]
    public async Task NegativeVersionIsRejected()
    {
        await Expect.Failure(() => Delete(-1), "INVALID_MEASUREMENT_UNIT");
        Assert.Null(_store.Deleted);
    }

    [Fact]
    public async Task BusinessCannotDelete()
    {
        await Expect.Failure(() => Delete(0, TestActor.Owner(Guid.NewGuid())), "MEASUREMENT_UNIT_ADMIN_REQUIRED");
        Assert.Null(_store.Deleted);
    }
}
