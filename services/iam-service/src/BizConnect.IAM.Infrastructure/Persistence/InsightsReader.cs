using System.Text.Json;
using BizConnect.IAM.Application.Insights;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.IAM.Infrastructure.Persistence;
// Read existing owner Outbox evidence; no new events, delivery status mutation, raw payload
// transfer, current-assignment joins or retroactive tenant attribution.
public sealed class InsightsReader(IAMDbContext db):IInsightsReader
{
    private static readonly string[] Types=["AccountRegistered","AccountEmailVerified","PasswordResetRequested","PasswordResetCompleted","PasswordChanged","AccountTemporarilyLocked","AccountLoggedIn","RefreshTokenReuseDetected","DeviceRevoked","AllSessionsRevoked","SessionRevoked","MfaResetCompleted","MfaEnabled","MfaRecoveryCodeUsed","MfaMandatoryEnrollmentCompleted","MfaRecoveryCodesRegenerated","MfaDisabled","CustomRoleCreated","CustomRoleUpdated","CustomRoleActivated","CustomRoleDeactivated","RolePermissionsChanged","RoleAssignmentGranted","RoleAssignmentRevoked","SystemRoleAssignmentGranted","SystemRoleAssignmentRevoked","SuperAdminBootstrapped","AccountSuspended","AccountReactivated","AccountLocked","AccountUnlocked","AccountDeactivated","AccountSessionsForceRevoked","AccessInvitationCreated","AccessInvitationAccepted","AccessInvitationRevoked","AccessInvitationResent","InvitedAccountCreated"];
    public Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant,DateTimeOffset start,DateTimeOffset end,CancellationToken ct)=>Task.FromResult<IReadOnlyList<InsightMetric>>([]);
    private static JsonElement? Property(JsonElement payload,string name){foreach(var p in payload.EnumerateObject())if(string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase))return p.Value;return null;}
    private static Guid? Id(JsonElement payload,string name)=>Property(payload,name) is { ValueKind:JsonValueKind.String } p&&p.TryGetGuid(out var id)&&id!=Guid.Empty?id:null;
    private static Guid? Tenant(JsonElement payload){
        foreach(var prefix in new[]{"Target","Owner"}){
            var type=Property(payload,prefix+"ScopeType");
            if(type is { ValueKind:JsonValueKind.String } text&&text.GetString()=="TENANT"||type is { ValueKind:JsonValueKind.Number } number&&number.TryGetInt32(out var value)&&value==1)return Id(payload,prefix+"ScopeId");
        }
        return null; // Global account security has no tenant. UNIT/COMPANY never guessed into a tenant.
    }
    public async Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct){
        if(channel!="outbox"||size is <1 or >100||after==Guid.Empty||tenant==Guid.Empty)throw new ArgumentException("Invalid evidence page.");
        var rows=await db.OutboxMessages.AsNoTracking().Where(x=>Types.Contains(x.EventType)&&x.PayloadVersion==1&&(after==null||x.EventId.CompareTo(after.Value)>0)).OrderBy(x=>x.EventId).Take(size+1).ToArrayAsync(ct);
        var items=new List<InsightEvidence>();
        foreach(var row in rows.Take(size)){
            var p=row.Payload.RootElement;var scope=Tenant(p);if(scope!=tenant)continue;
            var actor=Id(p,"ActorId")??Id(p,"ActorAccountId");
            var category=row.EventType.StartsWith("CustomRole",StringComparison.Ordinal)||row.EventType.Contains("Assignment",StringComparison.Ordinal)||row.EventType.StartsWith("AccessInvitation",StringComparison.Ordinal)?"ADMIN":"SECURITY";
            var result=row.EventType is "RefreshTokenReuseDetected" or "AccountTemporarilyLocked"?"DENIED":"SUCCESS";
            items.Add(new(row.EventId,"iam-service",row.EventType,row.PayloadVersion,scope,category,row.EventType,row.AggregateType??"IAM",row.AggregateId,result,actor,null,row.OccurredAt));
        }
        return new(items,rows.Length>size?rows[size-1].EventId:null);
    }
}
