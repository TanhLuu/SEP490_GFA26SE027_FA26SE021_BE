using MediatR;
namespace BizConnect.CommunityEvent.Application.Insights;
/// <summary>Distinct participation only; weights and caps belong to Insights.</summary>
public sealed record EngagementSignals(Guid TenantId,Guid CompanyId,DateTimeOffset WindowStart,DateTimeOffset WindowEnd,DateTimeOffset CapturedAt,IReadOnlyDictionary<string,decimal> Signals,Guid? MembershipId=null,IReadOnlyDictionary<string,bool>? Availability=null,IReadOnlyDictionary<string,decimal>? OpportunityCounts=null);
public sealed record EngagementMembershipPeriod(DateTimeOffset Start,DateTimeOffset End,Guid PackageId);
public interface IEngagementSignalReader { Task<EngagementSignals> ReadAsync(ReadEngagementSignals request,CancellationToken ct); }
// Membership and purchased packages are resolved by Insights from Company's scoped private projection first.
public sealed record ReadEngagementSignals(Guid Tenant,Guid Company,DateTimeOffset Start,DateTimeOffset End,Guid? MembershipId=null,IReadOnlyList<EngagementMembershipPeriod>? MembershipPeriods=null):IRequest<EngagementSignals>;
public sealed class EngagementSignalsHandler(IEngagementSignalReader reader):IRequestHandler<ReadEngagementSignals,EngagementSignals>{
 public Task<EngagementSignals> Handle(ReadEngagementSignals r,CancellationToken ct)=>reader.ReadAsync(r,ct);
}
