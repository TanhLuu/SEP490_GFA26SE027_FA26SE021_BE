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
}
