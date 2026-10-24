namespace BizConnect.InsightsAudit.Application;

public sealed record EngagementMember(Guid TenantId, Guid CompanyId, Guid MembershipId);
public sealed record EngagementMemberPage(IReadOnlyList<EngagementMember> Items, Guid? Next);
public interface IEngagementTenantMembers { Task<IReadOnlyList<EngagementMember>> InTenantAsync(Guid tenant,CancellationToken ct); }
