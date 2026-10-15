using MediatR;
namespace BizConnect.CompanyMembership.Application.Insights;
/// <summary>Membership eligibility and renewal are separate from activity points.</summary>
public sealed record EngagementSignals(Guid TenantId,Guid CompanyId,DateTimeOffset WindowStart,DateTimeOffset WindowEnd,DateTimeOffset CapturedAt,IReadOnlyDictionary<string,decimal> Signals,Guid? MembershipId=null,IReadOnlyDictionary<string,bool>? Availability=null,MembershipRenewal? Renewal=null,IReadOnlyList<EngagementMembershipPeriod>? MembershipPeriods=null);
public sealed record MembershipRenewal(string Status,DateTimeOffset? EndsAt,bool Renewed);
public sealed record EngagementMembershipPeriod(DateTimeOffset Start,DateTimeOffset End,Guid PackageId);
public interface IEngagementSignalReader { Task<EngagementSignals> ReadAsync(ReadEngagementSignals request,CancellationToken ct); }
public sealed record ReadEngagementSignals(Guid Tenant,Guid Company,DateTimeOffset Start,DateTimeOffset End,int ExpiringWithinDays=30):IRequest<EngagementSignals>;
public sealed class EngagementSignalsHandler(IEngagementSignalReader reader):IRequestHandler<ReadEngagementSignals,EngagementSignals>{
 public Task<EngagementSignals> Handle(ReadEngagementSignals r,CancellationToken ct)=>reader.ReadAsync(r,ct);
}
public sealed record EngagementMember(Guid TenantId,Guid CompanyId,Guid MembershipId);
public sealed record EngagementMemberPage(IReadOnlyList<EngagementMember> Items,Guid? Next);
/// <summary>Active or expired memberships with paid term history, keyset-paged by membership id; tenant null = platform scope.</summary>
public interface IEngagementMemberReader { Task<EngagementMemberPage> ActiveAsync(Guid? tenant,Guid? after,int size,CancellationToken ct); }
public sealed record ReadEngagementMembers(Guid? Tenant,Guid? After,int Size):IRequest<EngagementMemberPage>;
public sealed class EngagementMembersHandler(IEngagementMemberReader reader):IRequestHandler<ReadEngagementMembers,EngagementMemberPage>{
 public Task<EngagementMemberPage> Handle(ReadEngagementMembers r,CancellationToken ct)=>reader.ActiveAsync(r.Tenant,r.After,r.Size,ct);
}
