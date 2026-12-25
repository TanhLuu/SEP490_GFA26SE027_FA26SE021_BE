using BizConnect.IAM.Application.Features.Insights;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.IAM.Infrastructure.Persistence.Stores;
// Read existing owner Outbox evidence; no new events, delivery status mutation, raw payload
// transfer, current-assignment joins or retroactive tenant attribution.
public sealed class InsightsReader(IAMDbContext db):IInsightsReader
{
    private static readonly string[] Types=["AccountRegistered","AccountEmailVerified","PasswordResetRequested","PasswordResetCompleted","PasswordChanged","AccountTemporarilyLocked","AccountLoggedIn","RefreshTokenReuseDetected","DeviceRevoked","AllSessionsRevoked","SessionRevoked","MfaResetCompleted","MfaResetByAdministrator","MfaEnabled","MfaRecoveryCodeUsed","MfaMandatoryEnrollmentCompleted","MfaRecoveryCodesRegenerated","MfaDisabled","CustomRoleCreated","CustomRoleUpdated","CustomRoleActivated","CustomRoleDeactivated","RolePermissionsChanged","RoleAssignmentGranted","RoleAssignmentRevoked","SystemRoleAssignmentGranted","SystemRoleAssignmentRevoked","SuperAdminBootstrapped","AccountSuspended","AccountReactivated","AccountLocked","AccountUnlocked","AccountDeactivated","AccountSessionsForceRevoked","AccountHandedOver"];
    public async Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct){
        if(channel!="outbox"||size is <1 or >100||after==Guid.Empty||tenant==Guid.Empty)throw new ArgumentException("Invalid evidence page.");
        var events=db.OutboxMessages.AsNoTracking().Where(x=>Types.Contains(x.EventType)&&x.PayloadVersion==1);
        // tenant_id is indexed with (occurred_at, event_id): a page reads only this scope's rows, in time order.
        events=tenant is { } owner?events.Where(x=>x.TenantId==owner):events.Where(x=>x.TenantId==null);
        if(after is { } cursor){
            // The cursor stays the last event id of the previous page; its time is looked up to continue after it.
            var at=await db.OutboxMessages.AsNoTracking().Where(x=>x.EventId==cursor).Select(x=>(DateTimeOffset?)x.OccurredAt).SingleOrDefaultAsync(ct)??throw new ArgumentException("Invalid evidence page.");
            events=events.Where(x=>x.OccurredAt>at||x.OccurredAt==at&&x.EventId.CompareTo(cursor)>0);
        }
        var rows=await events.OrderBy(x=>x.OccurredAt).ThenBy(x=>x.EventId).Take(size+1).ToArrayAsync(ct);
        var items=new List<InsightEvidence>();
        foreach(var row in rows.Take(size)){
            var p=row.Payload.RootElement;var scope=OutboxTenant.Of(p);if(scope!=tenant)continue; // The stored column is checked against the payload again.
            var actor=OutboxTenant.Id(p,"ActorId")??OutboxTenant.Id(p,"ActorAccountId");
            var category=row.EventType.StartsWith("CustomRole",StringComparison.Ordinal)||row.EventType.Contains("Assignment",StringComparison.Ordinal)?"ADMIN":"SECURITY";
            var result=row.EventType is "RefreshTokenReuseDetected" or "AccountTemporarilyLocked"?"DENIED":"SUCCESS";
            items.Add(new(row.EventId,"iam-service",row.EventType,row.PayloadVersion,scope,category,row.EventType,row.AggregateType??"IAM",row.AggregateId,result,actor,null,row.OccurredAt));
        }
        return new(items,rows.Length>size?rows[size-1].EventId:null);
    }
}
