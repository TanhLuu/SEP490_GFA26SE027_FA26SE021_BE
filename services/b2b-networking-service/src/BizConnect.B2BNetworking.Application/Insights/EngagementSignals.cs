using MediatR;
namespace BizConnect.B2BNetworking.Application.Insights;
/// <summary>Per-company engagement counts over one window. Codes name this owner's measurement points;
/// weights, caps and thresholds are policy data owned by Insights, never decided here.</summary>
public sealed record EngagementSignals(Guid TenantId,Guid CompanyId,DateTimeOffset WindowStart,DateTimeOffset WindowEnd,DateTimeOffset CapturedAt,IReadOnlyDictionary<string,decimal> Signals,Guid? MembershipId=null,IReadOnlyDictionary<string,bool>? Availability=null,EngagementCompanyContext? Context=null);
public sealed record EngagementCompanyContext(string? CompanyName,IReadOnlyList<string> Industries,int ActiveSellPosts);
public interface IEngagementSignalReader { Task<EngagementSignals> ReadAsync(ReadEngagementSignals request,CancellationToken ct); }
public sealed record ReadEngagementSignals(Guid Tenant,Guid Company,DateTimeOffset Start,DateTimeOffset End):IRequest<EngagementSignals>;
public sealed class EngagementSignalsHandler(IEngagementSignalReader reader):IRequestHandler<ReadEngagementSignals,EngagementSignals>{
 public Task<EngagementSignals> Handle(ReadEngagementSignals r,CancellationToken ct)=>reader.ReadAsync(r,ct);
}
