using BizConnect.B2BNetworking.Application.Features.MeasurementUnits;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.DeleteMeasurementUnit;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.SaveMeasurementUnit;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Queries.ListMeasurementUnits;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.MeasurementUnits;

public sealed class MeasurementUnitTests
{
    private readonly UnitStore _units = new();
    private readonly Guid _company = Guid.NewGuid();

    // FN-042-01 Create, edit and delete measurement units
    [Fact, UnitCase("FN-042-01", "UTCID01", "N", Pre = "Super admin", Input = "name '  Tấn  ', active", Return = "Unit 'Tấn' with generated code DVT-…")]
    public async Task FN042_01_UTCID01_SuperAdminCreatesUnit()
    {
        var unit = await new SaveMeasurementUnitCommandHandler(_units, TestActor.SuperAdmin(), new FixedClock())
            .Handle(new SaveMeasurementUnitCommand(null, new MeasurementUnitInput("  Tấn  ")), default);

        Assert.Equal("Tấn", unit.Name);
        Assert.StartsWith("DVT-", unit.Code);
    }

    [Fact, UnitCase("FN-042-01", "UTCID02", "A", Pre = "Business owner", Input = "create a unit", Return = "Refused", Exception = "RequestFailure 403 MEASUREMENT_UNIT_ADMIN_REQUIRED")]
    public Task FN042_01_UTCID02_OnlySuperAdminManagesUnits() => Expect.Failure(
        () => new SaveMeasurementUnitCommandHandler(_units, TestActor.Owner(_company), new FixedClock()).Handle(new SaveMeasurementUnitCommand(null, new MeasurementUnitInput("Kg")), default),
        "MEASUREMENT_UNIT_ADMIN_REQUIRED");

    [Fact, UnitCase("FN-042-01", "UTCID03", "A", Pre = "Unit edited once (version 1)", Input = "edit with version 0", Return = "Unchanged",
        Exception = "BusinessNeedRuleViolation MEASUREMENT_UNIT_VERSION_CONFLICT")]
    public void FN042_01_UTCID03_StaleEditIsRejected()
    {
        var unit = MeasurementUnitRules.Create("Kg", true, TestData.T0);
        unit.Update("Kilogram", true, 0, TestData.T0.AddMinutes(1));

        Assert.Equal("MEASUREMENT_UNIT_VERSION_CONFLICT", Assert.Throws<BusinessNeedRuleViolation>(() => unit.Update("Kilo", false, 0, TestData.T0.AddMinutes(2))).Message);
    }

    [Fact, UnitCase("FN-042-02", "UTCID02", "A", Pre = "Business owner", Input = "open the admin list", Return = "Refused", Exception = "RequestFailure 403 MEASUREMENT_UNIT_ADMIN_REQUIRED")]
    public Task FN042_02_UTCID02_AdminListIsForSuperAdmin() => Expect.Failure(
        () => new ListMeasurementUnitsQueryHandler(_units, TestActor.Owner(_company)).Handle(new ListMeasurementUnitsQuery(null, null, 1, 20, true), default),
        "MEASUREMENT_UNIT_ADMIN_REQUIRED");

    private static string Violation(Action action) => Assert.Throws<BusinessNeedRuleViolation>(action).Message;

    // FN-042-02 Look up and choose measurement units
    [Fact, UnitCase("FN-042-02", "UTCID01", "N", Pre = "Catalog: tấn = 1000 Kg, Kg, thùng", Input = "list units", Return = "tấn and Kg standard (no packaging); thùng not")]
    public async Task FN042_02_UTCID01_ListMarksStandardUnits()
    {
        var kg = _units.Units[1];
        _units.Units.Add(MeasurementUnitRules.Create("tấn", true, TestData.T0, kg.MeasurementUnitId, 1000));
        _units.Units.Add(MeasurementUnitRules.Create("thùng", true, TestData.T0));
        var page = await new ListMeasurementUnitsQueryHandler(_units, TestActor.Owner(_company)).Handle(new ListMeasurementUnitsQuery(null, null, 1, 20, false), default);

        Assert.Equal([("Kg", true), ("tấn", true), ("thùng", false)], page.Items.Where(x => x.Name is "Kg" or "tấn" or "thùng").Select(x => (x.Name, x.IsStandard)));
    }
}
