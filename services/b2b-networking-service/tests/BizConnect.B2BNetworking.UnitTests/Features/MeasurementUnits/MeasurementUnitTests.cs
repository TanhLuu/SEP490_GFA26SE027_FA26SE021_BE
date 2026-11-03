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
}
