using BizConnect.InsightsAudit.Domain;
using MediatR;

namespace BizConnect.InsightsAudit.Application;

public sealed record SignalWeightView(string Code, decimal Weight, decimal Cap);
public sealed record EngagementPolicyView(Guid? TenantId, bool Inherited, int WindowDays, decimal BaseScore, decimal LowThreshold,
    decimal MediumThreshold, int ExpiringWithinDays, bool AutoAnalysisEnabled, int AnalysisIntervalHours, bool NotifyOnHighRisk,
    long Version, DateTimeOffset UpdatedAt, IReadOnlyList<SignalWeightView> Weights);
public sealed record EngagementPolicyInput(long? ExpectedVersion, int WindowDays, decimal BaseScore, decimal LowThreshold,
    decimal MediumThreshold, int ExpiringWithinDays, bool AutoAnalysisEnabled, int AnalysisIntervalHours, bool NotifyOnHighRisk,
    IReadOnlyList<SignalWeightView> Weights);
public sealed record SignalDefinitionView(string Code, string Name, string? Description, string SourceService, string Direction,
    string Status, int DisplayOrder, long Version);
public sealed record SignalDefinitionInput(long? ExpectedVersion, string Name, string? Description, string SourceService,
    string Direction, string Status, int DisplayOrder);

/// <summary>The policy actually applied to a tenant: its override, else the platform default, limited to active signals with weight.</summary>
public sealed record EffectiveSignal(string Code, string Name, string SourceService, string Direction, decimal Weight, decimal Cap);
public sealed record EffectivePolicy(Guid? OwnerTenantId, long Version, int WindowDays, decimal BaseScore, decimal LowThreshold,
    decimal MediumThreshold, int ExpiringWithinDays, bool AutoAnalysisEnabled, int AnalysisIntervalHours, bool NotifyOnHighRisk,
    IReadOnlyList<EffectiveSignal> Signals)
{
    public string PolicyVersion => "activity-v3:" + (OwnerTenantId is null ? "platform:" : "tenant:") + Version;
}

public interface IEngagementPolicyStore
{
    Task<IReadOnlyList<SignalDefinitionView>> SignalsAsync(CancellationToken ct);
    Task<SignalDefinitionView> SaveSignalAsync(string code, SignalDefinitionInput input, CancellationToken ct);
    /// <summary>The tenant's override, or the platform default marked Inherited. Null tenant = platform default.</summary>
    Task<EngagementPolicyView> PolicyAsync(Guid? tenant, CancellationToken ct);
    Task<EngagementPolicyView> SavePolicyAsync(Guid? tenant, EngagementPolicyInput input, Guid actor, CancellationToken ct);
    Task<EngagementPolicyView> ResetPolicyAsync(Guid tenant, long expectedVersion, CancellationToken ct);
    Task<EffectivePolicy> EffectiveAsync(Guid tenant, CancellationToken ct);
}

public static class EngagementPolicyRules
{
    public const int MaxSignals = 5;
    public static readonly IReadOnlyDictionary<string, string> Supported = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["OWNER_SIGNED_IN"] = "iam-service", ["EVENTS_ATTENDED"] = "community-event-service",
        ["COMMUNITY_PARTICIPATIONS"] = "community-event-service", ["B2B_POSTS_PUBLISHED"] = "b2b-networking-service",
        ["B2B_CONNECTIONS_MADE"] = "b2b-networking-service"
    };
    public static void Validate(EngagementPolicyInput p)
    {
        ReportingRules.Require(p.WindowDays == 30, "POLICY_WINDOW_INVALID");
        ReportingRules.Require(p.ExpiringWithinDays is >= 0 and <= 366, "POLICY_EXPIRING_WINDOW_INVALID");
        ReportingRules.Require(p.BaseScore == 0 && p.LowThreshold is >= 0 and <= 100 && p.MediumThreshold >= 0 &&
            p.MediumThreshold <= p.LowThreshold, "POLICY_THRESHOLDS_INVALID");
        ReportingRules.Require(p.AnalysisIntervalHours is >= 1 and <= 8760, "POLICY_INTERVAL_INVALID");
        ReportingRules.Require(p.Weights is { Count: > 0 and <= MaxSignals } && p.Weights.Select(x => x.Code).Distinct(StringComparer.Ordinal).Count() == p.Weights.Count,
            "POLICY_WEIGHTS_INVALID");
        ReportingRules.Require(p.Weights.All(x => Supported.ContainsKey(x.Code) && x.Weight is >= 0 and <= 100 && x.Cap is >= 1 and <= 1000000 && x.Cap == decimal.Truncate(x.Cap)) && p.Weights.Any(x => x.Weight > 0),
            "POLICY_WEIGHTS_INVALID");
        ReportingRules.Require(p.Weights.All(x => x.Weight == decimal.Round(x.Weight, 2) && x.Cap == decimal.Round(x.Cap, 2) &&
            p.BaseScore == decimal.Round(p.BaseScore, 2)), "POLICY_PRECISION_INVALID");
    }
    public static void Validate(string code, SignalDefinitionInput s, IReadOnlyCollection<string> sources)
    {
        ReportingRules.Require(System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Z][A-Z0-9_]{1,63}$"), "SIGNAL_CODE_INVALID");
        ReportingRules.Require(!string.IsNullOrWhiteSpace(s.Name) && s.Name.Trim().Length <= 80 && !s.Name.Any(char.IsControl), "SIGNAL_NAME_INVALID");
        ReportingRules.Require(s.Description is null || s.Description.Length <= 500 && !s.Description.Any(c => char.IsControl(c) && c is not '\n'), "SIGNAL_DESCRIPTION_INVALID");
        ReportingRules.Require(Supported.TryGetValue(code, out var owner) && owner == s.SourceService && sources.Contains(s.SourceService), "SIGNAL_SOURCE_INVALID");
        ReportingRules.Require(s.Direction == "POSITIVE" && s.Status is "ACTIVE" or "INACTIVE" && s.DisplayOrder is >= 0 and <= 100000, "SIGNAL_INVALID");
    }
}

