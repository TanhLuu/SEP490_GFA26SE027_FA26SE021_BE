namespace BizConnect.B2BNetworking.Domain;

public sealed class BusinessNeedRuleViolation(string code, bool conflict = false) : Exception(code)
{
    public bool Conflict { get; } = conflict;
}

public sealed record BusinessNeedDetails(string Title, string Description, string NeedType, string Visibility,
    DateTimeOffset? ValidFrom = null, DateTimeOffset? ValidUntil = null);

public static class BusinessNeedPolicy
{
    public static readonly IReadOnlySet<string> NeedTypes = new HashSet<string>(StringComparer.Ordinal)
        { "BUY", "SELL" };
    public static readonly IReadOnlySet<string> Visibilities = new HashSet<string>(StringComparer.Ordinal)
        { "PRIVATE", "ASSOCIATION_SCOPED", "CROSS_ASSOCIATION_OPT_IN", "PUBLIC" };
    public static readonly IReadOnlySet<string> Statuses = new HashSet<string>(StringComparer.Ordinal)
        { "DRAFT", "ACTIVE", "PAUSED", "CLOSED", "EXPIRED" };

    public static Guid[] Validate(BusinessNeedDetails details, IReadOnlyCollection<Guid> scopes)
    {
        if (string.IsNullOrWhiteSpace(details.Title) || details.Title.Trim().Length > 250 ||
            string.IsNullOrWhiteSpace(details.Description) || !NeedTypes.Contains(details.NeedType) ||
            !Visibilities.Contains(details.Visibility))
            throw new BusinessNeedRuleViolation("INVALID_BUSINESS_NEED");
        if (details.ValidFrom.HasValue && details.ValidUntil.HasValue && details.ValidFrom >= details.ValidUntil)
            throw new BusinessNeedRuleViolation("INVALID_NEED_VALIDITY_WINDOW");
        var normalized = scopes.Distinct().Order().ToArray();
        if (normalized.Contains(Guid.Empty) || scopes.Count > 100 ||
            (details.Visibility is "ASSOCIATION_SCOPED" or "CROSS_ASSOCIATION_OPT_IN" && normalized.Length == 0))
            throw new BusinessNeedRuleViolation("INVALID_NEED_SCOPES");
        return normalized;
    }

    public static bool IsEffective(DateTimeOffset? from, DateTimeOffset? until, DateTimeOffset now) =>
        (!from.HasValue || from <= now) && (!until.HasValue || now < until);

    // Normal discovery never includes PRIVATE, including the owner's private need.
    public static bool CanDiscover(string status, string visibility, bool companyActive, bool matchingScope,
        bool callerMember, bool ownerMember, DateTimeOffset? from, DateTimeOffset? until, DateTimeOffset now) =>
        status == "ACTIVE" && companyActive && matchingScope && callerMember && ownerMember &&
        visibility is "ASSOCIATION_SCOPED" or "CROSS_ASSOCIATION_OPT_IN" or "PUBLIC" &&
        IsEffective(from, until, now);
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
    public string Visibility { get; private set; } = "";
    public string Status { get; private set; } = "DRAFT";
    public DateTimeOffset? ValidFrom { get; private set; }
    public DateTimeOffset? ValidUntil { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public long Version { get; private set; }
    public List<BusinessNeedScope> Scopes { get; private set; } = [];

    public static BusinessNeed Create(Guid companyId, Guid accountId, BusinessNeedDetails details,
        IReadOnlyCollection<Guid> scopes, DateTimeOffset now)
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
        need.SetDetails(details);
        need.ReplaceScopes(normalized, now);
        return need;
    }

    public void Update(BusinessNeedDetails details, IReadOnlyCollection<Guid> scopes, long expectedVersion, DateTimeOffset now)
    {
        CheckVersion(expectedVersion);
        RequireEditable();
        var normalized = BusinessNeedPolicy.Validate(details, scopes);
        SetDetails(details);
        ReplaceScopes(normalized, now);
        RecordFirstPublicActivation(now);
        Touch(now);
    }

    public void Activate(long expectedVersion, DateTimeOffset now)
    {
        CheckVersion(expectedVersion);
        if (Status is not ("DRAFT" or "PAUSED")) throw new BusinessNeedRuleViolation("INVALID_NEED_TRANSITION");
        BusinessNeedPolicy.Validate(Details, Scopes.Select(x => x.TenantId).ToArray());
        if (ValidUntil.HasValue && ValidUntil <= now) throw new BusinessNeedRuleViolation("NEED_VALIDITY_ELAPSED");
        Status = "ACTIVE";
        RecordFirstPublicActivation(now);
        Touch(now);
    }
    public void Pause(long expectedVersion, DateTimeOffset now)
    {
        CheckVersion(expectedVersion);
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
    public BusinessNeedDetails Details => new(Title, Description, NeedType, Visibility, ValidFrom, ValidUntil);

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
        Visibility = details.Visibility;
        ValidFrom = details.ValidFrom?.ToUniversalTime();
        ValidUntil = details.ValidUntil?.ToUniversalTime();
    }
    private void ReplaceScopes(Guid[] desired, DateTimeOffset now)
    {
        Scopes.RemoveAll(x => !desired.Contains(x.TenantId));
        foreach (var tenant in desired)
            if (!Scopes.Any(x => x.TenantId == tenant))
                Scopes.Add(new BusinessNeedScope(BusinessNeedId, tenant, now));
    }
    private void RecordFirstPublicActivation(DateTimeOffset now)
    {
        if (Status == "ACTIVE" && Visibility is "PUBLIC" or "ASSOCIATION_SCOPED" or "CROSS_ASSOCIATION_OPT_IN")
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

