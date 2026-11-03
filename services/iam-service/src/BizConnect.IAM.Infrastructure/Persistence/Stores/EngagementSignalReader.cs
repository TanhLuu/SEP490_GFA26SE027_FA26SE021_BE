using BizConnect.IAM.Application.Features.Insights.Queries.GetEngagementSignals;
using BizConnect.IAM.Application.Features.Insights;
using System.Data;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.IAM.Infrastructure.Persistence.Stores;
// Sign-in recency of the company's current owner accounts; no account ids, emails or device data leave IAM.
public sealed class EngagementSignalReader(IAMDbContext db,TimeProvider clock):IEngagementSignalReader,ITenantAdministratorReader {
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
 public async Task<TenantAdministrators> ReadAsync(Guid tenant,CancellationToken ct){
  var now=clock.GetUtcNow();
  var accounts=await (from a in db.AccountRoleAssignments.AsNoTracking() join role in db.Roles.AsNoTracking() on a.RoleId equals role.RoleId
   join u in db.Accounts.AsNoTracking() on a.AccountId equals u.AccountId
   where a.TargetScopeType==ScopeType.TENANT&&a.TargetScopeId==tenant&&a.Status==RoleAssignmentStatus.ACTIVE&&a.RevokedAt==null&&
    a.EffectiveFrom<=now&&(a.ExpiresAt==null||now<a.ExpiresAt)&&u.Status==AccountStatus.ACTIVE&&role.Status==RoleStatus.ACTIVE&&
    role.RoleType==RoleType.SYSTEM&&role.Code=="ASSOCIATION_ADMIN"&&role.OwnerScopeType==OwnerScopeType.PLATFORM&&role.OwnerScopeId==null
   select a.AccountId).Distinct().OrderBy(x=>x).Take(1000).ToArrayAsync(ct);
  return new(tenant,accounts);
 }
}
