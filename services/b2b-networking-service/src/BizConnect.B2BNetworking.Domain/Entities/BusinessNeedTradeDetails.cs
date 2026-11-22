using System.Globalization;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed record BusinessNeedTradeDetails(decimal? Price = null, string PriceBasis = "TOTAL",
    decimal? Quantity = null, Guid? UnitId = null, string? Location = null,
    DateTimeOffset? RequiredFrom = null, DateTimeOffset? RequiredUntil = null,
    string? Specification = null, decimal? MinOrderQuantity = null, decimal? PackContentQuantity = null, Guid? PackContentUnitId = null)
{
}
