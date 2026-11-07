using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.Testing;
using Xunit;
using static BizConnect.B2BNetworking.UnitTests.Features.Matching.TradeTestData;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>Sourcing plans for BUY posts and distribution plans for SELL posts, over the most relevant recommendations.</summary>
public sealed class SupplyPlanTests
{
    private static readonly DateTimeOffset From = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), Until = new(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);
    private static readonly MatchingSubject Cups = Subject("BUY", Trade(800000, Cai, 1000000000));

    // FN-036-01 View recommended posts and partners
    [Fact, UnitCase("FN-036-01", "UTCID32", "N", Pre = "Buyer needs 800.000 cái", Input = "one supplier has 1.000.000 cái", Return = "SINGLE_PARTNER, 1 supplier, no parts")]
    public void FN036_01_UTCID32_OneSupplierSuffices()
    {
        var plan = Plan(Cups, Partner(Cups, 1, Trade(1000000, Cai)));

        Assert.Equal(("SINGLE_PARTNER", 1, 0), (plan.Status, plan.SufficientPartnerCount, plan.Parts.Count));
    }

    [Fact, UnitCase("FN-036-01", "UTCID33", "N", Pre = "Buyer needs 800.000 cái", Input = "suppliers 150k (rank 1), 200k, 300k, 350k (rank 4)",
        Return = "COMBINED from 3 suppliers: 350k, 300k, 150k of 200k")]
    public void FN036_01_UTCID33_LargestOffersFirstNeedFewestSuppliers()
    {
        var plan = Plan(Cups, Partner(Cups, 1, Trade(150000, Cai)), Partner(Cups, 2, Trade(200000, Cai)),
            Partner(Cups, 3, Trade(300000, Cai)), Partner(Cups, 4, Trade(350000, Cai)));

        Assert.Equal(("COMBINED", 100), (plan.Status, plan.CoveragePercent));
        Assert.Equal([350000m, 300000m, 150000m], plan.Parts.Select(x => x.AllocatedQuantity));
        Assert.Equal([43, 37, 18], plan.Parts.Select(x => x.SharePercent));
        Assert.Equal(200000m, plan.Parts[2].AvailableQuantity);
    }

    [Fact, UnitCase("FN-036-01", "UTCID34", "N", Pre = "Two suppliers with 400.000 cái each", Input = "one delivers in time, one has no window; need 600.000",
        Return = "Supplier with a matching time is taken first")]
    public void FN036_01_UTCID34_TieKnownTimeFirst()
    {
        var subject = Subject("BUY", Trade(600000, Cai, from: From, until: Until));
        var plan = Plan(subject, Partner(subject, 1, Trade(400000, Cai), "Không rõ lịch"), Partner(subject, 2, Trade(400000, Cai, from: From, until: Until), "Giao kịp"));

        Assert.Equal(["Giao kịp", "Không rõ lịch"], plan.Parts.Select(x => x.DisplayName));
        Assert.Contains("1 bên chưa rõ thời gian giao, cần xác nhận khi trao đổi.", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID35", "N", Pre = "Buyer needs 800.000 cái", Input = "suppliers 300k and 250k", Return = "PARTIAL 550.000 (68%), amount not compared")]
    public void FN036_01_UTCID35_PartialCoverage()
    {
        var plan = Plan(Cups, Partner(Cups, 1, Trade(300000, Cai)), Partner(Cups, 2, Trade(250000, Cai)));

        Assert.Equal(("PARTIAL", 68, "UNKNOWN"), (plan.Status, plan.CoveragePercent, plan.AmountStatus));
        Assert.Contains("Mới gom được 550.000 cái / 800.000 cái (68%).", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID36", "B", Pre = "Plans combine the 10 most relevant items", Input = "ranks 1-10 hold 50.000 each; rank 11 holds 2.000.000",
        Return = "PARTIAL; rank 11 is not used")]
    public void FN036_01_UTCID36_OnlyMostRelevantAreCombined()
    {
        var subject = Subject("BUY", Trade(1000000, Cai));
        var partners = Enumerable.Range(1, 10).Select(rank => Partner(subject, rank, Trade(50000, Cai))).Append(Partner(subject, 11, Trade(2000000, Cai))).ToArray();
        var plan = Plan(subject, partners);

        Assert.Equal("PARTIAL", plan.Status);
        Assert.DoesNotContain(plan.Parts, x => x.Rank == 11);
    }

    [Fact, UnitCase("FN-036-01", "UTCID37", "N", Pre = "Buyer needs 500.000 cái", Input = "A 400k; B 300k with minimum 200k",
        Return = "B gets 200k (100k above need) with a note")]
    public void FN036_01_UTCID37_MinimumOrderForcesPurchaseAboveNeed()
    {
        var subject = Subject("BUY", Trade(500000, Cai));
        var plan = Plan(subject, Partner(subject, 1, Trade(400000, Cai), "A"), Partner(subject, 2, Trade(300000, Cai, minOrder: 200000), "B"));

        Assert.Equal((200000m, 600000m), (plan.Parts[1].AllocatedQuantity, plan.AllocatedQuantity));
        Assert.Contains("Mua dư 100.000 cái để đạt đơn tối thiểu của B.", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID38", "N", Pre = "Buyer needs 500.000 cái after A's 400k", Input = "B 300k minimum 200k; C 150k without minimum",
        Return = "C finishes with 100k, nothing bought above need")]
    public void FN036_01_UTCID38_FinisherWithLeastSurplus()
    {
        var subject = Subject("BUY", Trade(500000, Cai));
        var plan = Plan(subject, Partner(subject, 1, Trade(400000, Cai), "A"), Partner(subject, 2, Trade(300000, Cai, minOrder: 200000), "B"),
            Partner(subject, 3, Trade(150000, Cai), "C"));

        Assert.Equal(("C", 100000m), (plan.Parts[^1].DisplayName, plan.Parts[^1].AllocatedQuantity));
        Assert.DoesNotContain(plan.Notes, x => x.StartsWith("Mua dư"));
    }

    [Fact, UnitCase("FN-036-01", "UTCID39", "N", Pre = "Budget 1.000.000.000 đ for 800.000 cái", Input = "500k at 1.200 đ/cái; 400k at 1.150 đ/cái",
        Return = "Estimated 945.000.000 đ, within budget")]
    public void FN036_01_UTCID39_EstimatedCostWithinBudget()
    {
        var plan = Plan(Cups, Partner(Cups, 1, Trade(500000, Cai, 1200, "PER_UNIT")), Partner(Cups, 2, Trade(400000, Cai, 1150, "PER_UNIT")));

        Assert.Equal((945000000m, 1000000000m, "MET"), (plan.EstimatedAmount, plan.Budget, plan.AmountStatus));
        Assert.Contains("Chi phí chưa gồm vận chuyển và VAT nếu bài đăng không ghi.", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID40", "N", Pre = "Budget 900.000.000 đ for 800.000 cái", Input = "500k at 1.200 đ/cái; 400k at 1.150 đ/cái",
        Return = "NOT_MET, over budget by 5%")]
    public void FN036_01_UTCID40_EstimatedCostOverBudget()
    {
        var subject = Subject("BUY", Trade(800000, Cai, 900000000));
        var plan = Plan(subject, Partner(subject, 1, Trade(500000, Cai, 1200, "PER_UNIT")), Partner(subject, 2, Trade(400000, Cai, 1150, "PER_UNIT")));

        Assert.Equal("NOT_MET", plan.AmountStatus);
        Assert.Contains("Tổng chi phí ước tính vượt ngân sách 5%.", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID41", "N", Pre = "Budget 1.250 đ/cái for 800.000 cái", Input = "500k at 1.200 đ/cái; whole lot of 300k for 330.000.000 đ",
        Return = "Lot taken whole at its price; 930.000.000 đ within budget")]
    public void FN036_01_UTCID41_WholeLotKeepsItsPrice()
    {
        var subject = Subject("BUY", Trade(800000, Cai, 1250, "PER_UNIT"));
        var plan = Plan(subject, Partner(subject, 1, Trade(500000, Cai, 1200, "PER_UNIT")), Partner(subject, 2, Trade(300000, Cai, 330000000)));

        Assert.Equal((330000000m, 930000000m, "MET"), (plan.Parts[1].PartAmount, plan.EstimatedAmount, plan.AmountStatus));
    }

    [Fact, UnitCase("FN-036-01", "UTCID42", "A", Pre = "Buyer needs 700.000 cái", Input = "500k at 1.200 đ/cái; lot of 300k (TOTAL) needed only in part",
        Return = "Part of the lot has no price; total not estimated")]
    public void FN036_01_UTCID42_PartOfLotIsNotPriced()
    {
        var subject = Subject("BUY", Trade(700000, Cai, 1000000000));
        var plan = Plan(subject, Partner(subject, 1, Trade(500000, Cai, 1200, "PER_UNIT")), Partner(subject, 2, Trade(300000, Cai, 330000000), "Lô B"));

        Assert.Null(plan.Parts[1].PartAmount);
        Assert.Null(plan.EstimatedAmount);
        Assert.Equal("UNKNOWN", plan.AmountStatus);
        Assert.Contains("Lô B báo giá trọn lô; giá cho một phần lô cần thỏa thuận.", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID43", "A", Pre = "Buyer needs 800.000 cái in December", Input = "one in lít, one without quantity, one delivering in March",
        Return = "NOT_APPLICABLE NO_COMPARABLE_PARTNER with the reasons counted")]
    public void FN036_01_UTCID43_NoComparableSupplier()
    {
        var subject = Subject("BUY", Trade(800000, Cai, from: From, until: Until));
        var march = new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero);
        var plan = Plan(subject, Partner(subject, 1, Trade(500000, Lit)), Partner(subject, 2, Trade(null, null)),
            Partner(subject, 3, Trade(900000, Cai, from: march, until: march.AddDays(10))));

        Assert.Equal(("NOT_APPLICABLE", "NO_COMPARABLE_PARTNER"), (plan.Status, plan.Reason));
        Assert.Equal(["1 nhà cung cấp dùng đơn vị khác chưa quy đổi được, chưa tính vào phương án.", "1 nhà cung cấp chưa ghi số lượng, chưa tính vào phương án.",
            "1 nhà cung cấp có thời gian không khớp, đã bỏ qua."], plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID44", "A", Pre = "Buy post without quantity", Input = "any supplier", Return = "NOT_APPLICABLE MISSING_QUANTITY")]
    public void FN036_01_UTCID44_BuyPostWithoutQuantity() =>
        Assert.Equal("MISSING_QUANTITY", Plan(Subject("BUY", Trade(null, null)), Partner(Cups, 1, Trade(10, Cai))).Reason);

    [Fact, UnitCase("FN-036-01", "UTCID45", "N", Pre = "Buyer needs 100 tấn", Input = "1.200 bao (1 bao = 50 kg) and 50.000 kg",
        Return = "COMBINED: 60 tấn + 40 tấn, original amounts shown")]
    public void FN036_01_UTCID45_PlanConvertsUnits()
    {
        var subject = Subject("BUY", Trade(100, Tan));
        var plan = Plan(subject, Partner(subject, 1, Trade(1200, Bao, pack: 50, packUnit: Kg)), Partner(subject, 2, Trade(50000, Kg)));

        Assert.Equal([60m, 40m], plan.Parts.Select(x => x.AllocatedQuantity));
        Assert.Equal(["1.200 bao (= 60 tấn)", "50.000 kg (= 50 tấn)"], plan.Parts.Select(x => x.PartnerQuantityText));
    }

    [Fact, UnitCase("FN-036-01", "UTCID46", "N", Pre = "Buyer needs 800.000 cái", Input = "500k 'Ly giấy 12oz' and 400k 'Ly giấy 16oz'",
        Return = "Note to check that specifications match")]
    public void FN036_01_UTCID46_DifferentSpecificationsAreFlagged()
    {
        var plan = Plan(Cups, Partner(Cups, 1, Trade(500000, Cai, specification: "Ly giấy 12oz")), Partner(Cups, 2, Trade(400000, Cai, specification: "Ly giấy 16oz")));

        Assert.Contains("Các phần có quy cách khác nhau, kiểm tra quy cách đồng nhất trước khi đặt.", plan.Notes);
        Assert.Contains("Số lượng do doanh nghiệp tự khai; xác nhận lại khi trao đổi.", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID47", "N", Pre = "Seller offers 800.000 cái at 1.200 đ/cái", Input = "buyers 350k (budget 1.300), 300k (budget 1.000), 250k (budget 1.250)",
        Return = "COMBINED; buyers within price first; revenue 960.000.000 đ")]
    public void FN036_01_UTCID47_DistributionServesBuyersWithinPriceFirst()
    {
        var subject = Subject("SELL", Trade(800000, Cai, 1200, "PER_UNIT"));
        var plan = Plan(subject, Partner(subject, 1, Trade(350000, Cai, 1300, "PER_UNIT"), "A"),
            Partner(subject, 2, Trade(300000, Cai, 1000, "PER_UNIT"), "B"), Partner(subject, 3, Trade(250000, Cai, 1250, "PER_UNIT"), "C"));

        Assert.Equal(("SELLER_DISTRIBUTION", "COMBINED", 960000000m), (plan.Mode, plan.Status, plan.EstimatedAmount));
        Assert.Equal(["A", "C", "B"], plan.Parts.Select(x => x.DisplayName));
        Assert.Equal(200000m, plan.Parts[2].AllocatedQuantity);
        Assert.Contains("1 bên mua có ngân sách thấp hơn giá bạn chào.", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID48", "A", Pre = "Seller asks one price for the whole lot", Input = "any buyers", Return = "NOT_APPLICABLE LOT_PRICE")]
    public void FN036_01_UTCID48_LotIsNotSplitAcrossBuyers()
    {
        var subject = Subject("SELL", Trade(800000, Cai, 900000000));

        Assert.Equal("LOT_PRICE", Plan(subject, Partner(subject, 1, Trade(200000, Cai))).Reason);
    }

    [Fact, UnitCase("FN-036-01", "UTCID49", "N", Pre = "Seller offers 800.000 cái", Input = "one buyer needs 1.000.000 cái", Return = "SINGLE_PARTNER")]
    public void FN036_01_UTCID49_OneBuyerTakesAll()
    {
        var subject = Subject("SELL", Trade(800000, Cai));

        Assert.Equal("SINGLE_PARTNER", Plan(subject, Partner(subject, 1, Trade(1000000, Cai))).Status);
    }

    [Fact, UnitCase("FN-036-01", "UTCID50", "B", Pre = "Seller offers 800.000 cái, minimum 100.000", Input = "buyers 380k, 350k, 120k",
        Return = "PARTIAL 730.000; 70.000 left below the minimum")]
    public void FN036_01_UTCID50_RemainderBelowMinimumStops()
    {
        var subject = Subject("SELL", Trade(800000, Cai, minOrder: 100000));
        var plan = Plan(subject, Partner(subject, 1, Trade(380000, Cai)), Partner(subject, 2, Trade(350000, Cai)), Partner(subject, 3, Trade(120000, Cai)));

        Assert.Equal(("PARTIAL", 730000m), (plan.Status, plan.AllocatedQuantity));
        Assert.Contains("Còn 70.000 cái chưa phân bổ vì nhỏ hơn đơn tối thiểu của bạn.", plan.Notes);
        Assert.Contains("Bán được 730.000 cái / 800.000 cái (91%).", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID51", "A", Pre = "Seller minimum order 100.000 cái", Input = "only buyer needs 50.000 cái",
        Return = "NOT_APPLICABLE, buyer below the minimum counted")]
    public void FN036_01_UTCID51_BuyerBelowMyMinimumIsLeftOut()
    {
        var subject = Subject("SELL", Trade(800000, Cai, minOrder: 100000));
        var plan = Plan(subject, Partner(subject, 1, Trade(50000, Cai)));

        Assert.Equal("NO_COMPARABLE_PARTNER", plan.Reason);
        Assert.Contains("1 bên mua cần ít hơn đơn tối thiểu của bạn, chưa tính vào phương án.", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID52", "B", Pre = "Subject is neither BUY nor SELL", Input = "classification 'OTHER'", Return = "No plan (null)")]
    public void FN036_01_UTCID52_OtherSubjectsHaveNoPlan() =>
        Assert.Null(SupplyPlans.Build(Cups with { Classification = "OTHER" }, [], Units, 10));
}
