using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete;
using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustrySave;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Behaviors;

/// <summary>One administrative change for the audit log; TenantId is null for platform-wide records.</summary>
public sealed record AdminActivityEntry(string Action, string ResourceType, Guid? ResourceId, Guid? TenantId);

/// <summary>The administrative commands recorded in the audit log once they succeed.</summary>
public static class AdminActivityRules
{
    public static AdminActivityEntry? Describe(object request, object? response) => request switch
    {
        IndustrySaveCommand c => new(c.id is null ? "Industry_CREATED" : "Industry_UPDATED", "Industry",
            (response as IndustryCatalogView)?.IndustryId ?? c.id, null),
        IndustryDeleteCommand c => new("Industry_DELETED", "Industry", c.id, null),
        SavePackageCommand c => new(c.PackageId is null ? "MembershipPackage_CREATED" : "MembershipPackage_UPDATED", "MembershipPackage",
            (response as MembershipPackageView)?.PackageId ?? c.PackageId, c.TenantId),
        SetPackageActiveCommand c => new(c.Active ? "MembershipPackage_ACTIVATED" : "MembershipPackage_DEACTIVATED", "MembershipPackage",
            c.PackageId, c.TenantId),
        _ => null
    };
}

/// <summary>Records a successful administrative command; a failed one throws before it is recorded.</summary>
public sealed class AdminActivityBehavior<TRequest, TResponse>(IAdminActivityLog log) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var response = await next();
        if (AdminActivityRules.Describe(request, response) is { } entry)
            await log.RecordAsync(entry.Action, entry.ResourceType, entry.ResourceId, entry.TenantId, cancellationToken);
        return response;
    }
}
