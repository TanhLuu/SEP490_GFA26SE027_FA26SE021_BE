using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>A small unit catalog (kg/tấn, cái/tá, lít, thùng, bao, quả) and builders for trade posts.</summary>
internal static class TradeTestData
{
    public static readonly Guid Kg = Id(1), Tan = Id(2), Cai = Id(3), Ta = Id(4), Thung = Id(5), Bao = Id(6), Lit = Id(7), Qua = Id(8);

    public static readonly IReadOnlyDictionary<Guid, MatchingUnit> Units = new Dictionary<Guid, MatchingUnit>
    {
        [Kg] = new(Kg, "kg"), [Tan] = new(Tan, "tấn", Kg, 1000m),
        [Cai] = new(Cai, "cái"), [Ta] = new(Ta, "tá", Cai, 12m),
        [Lit] = new(Lit, "lít"), [Thung] = new(Thung, "thùng"), [Bao] = new(Bao, "bao"), [Qua] = new(Qua, "quả")
    };

    public static string? Name(Guid? unit) => unit is { } id ? Units[id].Name : null;

    public static BusinessNeedTradeDetails Trade(decimal? quantity, Guid? unit, decimal? price = null, string basis = "TOTAL",
        DateTimeOffset? from = null, DateTimeOffset? until = null, decimal? minOrder = null, decimal? pack = null, Guid? packUnit = null,
        string? specification = null, string? location = null) =>
        new(price, basis, quantity, unit, location, from, until, specification, minOrder, pack, packUnit);

    public static MatchingPost Post(string direction, BusinessNeedTradeDetails trade, string title = "Bài đối ứng") =>
        new(Guid.NewGuid(), direction, title, "", trade, Name(trade.UnitId), 1, Name(trade.PackContentUnitId));

    public static MatchingSubject Subject(string direction, BusinessNeedTradeDetails trade) =>
        new("NEED", Guid.NewGuid(), direction == "BUY" ? "Cần mua ly giấy" : "Cung cấp ly giấy", "", direction, 1, trade,
            Name(trade.UnitId), Name(trade.PackContentUnitId));

    /// <summary>A partner post with the conditions the subject's owner would see for it.</summary>
    public static SupplyCandidate Partner(MatchingSubject subject, int rank, BusinessNeedTradeDetails trade, string? name = null)
    {
        var post = Post(subject.Classification == "BUY" ? "SELL" : "BUY", trade, "Bài của " + (name ?? $"Công ty {rank}"));
        return new(Guid.NewGuid(), name ?? $"Công ty {rank}", rank, post,
            TradeConditions.Evaluate(subject.Classification, subject.Trade, subject.UnitName, post, Units, subject.Title));
    }

    public static SupplyPlanView Plan(MatchingSubject subject, params SupplyCandidate[] partners) =>
        SupplyPlans.Build(subject, partners, Units, 10)!;

    private static Guid Id(int value) => new($"00000000-0000-0000-0000-{value:D12}");
}
