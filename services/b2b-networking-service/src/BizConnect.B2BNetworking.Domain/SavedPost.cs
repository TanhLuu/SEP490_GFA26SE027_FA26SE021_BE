namespace BizConnect.B2BNetworking.Domain;

public sealed class SavedPost
{
    private SavedPost() { }
    public Guid SavedPostId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid BusinessNeedId { get; private set; }
    public DateTimeOffset SavedAt { get; private set; }
    public static SavedPost Create(Guid account, Guid company, Guid post, DateTimeOffset now)
    {
        if (account == Guid.Empty || company == Guid.Empty || post == Guid.Empty)
            throw new BusinessNeedRuleViolation("INVALID_SAVED_POST");
        return new() { SavedPostId = Guid.NewGuid(), AccountId = account, CompanyId = company,
            BusinessNeedId = post, SavedAt = now.ToUniversalTime() };
    }
}
