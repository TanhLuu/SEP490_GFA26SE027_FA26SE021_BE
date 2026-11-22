using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.SaveMeasurementUnit;

/// <summary>Creates a unit (no id) or updates one at its expected version.</summary>
public sealed record SaveMeasurementUnitCommand(Guid? Id, MeasurementUnitInput Input) : ICommand<MeasurementUnitItem>, IPackageExemptRequest;
