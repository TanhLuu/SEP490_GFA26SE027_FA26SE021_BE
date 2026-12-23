using BizConnect.IAM.Application.Features.Insights.Queries.GetEngagementSignals;
using BizConnect.IAM.Application.Features.Insights;
using System.Data;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.IAM.Infrastructure.Persistence.Stores;
// Sign-in recency of the company's current owner accounts; no account ids, emails or device data leave IAM.
public sealed class EngagementSignalReader(IAMDbContext db,TimeProvider clock):IEngagementSignalReader,ITenantAdministratorReader,IAuditActorNameReader {
 public async Task<EngagementSignals> ReadAsync(GetEngagementSignalsQuery r,CancellationToken ct){
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
  var captured=await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
  var (tenant,company,start,end)=(r.Tenant,r.Company,r.Start,r.End);
  var owners=from a in db.AccountRoleAssignments.AsNoTracking() join role in db.Roles.AsNoTracking() on a.RoleId equals role.RoleId
   where a.TargetScopeType==ScopeType.COMPANY&&a.TargetScopeId==company&&a.Status==RoleAssignmentStatus.ACTIVE&&a.RevokedAt==null&&
    a.EffectiveFrom<=captured&&(a.ExpiresAt==null||captured<a.ExpiresAt)&&role.Status==RoleStatus.ACTIVE&&role.RoleType==RoleType.SYSTEM&&
    role.Code=="BUSINESS_OWNER"&&role.OwnerScopeType==OwnerScopeType.PLATFORM&&role.OwnerScopeId==null select a.AccountId;
  var signedIn=await db.AccountSecurityStates.AsNoTracking().CountAsync(s=>owners.Contains(s.AccountId)&&s.LastSuccessfulLoginAt>=start&&s.LastSuccessfulLoginAt<end,ct);
  var signals=new Dictionary<string,decimal>(StringComparer.Ordinal){ ["OWNER_SIGNED_IN"]=signedIn>0?1:0 };
  await tx.CommitAsync(ct);
  return new(tenant,company,start,end,captured,signals);
 }
 /// <summary>Who supports members of the association: its administrators and staff whose active custom role of this
 /// association grants INSIGHTS_REPORT_READ (the permission that opens member engagement).</summary>
 public async Task<TenantAdministrators> ReadAsync(Guid tenant,CancellationToken ct){
  var now=clock.GetUtcNow();
  var assignments=from a in db.AccountRoleAssignments.AsNoTracking() join role in db.Roles.AsNoTracking() on a.RoleId equals role.RoleId
   join u in db.Accounts.AsNoTracking() on a.AccountId equals u.AccountId
   where a.TargetScopeType==ScopeType.TENANT&&a.TargetScopeId==tenant&&a.Status==RoleAssignmentStatus.ACTIVE&&a.RevokedAt==null&&
    a.EffectiveFrom<=now&&(a.ExpiresAt==null||now<a.ExpiresAt)&&u.Status==AccountStatus.ACTIVE&&role.Status==RoleStatus.ACTIVE
   select new{a.AccountId,role};
  var administrators=from x in assignments
   where x.role.RoleType==RoleType.SYSTEM&&x.role.Code=="ASSOCIATION_ADMIN"&&x.role.OwnerScopeType==OwnerScopeType.PLATFORM&&x.role.OwnerScopeId==null
   select x.AccountId;
  var staff=from x in assignments join rp in db.RolePermissions.AsNoTracking() on x.role.RoleId equals rp.RoleId
   join p in db.Permissions.AsNoTracking() on rp.PermissionId equals p.PermissionId
   where x.role.RoleType==RoleType.CUSTOM&&x.role.OwnerScopeType==OwnerScopeType.TENANT&&x.role.OwnerScopeId==tenant&&
    p.Code=="INSIGHTS_REPORT_READ"&&p.Status==PermissionStatus.ACTIVE
   select x.AccountId;
  var accounts=await administrators.Union(staff).Distinct().OrderBy(x=>x).Take(1000).ToArrayAsync(ct);
  return new(tenant,accounts);
 }
 /// <summary>Display names of audit actors; an account that ever held the platform SUPER_ADMIN role is reported as
 /// PLATFORM without its name, so the association never learns which administrator acted.</summary>
 public async Task<IReadOnlyList<AuditActorName>> ReadAsync(IReadOnlyCollection<Guid> accounts,bool namePlatform,CancellationToken ct){
  if(accounts.Count==0)return [];
  var platform=await (from a in db.AccountRoleAssignments.AsNoTracking() join role in db.Roles.AsNoTracking() on a.RoleId equals role.RoleId
   where accounts.Contains(a.AccountId)&&a.TargetScopeType==ScopeType.PLATFORM&&role.RoleType==RoleType.SYSTEM&&role.Code=="SUPER_ADMIN"
   select a.AccountId).Distinct().ToArrayAsync(ct);
  var names=await db.Accounts.AsNoTracking().Where(u=>accounts.Contains(u.AccountId)).Select(u=>new{u.AccountId,u.DisplayName}).ToArrayAsync(ct);
  return names.Select(u=>platform.Contains(u.AccountId)?new AuditActorName(u.AccountId,"PLATFORM",namePlatform?u.DisplayName:null):new AuditActorName(u.AccountId,"ACCOUNT",u.DisplayName))
   .OrderBy(x=>x.AccountId).ToArray();
 }
}
