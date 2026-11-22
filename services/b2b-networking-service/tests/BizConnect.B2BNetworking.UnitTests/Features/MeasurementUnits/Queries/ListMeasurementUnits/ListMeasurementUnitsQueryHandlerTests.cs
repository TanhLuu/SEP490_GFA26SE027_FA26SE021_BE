using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.DeleteMeasurementUnit;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.SaveMeasurementUnit;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Queries.ListMeasurementUnits;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.MeasurementUnits.Queries.ListMeasurementUnits;

public sealed class ListMeasurementUnitsQueryHandlerTests
{
    private readonly UnitStore _units = new();
    private readonly Guid _company = Guid.NewGuid();

    [Fact]
    public Task AdminListIsForSuperAdmin() => Expect.Failure(
        () => new ListMeasurementUnitsQueryHandler(_units, TestActor.Owner(_company)).Handle(new ListMeasurementUnitsQuery(null, null, 1, 20, true), default),
        "MEASUREMENT_UNIT_ADMIN_REQUIRED");

    [Fact]
    public async Task ListMarksStandardUnits()
    {
        var kg = _units.Units[1];
        _units.Units.Add(MeasurementUnitRules.Create("tấn", true, TestData.T0, kg.MeasurementUnitId, 1000));
        _units.Units.Add(MeasurementUnitRules.Create("thùng", true, TestData.T0));
        var page = await new ListMeasurementUnitsQueryHandler(_units, TestActor.Owner(_company)).Handle(new ListMeasurementUnitsQuery(null, null, 1, 20, false), default);

        Assert.Equal([("Kg", true), ("tấn", true), ("thùng", false)], page.Items.Where(x => x.Name is "Kg" or "tấn" or "thùng").Select(x => (x.Name, x.IsStandard)));
    }
}
