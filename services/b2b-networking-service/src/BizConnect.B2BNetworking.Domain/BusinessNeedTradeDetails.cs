using System.Globalization;

namespace BizConnect.B2BNetworking.Domain;

public sealed record BusinessNeedTradeDetails(decimal? Price = null, string PriceBasis = "TOTAL",
    decimal? Quantity = null, Guid? UnitId = null, string? Location = null,
    DateTimeOffset? RequiredFrom = null, DateTimeOffset? RequiredUntil = null)
{
    public BusinessNeedTradeDetails Normalize()
    {
        var value = this with {
            Location = string.IsNullOrWhiteSpace(Location) ? null : Location.Trim(),
            PriceBasis = Price.HasValue ? PriceBasis : "TOTAL",
            RequiredFrom = RequiredFrom?.ToUniversalTime(), RequiredUntil = RequiredUntil?.ToUniversalTime()
        };
        if (value.Location?.Length > 300 || value.Location?.Any(char.IsControl) == true || value.UnitId == Guid.Empty)
            throw new BusinessNeedRuleViolation("INVALID_NEED_TRADE_DETAILS");
        if (value.PriceBasis is not ("TOTAL" or "PER_UNIT") ||
            value.Price is <= 0 or > 999999999999999m ||
            value.Price is { } price && decimal.Round(price, 2) != price ||
            value.Price.HasValue && value.PriceBasis == "PER_UNIT" && value.UnitId is null)
            throw new BusinessNeedRuleViolation("INVALID_NEED_PRICE");
        if (value.Quantity is <= 0 or > 999999999999m ||
            value.Quantity is { } amount && decimal.Round(amount, 3) != amount ||
            value.Quantity.HasValue && value.UnitId is null)
            throw new BusinessNeedRuleViolation("INVALID_NEED_QUANTITY");
        if (value.RequiredFrom.HasValue && value.RequiredUntil.HasValue && value.RequiredFrom > value.RequiredUntil)
            throw new BusinessNeedRuleViolation("INVALID_NEED_DELIVERY_WINDOW");
        return value;
    }
    public string EvidenceText(string? unitName = null, bool includeLocation = true)
    {
        var text = new System.Text.StringBuilder();
        void Add(string key, object? value) { if (value is not null) text.Append(key).Append(": ").Append(value).Append('\n'); }
        Add("Giá/ngân sách", Price.HasValue ? $"{Price.Value.ToString(CultureInfo.InvariantCulture)} VND ({(PriceBasis == "PER_UNIT" ? "mỗi " + unitName : "tổng dự kiến")})" : null);
        Add("Số lượng", Quantity.HasValue ? $"{Quantity.Value.ToString(CultureInfo.InvariantCulture)} {unitName}" : null);
        if (includeLocation) Add("Địa điểm giao/triển khai", Location);
        Add("Thời gian từ", RequiredFrom?.ToString("O", CultureInfo.InvariantCulture));
        Add("Thời gian đến", RequiredUntil?.ToString("O", CultureInfo.InvariantCulture));
        return text.ToString();
    }
}
