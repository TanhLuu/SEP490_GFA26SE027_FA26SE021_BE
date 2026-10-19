namespace BizConnect.B2BNetworking.Domain;

public sealed class BusinessPostPolicy
{
    public int Id { get; private set; } = 1;
    public int DefaultLifetimeDays { get; private set; }
    public long Version { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public Guid? UpdatedByAccountId { get; private set; }
    public static BusinessPostPolicy Initialize(int days)
    {
        Validate(days);
        return new() { DefaultLifetimeDays = days };
    }
    public void Update(int days, long version, Guid account, DateTimeOffset now)
    {
        Validate(days);
        if (Version != version) throw new BusinessNeedRuleViolation("POST_POLICY_VERSION_CONFLICT", true);
        DefaultLifetimeDays = days; Version++; UpdatedByAccountId = account; UpdatedAt = now.ToUniversalTime();
    }
    private static void Validate(int days)
    {
        if (days is < 1 or > 365) throw new BusinessNeedRuleViolation("INVALID_POST_POLICY");
    }
}
