using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Common;

public interface ICurrentActor
{
    Guid? AccountId { get; }
    string? IpAddress => null;
    Guid? TenantId { get; }
    string? Role { get; }
    IReadOnlySet<string> Permissions { get; }
}

public sealed record PageResult<T>(IReadOnlyList<T> Items, int Page, int Size, int Total,
    Features.Audit.AuditSynchronization? Synchronization = null);

/// <summary>Package capability of the association's current platform subscription.</summary>
public interface IInsightsPackagePolicy { Task RequireAsync(Guid tenant, string code, CancellationToken ct); }

public static class InsightsAuthorization
{
    /// <summary>Signed-in Super Admin, Association Admin or custom role of the tenant holding the permission; returns the account.</summary>
    public static Guid Require(ICurrentActor actor, Guid? tenant, string permission)
    {
        ReportingRules.Require(actor.AccountId is not null,"UNAUTHORIZED",InsightsFailureKind.Unauthenticated);
        ReportingRules.Require(actor.Role is "SUPER_ADMIN" or "ASSOCIATION_ADMIN" or "CUSTOM","FORBIDDEN",InsightsFailureKind.Forbidden);
        ReportingRules.Require(actor.Role == "SUPER_ADMIN" || tenant is not null && tenant != Guid.Empty && actor.TenantId == tenant,"FORBIDDEN",InsightsFailureKind.Forbidden);
        ReportingRules.Require(actor.Permissions.Contains(permission),"FORBIDDEN",InsightsFailureKind.Forbidden);
        return actor.AccountId!.Value;
    }

    /// <summary>Platform settings (the classification schedule): a signed-in Super Admin only.</summary>
    public static Guid RequireSuperAdmin(ICurrentActor actor)
    {
        ReportingRules.Require(actor.AccountId is not null,"UNAUTHORIZED",InsightsFailureKind.Unauthenticated);
        ReportingRules.Require(actor.Role=="SUPER_ADMIN","FORBIDDEN",InsightsFailureKind.Forbidden);
        return actor.AccountId!.Value;
    }

    /// <summary>Member support is association work: Super Admin may read reports but never member engagement.</summary>
    public static Guid RequireMemberSupport(ICurrentActor actor, Guid tenant)
    {
        var account = Require(actor, tenant, "INSIGHTS_REPORT_READ");
        ReportingRules.Require(actor.Role is "ASSOCIATION_ADMIN" or "CUSTOM", "FORBIDDEN", InsightsFailureKind.Forbidden);
        return account;
    }

    /// <summary>Payment reports need the financial permission; other families need report read.</summary>
    public static string ReportPermission(string code) => code == "PAYMENT" ? "INSIGHTS_FINANCIAL_READ" : "INSIGHTS_REPORT_READ";
}
