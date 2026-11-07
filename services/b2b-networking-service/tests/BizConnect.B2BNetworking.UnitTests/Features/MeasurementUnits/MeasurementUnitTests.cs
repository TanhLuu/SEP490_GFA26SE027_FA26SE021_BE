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

    [Fact, UnitCase("FN-042-01", "UTCID03", "B", Pre = "Name max 100 characters", Input = "name of 101 characters", Return = "Not saved",
        Exception = "BusinessNeedRuleViolation INVALID_MEASUREMENT_UNIT")]
    public void FN042_01_UTCID03_NameOver100IsRejected() =>
        Assert.Equal("INVALID_MEASUREMENT_UNIT", Assert.Throws<BusinessNeedRuleViolation>(() => MeasurementUnitRules.Create(new string('k', 101), true, TestData.T0)).Message);

    [Fact, UnitCase("FN-042-01", "UTCID04", "A", Pre = "Unit edited once (version 1)", Input = "edit with version 0", Return = "Unchanged",
        Exception = "BusinessNeedRuleViolation MEASUREMENT_UNIT_VERSION_CONFLICT")]
    public void FN042_01_UTCID04_StaleEditIsRejected()
    {
        var unit = MeasurementUnitRules.Create("Kg", true, TestData.T0);
        unit.Update("Kilogram", true, 0, TestData.T0.AddMinutes(1));

        Assert.Equal("MEASUREMENT_UNIT_VERSION_CONFLICT", Assert.Throws<BusinessNeedRuleViolation>(() => unit.Update("Kilo", false, 0, TestData.T0.AddMinutes(2))).Message);
    }

    [Fact, UnitCase("FN-042-01", "UTCID05", "N", Pre = "Super admin; unit 'Kg'", Input = "delete with its version", Return = "Unit deleted")]
    public async Task FN042_01_UTCID05_SuperAdminDeletesUnit()
    {
        var kg = _units.Units[1];

        await new DeleteMeasurementUnitCommandHandler(_units, TestActor.SuperAdmin()).Handle(new DeleteMeasurementUnitCommand(kg.MeasurementUnitId, kg.Version), default);

        Assert.Equal(kg.MeasurementUnitId, _units.Deleted);
    }

    // FN-042-02 Look up and choose measurement units
    [Fact, UnitCase("FN-042-02", "UTCID01", "N", Pre = "Business owner composing a post", Input = "list units asking for inactive ones too", Return = "Active units only")]
    public async Task FN042_02_UTCID01_BusinessSeesActiveUnitsOnly()
    {
        var page = await new ListMeasurementUnitsQueryHandler(_units, TestActor.Owner(_company)).Handle(new ListMeasurementUnitsQuery(null, false, 1, 20, false), default);

        Assert.Equal(2, page.TotalCount);
        Assert.True(_units.LastActiveFilter);
    }

    [Fact, UnitCase("FN-042-02", "UTCID02", "B", Pre = "Business owner", Input = "search text of 201 characters", Return = "No data", Exception = "RequestFailure 400 INVALID_SEARCH")]
    public Task FN042_02_UTCID02_SearchOver200IsRejected() => Expect.Failure(
        () => new ListMeasurementUnitsQueryHandler(_units, TestActor.Owner(_company)).Handle(new ListMeasurementUnitsQuery(new string('s', 201), null, 1, 20, false), default),
        "INVALID_SEARCH");

    [Fact, UnitCase("FN-042-02", "UTCID03", "A", Pre = "Business owner", Input = "open the admin list", Return = "Refused", Exception = "RequestFailure 403 MEASUREMENT_UNIT_ADMIN_REQUIRED")]
    public Task FN042_02_UTCID03_AdminListIsForSuperAdmin() => Expect.Failure(
        () => new ListMeasurementUnitsQueryHandler(_units, TestActor.Owner(_company)).Handle(new ListMeasurementUnitsQuery(null, null, 1, 20, true), default),
        "MEASUREMENT_UNIT_ADMIN_REQUIRED");

    private static string Violation(Action action) => Assert.Throws<BusinessNeedRuleViolation>(action).Message;

    [Fact, UnitCase("FN-042-01", "UTCID06", "N", Pre = "Super admin; base unit kg", Input = "create 'tấn' with base kg and factor 1000", Return = "Unit converts to kg (1 tấn = 1000 kg)")]
    public async Task FN042_01_UTCID06_UnitWithStandardConversion()
    {
        var kg = _units.Units[1];
        var unit = await new SaveMeasurementUnitCommandHandler(_units, TestActor.SuperAdmin(), new FixedClock())
            .Handle(new SaveMeasurementUnitCommand(null, new MeasurementUnitInput("tấn", BaseUnitId: kg.MeasurementUnitId, FactorToBase: 1000)), default);

        Assert.Equal((kg.MeasurementUnitId, 1000m, true), (unit.BaseUnitId, unit.FactorToBase, unit.IsStandard));
    }

    [Fact, UnitCase("FN-042-01", "UTCID07", "A", Pre = "Super admin", Input = "factor 0", Return = "Not saved", Exception = "BusinessNeedRuleViolation INVALID_MEASUREMENT_UNIT_CONVERSION")]
    public void FN042_01_UTCID07_FactorMustBePositive() =>
        Assert.Equal("INVALID_MEASUREMENT_UNIT_CONVERSION", Violation(() => MeasurementUnitRules.Create("tấn", true, TestData.T0, Guid.NewGuid(), 0)));

    [Fact, UnitCase("FN-042-01", "UTCID08", "A", Pre = "Super admin", Input = "base unit without a factor", Return = "Not saved", Exception = "BusinessNeedRuleViolation INVALID_MEASUREMENT_UNIT_CONVERSION")]
    public void FN042_01_UTCID08_BaseAndFactorTogether() =>
        Assert.Equal("INVALID_MEASUREMENT_UNIT_CONVERSION", Violation(() => MeasurementUnitRules.Create("tấn", true, TestData.T0, Guid.NewGuid())));

    [Fact, UnitCase("FN-042-01", "UTCID09", "A", Pre = "Unit 'Kg' (version 0)", Input = "make Kg its own base", Return = "Unchanged", Exception = "BusinessNeedRuleViolation INVALID_MEASUREMENT_UNIT_CONVERSION")]
    public void FN042_01_UTCID09_UnitIsNotItsOwnBase()
    {
        var kg = _units.Units[1];

        Assert.Equal("INVALID_MEASUREMENT_UNIT_CONVERSION", Violation(() => kg.Update("Kg", true, kg.Version, TestData.T0, kg.MeasurementUnitId, 1)));
    }

    [Fact, UnitCase("FN-042-01", "UTCID10", "B", Pre = "Factor keeps 10 decimals", Input = "factor 0.0000000001 / 0.00000000001", Return = "First saved; second rejected",
        Exception = "BusinessNeedRuleViolation INVALID_MEASUREMENT_UNIT_CONVERSION (11 decimals)")]
    public void FN042_01_UTCID10_FactorPrecision()
    {
        Assert.Equal(0.0000000001m, MeasurementUnitRules.Create("nano", true, TestData.T0, Guid.NewGuid(), 0.0000000001m).FactorToBase);
        Assert.Equal("INVALID_MEASUREMENT_UNIT_CONVERSION", Violation(() => MeasurementUnitRules.Create("pico", true, TestData.T0, Guid.NewGuid(), 0.00000000001m)));
    }

    // FN-042-02 Look up and choose measurement units
    [Fact, UnitCase("FN-042-02", "UTCID05", "N", Pre = "Catalog: tấn = 1000 Kg, Kg, thùng", Input = "list units", Return = "tấn and Kg standard (no packaging); thùng not")]
    public async Task FN042_02_UTCID05_ListMarksStandardUnits()
    {
        var kg = _units.Units[1];
        _units.Units.Add(MeasurementUnitRules.Create("tấn", true, TestData.T0, kg.MeasurementUnitId, 1000));
        _units.Units.Add(MeasurementUnitRules.Create("thùng", true, TestData.T0));
        var page = await new ListMeasurementUnitsQueryHandler(_units, TestActor.Owner(_company)).Handle(new ListMeasurementUnitsQuery(null, null, 1, 20, false), default);

        Assert.Equal([("Kg", true), ("tấn", true), ("thùng", false)], page.Items.Where(x => x.Name is "Kg" or "tấn" or "thùng").Select(x => (x.Name, x.IsStandard)));
    }
}
