using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Queries.ListMeasurementUnits;

/// <summary>Business users see active units only; <see cref="Admin"/> lists every unit for the Super Admin.</summary>
public sealed record ListMeasurementUnitsQuery(string? Search, bool? Active, int Page, int PageSize, bool Admin)
    : IQuery<PagedResult<MeasurementUnitItem>>, IPackageExemptRequest;
