using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence;
public sealed class InsightsAuditDbContext(DbContextOptions<InsightsAuditDbContext> options) : DbContext(options)
{
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<MetricDefinition> MetricDefinitions => Set<MetricDefinition>();
    public DbSet<MetricSnapshot> MetricSnapshots => Set<MetricSnapshot>();
    public DbSet<EngagementRiskProjection> EngagementRisks => Set<EngagementRiskProjection>();
    public DbSet<ReportExportJob> ReportExports => Set<ReportExportJob>();
    public DbSet<AuditExportJob> AuditExports => Set<AuditExportJob>();
    public DbSet<InboxMessage> Inbox => Set<InboxMessage>();
    public DbSet<EngagementNarrativeJob> EngagementNarrativeJobs => Set<EngagementNarrativeJob>();
    public DbSet<EngagementEvaluation> EngagementEvaluations => Set<EngagementEvaluation>();
    public DbSet<MemberEngagementFlag> MemberEngagementFlags => Set<MemberEngagementFlag>();
    public DbSet<EngagementScheduleSettings> EngagementSchedules => Set<EngagementScheduleSettings>();
    public DbSet<EngagementTenantSettings> EngagementTenantSettings => Set<EngagementTenantSettings>();
    protected override void OnModelCreating(ModelBuilder model) { ReportingModel.Configure(model); EngagementProjectionModel.Configure(model); EngagementNarrativeJobModel.Configure(model); EngagementFlagModel.Configure(model); }
    private void CheckEvidence()
    {
        if (ChangeTracker.Entries<AuditEvent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit evidence is append-only.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { CheckEvidence(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    { CheckEvidence(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct); }
}
