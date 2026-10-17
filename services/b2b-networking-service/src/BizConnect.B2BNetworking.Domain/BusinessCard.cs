namespace BizConnect.B2BNetworking.Domain;

public sealed class BusinessCardRuleViolation(string code) : Exception(code);
public sealed class BusinessCard
{
    private BusinessCard() { }
    public Guid BusinessCardId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid OwnerAccountId { get; private set; }
    public string DisplayName { get; private set; } = "";
    public string? PositionTitle { get; private set; }
    public byte[] QrTokenHash { get; private set; } = [];
    public string Status { get; private set; } = "ACTIVE";
    public DateTimeOffset IssuedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public static BusinessCard Issue(Guid company, Guid owner, string name, string? position, byte[] hash, DateTimeOffset now, DateTimeOffset? expires, Guid? cardId = null)
    {
        if (company == Guid.Empty || owner == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150 ||
            position?.Length > 150 || hash.Length != 32 || expires <= now || cardId == Guid.Empty)
            throw new BusinessCardRuleViolation("INVALID_BUSINESS_CARD");
        return new()
        {
            BusinessCardId = cardId ?? Guid.NewGuid(),
            CompanyId = company,
            OwnerAccountId = owner,
            DisplayName = name.Trim(),
            PositionTitle = string.IsNullOrWhiteSpace(position) ? null : position.Trim(),
            QrTokenHash = hash.ToArray(),
            IssuedAt = now.ToUniversalTime(),
            ExpiresAt = expires?.ToUniversalTime()
        };
    }
    public void UpdatePersonalProfile(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150) throw new BusinessCardRuleViolation("INVALID_BUSINESS_CARD");
        DisplayName = name.Trim(); PositionTitle = null;
    }
    public void RenewPersonalCode(byte[] hash)
    {
        if (hash.Length != 32) throw new BusinessCardRuleViolation("INVALID_BUSINESS_CARD");
        QrTokenHash = hash.ToArray(); Status = "ACTIVE"; ExpiresAt = null;
    }
    public bool IsUsable(DateTimeOffset now) => Status == "ACTIVE" && (ExpiresAt is null || ExpiresAt > now);
    public bool Revoke() { if (Status == "REVOKED") return false; Status = "REVOKED"; return true; }
}