public sealed record GetSignalDefinitions : IRequest<IReadOnlyList<SignalDefinitionView>>;
public sealed record SaveSignalDefinition(string Code, SignalDefinitionInput Input) : IRequest<SignalDefinitionView>;
public sealed record GetEngagementPolicy(Guid? TenantId) : IRequest<EngagementPolicyView>;
public sealed record SaveEngagementPolicy(Guid? TenantId, EngagementPolicyInput Input) : IRequest<EngagementPolicyView>;
public sealed record ResetEngagementPolicy(Guid TenantId, long ExpectedVersion) : IRequest<EngagementPolicyView>;

public sealed class EngagementPolicyService(ICurrentActor actor, IEngagementPolicyStore store, IEngagementSignalSources sources) :
    IRequestHandler<GetSignalDefinitions, IReadOnlyList<SignalDefinitionView>>, IRequestHandler<SaveSignalDefinition, SignalDefinitionView>,
    IRequestHandler<GetEngagementPolicy, EngagementPolicyView>, IRequestHandler<SaveEngagementPolicy, EngagementPolicyView>,
    IRequestHandler<ResetEngagementPolicy, EngagementPolicyView>
{
    private Guid SuperAdmin()
    {
        ReportingRules.Require(actor.AccountId is not null, "UNAUTHORIZED", 401);
        ReportingRules.Require(actor.Role == "SUPER_ADMIN", "FORBIDDEN", 403);
        return actor.AccountId!.Value;
    }
    // Reading: anyone allowed to read the tenant's engagement report. Changing: that association's administrator (or SA).
    private Guid Reader(Guid? tenant) => tenant is null ? SuperAdmin() : ReportingService.RequireAuthorization(actor, tenant, "INSIGHTS_REPORT_READ");
    private Guid Manager(Guid? tenant)
    {
        var id = Reader(tenant);
        ReportingRules.Require(tenant is null || actor.Role is "SUPER_ADMIN" or "ASSOCIATION_ADMIN", "FORBIDDEN", 403);
        return id;
    }

    public Task<IReadOnlyList<SignalDefinitionView>> Handle(GetSignalDefinitions request, CancellationToken ct)
    {
        ReportingRules.Require(actor.AccountId is not null, "UNAUTHORIZED", 401);
        ReportingRules.Require(actor.Role == "SUPER_ADMIN" || actor.TenantId is not null && actor.Permissions.Contains("INSIGHTS_REPORT_READ"), "FORBIDDEN", 403);
        return store.SignalsAsync(ct);
    }
    public Task<SignalDefinitionView> Handle(SaveSignalDefinition request, CancellationToken ct)
    {
        SuperAdmin();
        EngagementPolicyRules.Validate(request.Code, request.Input, sources.Sources);
        return store.SaveSignalAsync(request.Code, request.Input with { Name = request.Input.Name.Trim(), Description = request.Input.Description?.Trim() },
            ct);
    }
    public Task<EngagementPolicyView> Handle(GetEngagementPolicy request, CancellationToken ct)
    {
        ReportingRules.Require(request.TenantId != Guid.Empty, "INVALID_TENANT");
        Reader(request.TenantId);
        return store.PolicyAsync(request.TenantId, ct);
    }
    public Task<EngagementPolicyView> Handle(SaveEngagementPolicy request, CancellationToken ct)
    {
        ReportingRules.Require(request.TenantId != Guid.Empty, "INVALID_TENANT");
        var id = Manager(request.TenantId);
        EngagementPolicyRules.Validate(request.Input);
        return store.SavePolicyAsync(request.TenantId, request.Input, id, ct);
    }
    public Task<EngagementPolicyView> Handle(ResetEngagementPolicy request, CancellationToken ct)
    {
        ReportingRules.Require(request.TenantId != Guid.Empty, "INVALID_TENANT");
        Manager(request.TenantId);
        return store.ResetPolicyAsync(request.TenantId, request.ExpectedVersion, ct);
    }
}

/// <summary>Owner services that expose engagement signals; defined by Infrastructure configuration of the source endpoints.</summary>
public interface IEngagementSignalSources { IReadOnlyCollection<string> Sources { get; } }
