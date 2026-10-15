using MediatR;
namespace BizConnect.IAM.Application.Insights;
/// <summary>Per-company engagement counts over one window. Codes name this owner's measurement points;
/// weights, caps and thresholds are policy data owned by Insights, never decided here.</summary>
public sealed record EngagementSignals(Guid TenantId,Guid CompanyId,DateTimeOffset WindowStart,DateTimeOffset WindowEnd,DateTimeOffset CapturedAt,IReadOnlyDictionary<string,decimal> Signals,Guid? MembershipId=null);
public interface IEngagementSignalReader { Task<EngagementSignals> ReadAsync(ReadEngagementSignals request,CancellationToken ct); }
public sealed record ReadEngagementSignals(Guid Tenant,Guid Company,DateTimeOffset Start,DateTimeOffset End):IRequest<EngagementSignals>;
public sealed class EngagementSignalsHandler(IEngagementSignalReader reader):IRequestHandler<ReadEngagementSignals,EngagementSignals>{
 public Task<EngagementSignals> Handle(ReadEngagementSignals r,CancellationToken ct)=>reader.ReadAsync(r,ct);
}
/// <summary>Current association administrators of a tenant, for engagement-risk notices; account ids only.</summary>
public sealed record TenantAdministrators(Guid TenantId,IReadOnlyList<Guid> AccountIds);
public interface ITenantAdministratorReader { Task<TenantAdministrators> ReadAsync(Guid tenant,CancellationToken ct); }
public sealed record ReadTenantAdministrators(Guid Tenant):IRequest<TenantAdministrators>;
public sealed class TenantAdministratorsHandler(ITenantAdministratorReader reader):IRequestHandler<ReadTenantAdministrators,TenantAdministrators>{
 public Task<TenantAdministrators> Handle(ReadTenantAdministrators r,CancellationToken ct)=>reader.ReadAsync(r.Tenant,ct);
}
