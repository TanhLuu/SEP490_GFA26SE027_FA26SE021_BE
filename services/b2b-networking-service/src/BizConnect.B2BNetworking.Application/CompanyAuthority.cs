using MediatR;
namespace BizConnect.B2BNetworking.Application;
public interface ICompanyAuthority
{
    Task<bool> RefreshAsync(Guid company, CancellationToken ct);
    Task RefreshDirectoryAsync(CancellationToken ct);
}
// Every public CQRS mutation passes this boundary before entering a local transaction.
// Identity remains IAM-owned; company state and projection payloads remain Company-owned.
public sealed class CompanyAuthorityBehavior<TRequest, TResponse>(ICurrentActor actor, ICompanyAuthority source)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var type = typeof(TRequest);
        if (type.Namespace is null || !type.Namespace.StartsWith("BizConnect.B2BNetworking.Application", StringComparison.Ordinal) ||
            type.Name.Contains("Projection", StringComparison.Ordinal)) return await next();
        var mutation = type.Name.EndsWith("Command", StringComparison.Ordinal);
        var directory = type.Name is "SearchCompaniesQuery" or "GetCompanyDirectoryProfileQuery" or "SearchBusinessNeedsQuery" ||
            type.Name == "GetBusinessNeedQuery" && type.GetProperty("OwnerCompanyId")?.GetValue(request) is null || type.Namespace.EndsWith(".Matching", StringComparison.Ordinal);
        if (actor.CompanyId is { } own)
        {
            if ((type.Name != "SearchBusinessNeedsQuery" && type.Namespace != "BizConnect.B2BNetworking.Application" && type.GetProperty("CompanyId")?.GetValue(request) is Guid requested && requested != own) ||
                type.GetProperty("OwnerCompanyId")?.GetValue(request) is Guid owner && owner != own)
                throw new RequestFailure(403, "COMPANY_CONTEXT_MISMATCH");
            var active = await source.RefreshAsync(own, ct);
            if ((mutation || directory) && !active) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
        }
        if (directory) await source.RefreshDirectoryAsync(ct);
        if (request is Opportunities.InviteCompanyToOpportunityCommand invitation &&
            !await source.RefreshAsync(invitation.CompanyId, ct)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
        if (mutation)
            foreach (var property in new[] { "FromCompanyId", "ToCompanyId", "TargetCompanyId" })
                if (type.GetProperty(property)?.GetValue(request) is Guid company && company != actor.CompanyId)
                    if (!await source.RefreshAsync(company, ct)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
        return await next();
    }
}
public sealed record CompanySnapshotIndustry(Guid IndustryId, string IndustryName, bool IsPrimary);
public sealed record CompanySnapshotCapability(Guid CapabilityId, string Name, string Description, string VisibilityLevel, string Status);
public sealed record CompanySnapshotMembership(Guid MembershipId, Guid TenantId, Guid TierId, string Status, long SourceVersion, DateTimeOffset UpdatedAt);
public sealed record CompanySnapshot(Guid CompanyId, string DisplayName, string? Description, string? LogoObjectKey,
    string ProfileVisibility, string Status, long SourceVersion, DateTimeOffset UpdatedAt,
    IReadOnlyList<CompanySnapshotIndustry> Industries, IReadOnlyList<CompanySnapshotCapability> Capabilities, IReadOnlyList<CompanySnapshotMembership> Memberships);
