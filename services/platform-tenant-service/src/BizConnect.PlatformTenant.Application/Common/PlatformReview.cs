namespace BizConnect.PlatformTenant.Application.Common;

/// <summary>The platform is late once a submission has waited longer than seven days. A warning only: nothing is decided by it.</summary>
public static class PlatformReview
{
    public const int Days = 7;
    /// <summary>Submissions made before this moment are late; null when the caller does not ask for them.</summary>
    public static DateTimeOffset? Cutoff(bool overdueOnly, DateTimeOffset now) => overdueOnly ? now.AddDays(-Days) : null;
}
