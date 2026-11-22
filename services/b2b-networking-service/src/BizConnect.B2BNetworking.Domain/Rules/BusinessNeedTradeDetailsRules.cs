using System.Globalization;
using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class BusinessNeedTradeDetailsRules
{
    public static BusinessNeedTradeDetails Normalize(this BusinessNeedTradeDetails trade)
    {
        var value = trade with {
            Location = string.IsNullOrWhiteSpace(trade.Location) ? null : trade.Location.Trim(),
            Specification = string.IsNullOrWhiteSpace(trade.Specification) ? null : trade.Specification.Trim(),
            PriceBasis = trade.Price.HasValue ? trade.PriceBasis : "TOTAL",
            RequiredFrom = trade.RequiredFrom?.ToUniversalTime(), RequiredUntil = trade.RequiredUntil?.ToUniversalTime()
        };
        if (value.Specification?.Length > 300 || value.Specification?.Any(char.IsControl) == true)
            throw new BusinessNeedRuleViolation("INVALID_NEED_SPECIFICATION");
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
        // The post direction (SELL only) is checked by BusinessNeedRules, which knows it.
        if (value.MinOrderQuantity is { } minimum && (minimum <= 0 || decimal.Round(minimum, 3) != minimum ||
            value.Quantity is not { } offered || minimum > offered))
            throw new BusinessNeedRuleViolation("INVALID_NEED_MIN_ORDER");
        if (value.PackContentQuantity.HasValue != value.PackContentUnitId.HasValue ||
            value.PackContentQuantity is { } content && (content <= 0 || content > 999999999999m || decimal.Round(content, 3) != content) ||
            value.PackContentUnitId is { } contentUnit && (contentUnit == Guid.Empty || value.UnitId is null || contentUnit == value.UnitId))
            throw new BusinessNeedRuleViolation("INVALID_NEED_PACKAGING");
        return value;
    }

    public static string EvidenceText(this BusinessNeedTradeDetails trade, string? unitName = null, bool includeLocation = true,
        string? packContentUnitName = null)
    {
        var text = new System.Text.StringBuilder();
        void Add(string key, object? value) { if (value is not null) text.Append(key).Append(": ").Append(value).Append('\n'); }
        Add("Giá/ngân sách", trade.Price.HasValue ? $"{trade.Price.Value.ToString(CultureInfo.InvariantCulture)} VND ({(trade.PriceBasis == "PER_UNIT" ? "mỗi " + unitName : "tổng dự kiến")})" : null);
        Add("Số lượng", trade.Quantity.HasValue ? $"{trade.Quantity.Value.ToString(CultureInfo.InvariantCulture)} {unitName}" : null);
        Add("Quy cách", trade.Specification);
        Add("Đóng gói", trade.PackContentQuantity.HasValue ? $"1 {unitName} = {trade.PackContentQuantity.Value.ToString(CultureInfo.InvariantCulture)} {packContentUnitName}" : null);
        Add("Đơn tối thiểu", trade.MinOrderQuantity.HasValue ? $"{trade.MinOrderQuantity.Value.ToString(CultureInfo.InvariantCulture)} {unitName}" : null);
        if (includeLocation) Add("Địa điểm giao/triển khai", trade.Location);
        Add("Thời gian từ", trade.RequiredFrom?.ToString("O", CultureInfo.InvariantCulture));
        Add("Thời gian đến", trade.RequiredUntil?.ToString("O", CultureInfo.InvariantCulture));
        return text.ToString();
    }
}
