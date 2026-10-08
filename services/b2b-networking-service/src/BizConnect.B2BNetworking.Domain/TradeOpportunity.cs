namespace BizConnect.B2BNetworking.Domain;

public sealed class OpportunityRuleViolation(string code, bool conflict = false) : Exception(code)
{
    public bool Conflict { get; } = conflict;
}
public sealed record RequirementDetails(string RequirementType, string RequirementText, bool IsMandatory = false);
public sealed record TradeOpportunityDetails(string Title, string Description, string SourceType,
    string? ExternalPartyName, string Visibility, DateTimeOffset? ValidUntil = null);

public static class TradeOpportunityPolicy
{
    public static readonly IReadOnlySet<string> SourceTypes = new HashSet<string> { "EXTERNAL_BUYER", "TRADE_FAIR", "PARTNER_ORG", "OTHER" };
    public static readonly IReadOnlySet<string> Visibilities = new HashSet<string> { "INVITED_ONLY", "MEMBERS_ONLY" };
    public static readonly IReadOnlySet<string> Statuses = new HashSet<string> { "DRAFT", "OPEN", "CLOSED", "CANCELLED", "EXPIRED" };
    public static readonly IReadOnlySet<string> RequirementTypes = new HashSet<string> { "INDUSTRY", "CAPABILITY", "MARKET", "CERTIFICATION", "OTHER" };
    public static readonly IReadOnlySet<string> SavedObjectTypes = new HashSet<string> { "BUSINESS_NEED", "TRADE_OPPORTUNITY" };

    public static string Text(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Trim().Length > max ||
            text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new OpportunityRuleViolation("INVALID_OPPORTUNITY_TEXT");
        return text.Trim();
    }
    public static TradeOpportunityDetails Validate(TradeOpportunityDetails details, DateTimeOffset now)
    {
        if (!SourceTypes.Contains(details.SourceType) || !Visibilities.Contains(details.Visibility))
            throw new OpportunityRuleViolation("INVALID_TRADE_OPPORTUNITY");
        if (details.ValidUntil.HasValue && details.ValidUntil <= now)
            throw new OpportunityRuleViolation("INVALID_OPPORTUNITY_VALIDITY");
        return details with
        {
            Title = Text(details.Title, 250),
            Description = Text(details.Description, 20_000),
            ExternalPartyName = string.IsNullOrWhiteSpace(details.ExternalPartyName) ? null : Text(details.ExternalPartyName, 255),
            ValidUntil = details.ValidUntil?.ToUniversalTime()
        };
    }
    public static RequirementDetails[] Requirements(IReadOnlyCollection<RequirementDetails> requirements)
    {
        if (requirements.Count > 100) throw new OpportunityRuleViolation("INVALID_OPPORTUNITY_REQUIREMENTS");
        return requirements.Select(x =>
        {
            if (!RequirementTypes.Contains(x.RequirementType)) throw new OpportunityRuleViolation("INVALID_REQUIREMENT_TYPE");
            return x with { RequirementText = Text(x.RequirementText, 10_000) };
        }).Distinct().ToArray();
    }
    public static bool IsAvailable(string status, DateTimeOffset? until, DateTimeOffset now) =>
        status == "OPEN" && (!until.HasValue || now < until);
    public static bool CanDiscover(string status, string visibility, DateTimeOffset? until, DateTimeOffset now,
        bool sameTenant, bool activeCompany, bool activeMembership, string? invitationStatus) =>
        IsAvailable(status, until, now) && sameTenant && activeCompany && activeMembership &&
        (visibility == "MEMBERS_ONLY" || visibility == "INVITED_ONLY" && invitationStatus is "PENDING" or "ACCEPTED");
}

