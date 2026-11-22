using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Commands.DeleteMeasurementUnit;

public sealed record DeleteMeasurementUnitCommand(Guid Id, long ExpectedVersion) : ICommand, IPackageExemptRequest;
