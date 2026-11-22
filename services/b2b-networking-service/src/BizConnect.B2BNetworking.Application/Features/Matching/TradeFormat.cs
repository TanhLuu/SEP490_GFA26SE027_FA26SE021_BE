using System.Globalization;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>Vietnamese number, money and percentage text shared by trade conditions and supply plans.</summary>
public static class TradeFormat
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    public static string Money(decimal value) => value.ToString("#,##0.##", Vietnamese) + " đ";
    public static string Number(decimal value) => value.ToString("#,##0.###", Vietnamese);
    /// <summary>A number followed by its unit name, or the number alone when the unit is unknown.</summary>
    public static string Amount(decimal value, string? unit) => string.IsNullOrWhiteSpace(unit) ? Number(value) : $"{Number(value)} {unit}";

    /// <summary>Whole percent of <paramref name="part"/> in <paramref name="whole"/>, rounded down; at least 1 when part is positive.</summary>
    public static int Percent(decimal part, decimal whole)
    {
        if (whole <= 0 || part <= 0) return 0;
        var value = (int)Math.Min(decimal.Floor(part / whole * 100), int.MaxValue);
        return Math.Max(value, 1);
    }
}
