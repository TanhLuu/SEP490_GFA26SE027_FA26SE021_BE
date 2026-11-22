
namespace BizConnect.B2BNetworking.Domain.Entities;

/// <summary>
/// Owner feedback about one recommended partner for one need, independent of runs and associations:
/// when it was first recommended, when the owner saw it (in-app "new" notification) and whether it was dismissed.
/// </summary>
/// <summary>
/// Owner feedback about one recommended partner for one need, independent of runs and associations:
/// when it was first recommended, when the owner saw it (in-app "new" notification) and whether it was dismissed.
/// </summary>
public sealed class NeedRecommendationFeedback
{
    public Guid BusinessNeedId { get; set; }
    public Guid RecommendedCompanyId { get; set; }
    public DateTimeOffset FirstRecommendedAt { get; set; }
    public DateTimeOffset? DismissedAt { get; set; }
    public DateTimeOffset? SeenAt { get; set; }
}
