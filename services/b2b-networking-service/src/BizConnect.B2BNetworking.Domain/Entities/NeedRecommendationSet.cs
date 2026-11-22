
namespace BizConnect.B2BNetworking.Domain.Entities;

/// <summary>Recommendations for one Business Need inside one association scope (BusinessNeedScope).</summary>
/// <summary>Recommendations for one Business Need inside one association scope (BusinessNeedScope).</summary>
public sealed class NeedRecommendationSet : RecommendationSetState
{
    public Guid BusinessNeedId { get; set; }
    public Guid TenantId { get; set; }
    public List<NeedRecommendationItem> Items { get; set; } = [];
}