public sealed class TradeOpportunity
{
    private TradeOpportunity() { }
    public Guid TradeOpportunityId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid CreatedByAccountId { get; private set; }
    public string Title { get; private set; } = "";
    public string Description { get; private set; } = "";
    public string SourceType { get; private set; } = "";
    public string? ExternalPartyName { get; private set; }
    public string Visibility { get; private set; } = "";
    public string Status { get; private set; } = "DRAFT";
    public DateTimeOffset? ValidUntil { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public List<TradeOpportunityRequirement> Requirements { get; private set; } = [];
    public TradeOpportunityDetails Details => new(Title, Description, SourceType, ExternalPartyName, Visibility, ValidUntil);

    public static TradeOpportunity Create(Guid tenantId, Guid accountId, TradeOpportunityDetails details,
        IReadOnlyCollection<RequirementDetails> requirements, DateTimeOffset now)
    {
        if (tenantId == Guid.Empty || accountId == Guid.Empty) throw new OpportunityRuleViolation("INVALID_OPPORTUNITY_OWNER");
        var cleaned = TradeOpportunityPolicy.Validate(details, now);
        var normalized = TradeOpportunityPolicy.Requirements(requirements);
        var opportunity = new TradeOpportunity
        {
            TradeOpportunityId = Guid.NewGuid(),
            TenantId = tenantId,
            CreatedByAccountId = accountId,
            CreatedAt = now.ToUniversalTime(),
            UpdatedAt = now.ToUniversalTime()
        };
        opportunity.SetDetails(cleaned);
        opportunity.ReplaceRequirements(normalized);
        return opportunity;
    }
    public void Update(TradeOpportunityDetails details, IReadOnlyCollection<RequirementDetails> requirements, DateTimeOffset now)
    {
        if (Status is not ("DRAFT" or "OPEN")) throw new OpportunityRuleViolation("OPPORTUNITY_TERMINAL_STATE");
        var cleaned = TradeOpportunityPolicy.Validate(details, now);
        var normalized = TradeOpportunityPolicy.Requirements(requirements);
        SetDetails(cleaned); ReplaceRequirements(normalized); UpdatedAt = now.ToUniversalTime();
    }
    public void Open(DateTimeOffset now)
    {
        if (Status != "DRAFT") throw new OpportunityRuleViolation("INVALID_OPPORTUNITY_TRANSITION");
        TradeOpportunityPolicy.Validate(Details, now);
        TradeOpportunityPolicy.Requirements(Requirements.Select(x => x.Details).ToArray());
        Status = "OPEN"; UpdatedAt = now.ToUniversalTime();
    }
    public void Close(DateTimeOffset now)
    {
        if (Status != "OPEN") throw new OpportunityRuleViolation("INVALID_OPPORTUNITY_TRANSITION");
        Status = "CLOSED"; UpdatedAt = now.ToUniversalTime();
    }
    public void Cancel(DateTimeOffset now)
    {
        if (Status is not ("DRAFT" or "OPEN")) throw new OpportunityRuleViolation("INVALID_OPPORTUNITY_TRANSITION");
        Status = "CANCELLED"; UpdatedAt = now.ToUniversalTime();
    }
    private void SetDetails(TradeOpportunityDetails details)
    {
        Title = details.Title; Description = details.Description; SourceType = details.SourceType;
        ExternalPartyName = details.ExternalPartyName; Visibility = details.Visibility; ValidUntil = details.ValidUntil;
    }
    private void ReplaceRequirements(RequirementDetails[] desired)
    {
        Requirements.RemoveAll(x => !desired.Contains(x.Details));
        foreach (var requirement in desired)
            if (!Requirements.Any(x => x.Details == requirement))
                Requirements.Add(new TradeOpportunityRequirement(TradeOpportunityId, requirement));
    }
}

public sealed class TradeOpportunityRequirement
{
    private TradeOpportunityRequirement() { }
    public TradeOpportunityRequirement(Guid opportunityId, RequirementDetails details)
    {
        RequirementId = Guid.NewGuid(); TradeOpportunityId = opportunityId;
        RequirementType = details.RequirementType; RequirementText = details.RequirementText; IsMandatory = details.IsMandatory;
    }
    public Guid RequirementId { get; private set; }
    public Guid TradeOpportunityId { get; private set; }
    public string RequirementType { get; private set; } = "";
    public string RequirementText { get; private set; } = "";
    public bool IsMandatory { get; private set; }
    public RequirementDetails Details => new(RequirementType, RequirementText, IsMandatory);
}

public sealed class OpportunityInvitation
{
    private OpportunityInvitation() { }
    public Guid OpportunityInvitationId { get; private set; }
    public Guid TradeOpportunityId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid InvitedByAccountId { get; private set; }
    public string Status { get; private set; } = "PENDING";
    public DateTimeOffset InvitedAt { get; private set; }
    public DateTimeOffset? RespondedAt { get; private set; }
    public static OpportunityInvitation Create(Guid opportunityId, Guid companyId, Guid accountId, DateTimeOffset now)
    {
        if (opportunityId == Guid.Empty || companyId == Guid.Empty || accountId == Guid.Empty)
            throw new OpportunityRuleViolation("INVALID_INVITATION");
        return new OpportunityInvitation
        {
            OpportunityInvitationId = Guid.NewGuid(),
            TradeOpportunityId = opportunityId,
            CompanyId = companyId,
            InvitedByAccountId = accountId,
            InvitedAt = now.ToUniversalTime()
        };
    }
    public void Respond(Guid actorCompanyId, bool accept, DateTimeOffset now)
    {
        if (actorCompanyId != CompanyId) throw new OpportunityRuleViolation("INVITED_COMPANY_REQUIRED");
        if (Status != "PENDING") throw new OpportunityRuleViolation("INVITATION_STATE_CONFLICT", true);
        Status = accept ? "ACCEPTED" : "DECLINED"; RespondedAt = now.ToUniversalTime();
    }
    public void Cancel()
    {
        if (Status != "PENDING") throw new OpportunityRuleViolation("INVITATION_STATE_CONFLICT", true);
        Status = "CANCELLED";
    }
}

public sealed class SavedOpportunity
{
    private SavedOpportunity() { }
    public Guid SavedOpportunityId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid CompanyId { get; private set; }
    public string ObjectType { get; private set; } = "";
    public Guid ObjectId { get; private set; }
    public DateTimeOffset SavedAt { get; private set; }
    public static SavedOpportunity Create(Guid accountId, Guid companyId, string objectType, Guid objectId, DateTimeOffset now)
    {
        if (accountId == Guid.Empty || companyId == Guid.Empty || objectId == Guid.Empty ||
            !TradeOpportunityPolicy.SavedObjectTypes.Contains(objectType))
            throw new OpportunityRuleViolation("INVALID_SAVED_OBJECT");
        return new SavedOpportunity
        {
            SavedOpportunityId = Guid.NewGuid(),
            AccountId = accountId,
            CompanyId = companyId,
            ObjectType = objectType,
            ObjectId = objectId,
            SavedAt = now.ToUniversalTime()
        };
    }
}

