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
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IAMDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void PrepareChanges()
    {
        // A new account event is filed under its association here, so no writer can forget it (see OutboxTenant).
        // EF includes the original version in UPDATE predicates. Increment from OriginalValue so repeated SaveChanges
        // attempts do not silently overwrite a concurrent role, assignment, account or invitation transition.
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry is { Entity: OutboxMessage message, State: EntityState.Added })
                message.TenantId = OutboxTenant.Of(message.Payload.RootElement);

            if (entry.Entity is not (Account or Role or AccountRoleAssignment))
                continue;

            var version = entry.Property("Version");
            if (entry.State == EntityState.Added)
                version.CurrentValue = 0L;
            else if (entry.State == EntityState.Modified)
                version.CurrentValue = checked((long)version.OriginalValue! + 1);
        }
    }
}
