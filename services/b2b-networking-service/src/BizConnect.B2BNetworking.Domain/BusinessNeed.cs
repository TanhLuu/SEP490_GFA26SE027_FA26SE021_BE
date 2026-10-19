namespace BizConnect.B2BNetworking.Domain;

public sealed class BusinessNeedRuleViolation(string code, bool conflict = false) : Exception(code)
{
    public bool Conflict { get; } = conflict;
}

public sealed record BusinessNeedDetails(string Title, string Description, string NeedType,
    BusinessNeedTradeDetails? Trade = null);

public static class BusinessNeedPolicy
{
    public static readonly IReadOnlySet<string> NeedTypes = new HashSet<string>(StringComparer.Ordinal)
        { "BUY", "SELL" };
    public static readonly IReadOnlySet<string> Statuses = new HashSet<string>(StringComparer.Ordinal)
        { "DRAFT", "ACTIVE", "PAUSED", "CLOSED" };

    public static Guid[] Validate(BusinessNeedDetails details, IReadOnlyCollection<Guid> scopes)
    {
        if (string.IsNullOrWhiteSpace(details.Title) || details.Title.Trim().Length > 250 ||
            string.IsNullOrWhiteSpace(details.Description) || details.Description.Trim().Length > 4000 || details.Title.Any(char.IsControl) || details.Description.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) || !NeedTypes.Contains(details.NeedType))
            throw new BusinessNeedRuleViolation("INVALID_BUSINESS_NEED");
        details.Trade?.Normalize();
        var normalized = scopes.Distinct().Order().ToArray();
        if (normalized.Contains(Guid.Empty) || scopes.Count > 100 ||
            normalized.Length == 0)
            throw new BusinessNeedRuleViolation("INVALID_NEED_SCOPES");
        return normalized;
    }

    // Only active posts shared by active members of an explicit association can be discovered.
    public static bool IsDisplayEnded(string status, DateTimeOffset? expiresAt, DateTimeOffset now) =>
        status is "ACTIVE" or "PAUSED" && expiresAt.HasValue && expiresAt <= now;
    public static string EffectiveStatus(string status, DateTimeOffset? expiresAt, DateTimeOffset now) =>
        IsDisplayEnded(status, expiresAt, now) ? "CLOSED" : status;
    public static bool CanDiscover(string status, bool companyActive, bool matchingScope,
        bool callerMember, bool ownerMember) =>
        status == "ACTIVE" && companyActive && matchingScope && callerMember && ownerMember;

}

public sealed class BusinessNeed
{
    private BusinessNeed() { }
    public Guid BusinessNeedId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid CreatedByAccountId { get; private set; }
    public string Title { get; private set; } = "";
    public string Description { get; private set; } = "";
    public string NeedType { get; private set; } = "";
    public string Status { get; private set; } = "DRAFT";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public long Version { get; private set; }
    public string PriceBasis { get; private set; } = "TOTAL";
    public decimal? Price { get; private set; }
    public decimal? Quantity { get; private set; }
    public Guid? UnitId { get; private set; }
    public MeasurementUnit? Unit { get; private set; }
    public string? Location { get; private set; }
    public DateTimeOffset? RequiredFrom { get; private set; }
    public DateTimeOffset? RequiredUntil { get; private set; }
    public BusinessNeedTradeDetails Trade => new(Price, PriceBasis, Quantity, UnitId, Location, RequiredFrom, RequiredUntil);
    public List<BusinessNeedScope> Scopes { get; private set; } = [];

    public static BusinessNeed Create(Guid companyId, Guid accountId, BusinessNeedDetails details,
        IReadOnlyCollection<Guid> scopes, DateTimeOffset now, DateTimeOffset? expiresAt = null)
    {
        if (companyId == Guid.Empty || accountId == Guid.Empty)
            throw new BusinessNeedRuleViolation("INVALID_NEED_OWNER");
        var normalized = BusinessNeedPolicy.Validate(details, scopes);
        var need = new BusinessNeed
        {
            BusinessNeedId = Guid.NewGuid(),
            CompanyId = companyId,
            CreatedByAccountId = accountId,
            CreatedAt = now.ToUniversalTime(),
            UpdatedAt = now.ToUniversalTime()
        };
        need.ValidateExpiry(expiresAt, now);
        need.ExpiresAt = expiresAt?.ToUniversalTime();
        need.SetDetails(details);
        need.ReplaceScopes(normalized, now);
        return need;
    }

    public void Update(BusinessNeedDetails details, IReadOnlyCollection<Guid> scopes, long expectedVersion, DateTimeOffset now,
        DateTimeOffset? expiresAt = null, bool changeExpiry = false, int defaultLifetimeDays = 0)
    {
        CheckVersion(expectedVersion);
        RequireEditable();
        RequireDisplayNotEnded(now);
        if (Status == "ACTIVE") ValidateDeliveryForPublication(details.Trade ?? Trade, now);
        if (changeExpiry) SetExpiry(expiresAt, now, defaultLifetimeDays);
        var normalized = BusinessNeedPolicy.Validate(details, scopes);
        SetDetails(details with { Trade = details.Trade ?? Trade });
        ReplaceScopes(normalized, now);
        RecordFirstActivation(now);
        Touch(now);
    }

