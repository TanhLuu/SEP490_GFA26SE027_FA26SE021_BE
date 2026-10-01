using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Persistence;

public sealed class IAMDbContext(DbContextOptions<IAMDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<AccountSecurityState> AccountSecurityStates => Set<AccountSecurityState>();
    public DbSet<PasswordCredential> PasswordCredentials => Set<PasswordCredential>();
    public DbSet<AccountActionToken> AccountActionTokens => Set<AccountActionToken>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<MfaFactor> MfaFactors => Set<MfaFactor>();
    public DbSet<MfaRecoveryCode> MfaRecoveryCodes => Set<MfaRecoveryCode>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<PermissionScope> PermissionScopes => Set<PermissionScope>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<AccountRoleAssignment> AccountRoleAssignments => Set<AccountRoleAssignment>();
    public DbSet<AccessInvitation> AccessInvitations => Set<AccessInvitation>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IAMDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void PrepareVersions()
    {
        // EF includes the original version in UPDATE predicates. Increment from OriginalValue so repeated SaveChanges
        // attempts do not silently overwrite a concurrent role, assignment, account or invitation transition.
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is not (Account or Role or AccountRoleAssignment or AccessInvitation))
                continue;

            var version = entry.Property("Version");
            if (entry.State == EntityState.Added)
                version.CurrentValue = 0L;
            else if (entry.State == EntityState.Modified)
                version.CurrentValue = checked((long)version.OriginalValue! + 1);
        }
    }
}
