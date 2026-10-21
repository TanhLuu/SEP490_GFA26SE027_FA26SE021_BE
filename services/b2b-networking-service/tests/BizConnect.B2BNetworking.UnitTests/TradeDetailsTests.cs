using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Matching;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;
public sealed class TradeDetailsTests
{
    [Fact] public void RejectsContradictoryPricesMissingUnitsAndInvalidPrecision()
    {
        BusinessNeedTradeDetails[] invalid = [new(Price:0),new(Price:-1),new(PriceBasis:"INVALID",Price:5),new(PriceBasis:"PER_UNIT",Price:5),new(Quantity:1),new(Quantity:1.0001m,UnitId:Guid.NewGuid()),new(Price:1.001m),new(UnitId:Guid.Empty),new(RequiredFrom:DateTimeOffset.UtcNow,RequiredUntil:DateTimeOffset.UtcNow.AddDays(-1))];
        foreach(var trade in invalid) Assert.Throws<BusinessNeedRuleViolation>(()=>trade.Normalize());
        Assert.Null(new BusinessNeedTradeDetails().Normalize().Price);
        Assert.Equal("TOTAL",new BusinessNeedTradeDetails(PriceBasis:"PER_UNIT").Normalize().PriceBasis);
    }
    [Fact] public void StructuredDetailsChangeEvidenceAndSnapshotWithoutInventingMissingFacts()
    {
        var unit=Guid.NewGuid();var trade=new BusinessNeedTradeDetails(PriceBasis:"PER_UNIT",Price:1000,Quantity:500,UnitId:unit,Location:" Hà Nội ").Normalize();
        Assert.Equal("Hà Nội",trade.Location);
        Assert.Contains("500 Cái",trade.EvidenceText("Cái"));
        Assert.DoesNotContain("Thời gian",trade.EvidenceText("Cái"));
        var subject=new MatchingSubject("NEED",Guid.NewGuid(),"Bao bì","Mô tả","BUY",Trade:trade,UnitName:"Cái");
        Assert.Contains("1000 VND (mỗi Cái)",MatchingText.Query(subject));
        Assert.NotEqual(MatchingText.Query(subject),MatchingText.Query(subject with {Trade=trade with {Quantity=1000}}));
    }
    [Fact] public void ExactEvidenceRequiresTheOriginalPostVersionAndOppositeDirection()
    {
        var first=new MatchingPost(Guid.NewGuid(),"SELL","Hộp giấy thực phẩm","Cung ứng hộp giấy");
        var other=new MatchingPost(Guid.NewGuid(),"SELL","Máy tính","Văn phòng");
        var same=new MatchingPost(Guid.NewGuid(),"BUY","Hộp giấy thực phẩm","Cần hộp giấy");
        Assert.Equal(first,MatchingEvidence.ExactPost(first.BusinessNeedId, 0, "BUY", [other,same,first]));
        Assert.Null(MatchingEvidence.ExactPost(first.BusinessNeedId, 0, "SELL", [first,other]));
        Assert.Equal(first.BusinessNeedId,MatchingEvidence.View(first)!.BusinessNeedId);
    }
}