    public void Activate(long expectedVersion, DateTimeOffset now, int defaultLifetimeDays)
    {
        CheckVersion(expectedVersion);
        if (Status is not ("DRAFT" or "PAUSED")) throw new BusinessNeedRuleViolation("INVALID_NEED_TRANSITION");
        RequireDisplayNotEnded(now);
        ValidateDeliveryForPublication(Trade, now);
        ValidateExpiry(ExpiresAt, now);
        ExpiresAt ??= DefaultExpiry(now, defaultLifetimeDays);
        BusinessNeedPolicy.Validate(Details, Scopes.Select(x => x.TenantId).ToArray());
        Status = "ACTIVE";
        RecordFirstActivation(now);
        Touch(now);
    }
    private static void ValidateDeliveryForPublication(BusinessNeedTradeDetails? trade, DateTimeOffset now)
    {
        if (trade?.RequiredUntil is { } deadline && deadline <= now)
            throw new BusinessNeedRuleViolation("NEED_DELIVERY_WINDOW_ELAPSED");
    }
    public void Pause(long expectedVersion, DateTimeOffset now)
    {
        CheckVersion(expectedVersion);
        RequireDisplayNotEnded(now);
        if (Status != "ACTIVE") throw new BusinessNeedRuleViolation("INVALID_NEED_TRANSITION");
        Status = "PAUSED";
        Touch(now);
    }
    public void Close(long expectedVersion, DateTimeOffset now)
    {
        CheckVersion(expectedVersion);
        RequireEditable();
        Status = "CLOSED";
        Touch(now);
    }
    public void ChangeExpiry(long expectedVersion, DateTimeOffset? expiresAt, DateTimeOffset now, int defaultLifetimeDays)
    {
        CheckVersion(expectedVersion); RequireEditable(); RequireDisplayNotEnded(now);
        if (expiresAt is null && Status != "DRAFT" && ExpiresAt >= DefaultExpiry(now, defaultLifetimeDays))
            throw new BusinessNeedRuleViolation("NEED_DISPLAY_EXTENSION_NOT_NEEDED", true);
        SetExpiry(expiresAt, now, defaultLifetimeDays); Touch(now);
    }
    public void CloseAutomatically(DateTimeOffset now)
    {
        if (!BusinessNeedPolicy.IsDisplayEnded(Status, ExpiresAt, now)) throw new BusinessNeedRuleViolation("NEED_DISPLAY_NOT_ENDED");
        Status = "CLOSED"; Touch(now);
    }
    private void SetExpiry(DateTimeOffset? expiresAt, DateTimeOffset now, int defaultLifetimeDays)
    {
        ValidateExpiry(expiresAt, now);
        ExpiresAt = expiresAt?.ToUniversalTime() ?? (Status == "DRAFT" ? null : DefaultExpiry(now, defaultLifetimeDays));
    }
    private void ValidateExpiry(DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        if (expiresAt.HasValue && expiresAt <= now) throw new BusinessNeedRuleViolation("INVALID_NEED_EXPIRY");
    }
    private static DateTimeOffset DefaultExpiry(DateTimeOffset now, int days)
    {
        if (days is < 1 or > 365) throw new BusinessNeedRuleViolation("INVALID_POST_POLICY");
        return now.ToUniversalTime().AddDays(days);
    }
    private void RequireDisplayNotEnded(DateTimeOffset now)
    {
        if (BusinessNeedPolicy.IsDisplayEnded(Status, ExpiresAt, now)) throw new BusinessNeedRuleViolation("NEED_DISPLAY_ENDED", true);
    }
    public BusinessNeedDetails Details => new(Title, Description, NeedType, Trade);
    private void RequireEditable()
    {
        if (Status is not ("DRAFT" or "ACTIVE" or "PAUSED"))
            throw new BusinessNeedRuleViolation("NEED_TERMINAL_STATE");
    }
    public void CheckVersion(long expectedVersion)
    {
        if (expectedVersion < 0) throw new BusinessNeedRuleViolation("INVALID_EXPECTED_VERSION");
        if (expectedVersion != Version) throw new BusinessNeedRuleViolation("NEED_VERSION_CONFLICT", true);
        if (Version == long.MaxValue) throw new BusinessNeedRuleViolation("NEED_VERSION_EXHAUSTED", true);
    }
    private void SetDetails(BusinessNeedDetails details)
    {
        Title = details.Title.Trim();
        Description = details.Description.Trim();
        NeedType = details.NeedType;
        var trade = (details.Trade ?? new()).Normalize();
        PriceBasis = trade.PriceBasis; Price = trade.Price;
        Quantity = trade.Quantity; UnitId = trade.UnitId; Location = trade.Location;
        RequiredFrom = trade.RequiredFrom; RequiredUntil = trade.RequiredUntil;
    }
    private void ReplaceScopes(Guid[] desired, DateTimeOffset now)
    {
        Scopes.RemoveAll(x => !desired.Contains(x.TenantId));
        foreach (var tenant in desired)
            if (!Scopes.Any(x => x.TenantId == tenant))
                Scopes.Add(new BusinessNeedScope(BusinessNeedId, tenant, now));
    }
    private void RecordFirstActivation(DateTimeOffset now)
    {
        if (Status == "ACTIVE")
            PublishedAt ??= now.ToUniversalTime();
    }
    private void Touch(DateTimeOffset now) { UpdatedAt = now.ToUniversalTime(); Version++; }
}

public sealed class BusinessNeedScope
{
    private BusinessNeedScope() { }
    public BusinessNeedScope(Guid needId, Guid tenantId, DateTimeOffset addedAt)
    {
        BusinessNeedId = needId; TenantId = tenantId; AddedAt = addedAt.ToUniversalTime();
    }
    public Guid BusinessNeedId { get; private set; }
    public Guid TenantId { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }
}

