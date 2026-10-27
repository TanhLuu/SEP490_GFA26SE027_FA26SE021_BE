namespace BizConnect.B2BNetworking.Domain;

public sealed class BusinessNeedRuleViolation(string code, bool conflict = false) : Exception(code)
{
    public bool Conflict { get; } = conflict;
}

public sealed record BusinessNeedDetails(string Title, string Description, string NeedType,
    BusinessNeedTradeDetails? Trade = null);

public static class BusinessNeedPolicy
{
    public static Guid[] Validate(BusinessNeedDetails details, IReadOnlyCollection<Guid> scopes)
    {
        if (string.IsNullOrWhiteSpace(details.Title) || details.Title.Trim().Length > 250 ||
            string.IsNullOrWhiteSpace(details.Description) || details.Description.Trim().Length > 4000 || details.Title.Any(char.IsControl) || details.Description.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) || !DomainEnum.TryParse<NeedType>(details.NeedType, out _))
            throw new BusinessNeedRuleViolation("INVALID_BUSINESS_NEED");
        details.Trade?.Normalize();
        var normalized = scopes.Distinct().Order().ToArray();
        if (normalized.Contains(Guid.Empty) || scopes.Count > 100 ||
            normalized.Length == 0)
            throw new BusinessNeedRuleViolation("INVALID_NEED_SCOPES");
        return normalized;
    }

    // Only active posts shared by active members of an explicit association can be discovered.
    public static bool IsDisplayEnded(BusinessNeedStatus status, DateTimeOffset? expiresAt, DateTimeOffset now) =>
        status is BusinessNeedStatus.ACTIVE or BusinessNeedStatus.PAUSED && expiresAt.HasValue && expiresAt <= now;
    public static BusinessNeedStatus EffectiveStatus(BusinessNeedStatus status, DateTimeOffset? expiresAt, DateTimeOffset now) =>
        IsDisplayEnded(status, expiresAt, now) ? BusinessNeedStatus.CLOSED : status;
    public static bool CanDiscover(BusinessNeedStatus status, bool companyActive, bool matchingScope,
        bool callerMember, bool ownerMember) =>
        status == BusinessNeedStatus.ACTIVE && companyActive && matchingScope && callerMember && ownerMember;

}

public sealed class BusinessNeed
{
    private BusinessNeed() { }
    public Guid BusinessNeedId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid CreatedByAccountId { get; private set; }
    public string Title { get; private set; } = "";
    public string Description { get; private set; } = "";
    public NeedType NeedType { get; private set; }
    public BusinessNeedStatus Status { get; private set; } = BusinessNeedStatus.DRAFT;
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
        DateTimeOffset? expiresAt = null, bool changeExpiry = false)
    {
        CheckVersion(expectedVersion);
        RequireEditable();
        RequireDisplayNotEnded(now);
        if (Status == BusinessNeedStatus.ACTIVE) ValidateDeliveryForPublication(details.Trade ?? Trade, now);
        if (changeExpiry) SetExpiry(expiresAt, now);
        var normalized = BusinessNeedPolicy.Validate(details, scopes);
        SetDetails(details with { Trade = details.Trade ?? Trade });
        ReplaceScopes(normalized, now);
        RecordFirstActivation(now);
        Touch(now);
    }

    public void Activate(long expectedVersion, DateTimeOffset now)
    {
        CheckVersion(expectedVersion);
        if (Status is not (BusinessNeedStatus.DRAFT or BusinessNeedStatus.PAUSED)) throw new BusinessNeedRuleViolation("INVALID_NEED_TRANSITION");
        RequireDisplayNotEnded(now);
        ValidateDeliveryForPublication(Trade, now);
        ValidateExpiry(ExpiresAt, now);
        ExpiresAt ??= DefaultExpiry(now);
        BusinessNeedPolicy.Validate(Details, Scopes.Select(x => x.TenantId).ToArray());
        Status = BusinessNeedStatus.ACTIVE;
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
        if (Status != BusinessNeedStatus.ACTIVE) throw new BusinessNeedRuleViolation("INVALID_NEED_TRANSITION");
        Status = BusinessNeedStatus.PAUSED;
        Touch(now);
    }
    public void Close(long expectedVersion, DateTimeOffset now)
    {
        CheckVersion(expectedVersion);
        RequireEditable();
        Status = BusinessNeedStatus.CLOSED;
        Touch(now);
    }
    public void ChangeExpiry(long expectedVersion, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        CheckVersion(expectedVersion); RequireEditable(); RequireDisplayNotEnded(now);
        if (expiresAt is null && Status != BusinessNeedStatus.DRAFT && ExpiresAt >= DefaultExpiry(now))
            throw new BusinessNeedRuleViolation("NEED_DISPLAY_EXTENSION_NOT_NEEDED", true);
        SetExpiry(expiresAt, now); Touch(now);
    }
    public void CloseAutomatically(DateTimeOffset now)
    {
        if (!BusinessNeedPolicy.IsDisplayEnded(Status, ExpiresAt, now)) throw new BusinessNeedRuleViolation("NEED_DISPLAY_NOT_ENDED");
        Status = BusinessNeedStatus.CLOSED; Touch(now);
    }
    private void SetExpiry(DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        ValidateExpiry(expiresAt, now);
        ExpiresAt = expiresAt?.ToUniversalTime() ?? (Status == BusinessNeedStatus.DRAFT ? null : DefaultExpiry(now));
    }
    private void ValidateExpiry(DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        if (expiresAt.HasValue && expiresAt <= now) throw new BusinessNeedRuleViolation("INVALID_NEED_EXPIRY");
    }
    /// <summary>A published post without a chosen end date is shown for this many days.</summary>
    public const int DefaultLifetimeDays = 30;
    private static DateTimeOffset DefaultExpiry(DateTimeOffset now) => now.ToUniversalTime().AddDays(DefaultLifetimeDays);
    private void RequireDisplayNotEnded(DateTimeOffset now)
    {
        if (BusinessNeedPolicy.IsDisplayEnded(Status, ExpiresAt, now)) throw new BusinessNeedRuleViolation("NEED_DISPLAY_ENDED", true);
    }
    public BusinessNeedDetails Details => new(Title, Description, NeedType.ToString(), Trade);
    private void RequireEditable()
    {
        if (Status is not (BusinessNeedStatus.DRAFT or BusinessNeedStatus.ACTIVE or BusinessNeedStatus.PAUSED))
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
        NeedType = DomainEnum.TryParse<NeedType>(details.NeedType, out var needType) ? needType : throw new BusinessNeedRuleViolation("INVALID_BUSINESS_NEED");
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
        if (Status == BusinessNeedStatus.ACTIVE)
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

