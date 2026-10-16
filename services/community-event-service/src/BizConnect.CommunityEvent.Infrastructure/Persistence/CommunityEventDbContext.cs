using Microsoft.EntityFrameworkCore;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

public sealed class CommunityEventDbContext(DbContextOptions<CommunityEventDbContext> options) : DbContext(options), ICommunityUnitOfWork
{
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ContentCategory> ContentCategories => Set<ContentCategory>();
    public DbSet<ArticleFile> ArticleFiles => Set<ArticleFile>();
    public DbSet<ArticleRevision> ArticleRevisions => Set<ArticleRevision>();
    public DbSet<ArticleRead> ArticleReads => Set<ArticleRead>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<ArticleMedia> ArticleMedia => Set<ArticleMedia>();
    public DbSet<Survey> Surveys => Set<Survey>();
    public DbSet<SurveyAudience> SurveyAudiences => Set<SurveyAudience>();
    public DbSet<SurveyQuestion> SurveyQuestions => Set<SurveyQuestion>();
    public DbSet<SurveyOption> SurveyOptions => Set<SurveyOption>();
    public DbSet<SurveyParticipation> SurveyParticipations => Set<SurveyParticipation>();
    public DbSet<SurveyResponse> SurveyResponses => Set<SurveyResponse>();
    public DbSet<SurveyAnswer> SurveyAnswers => Set<SurveyAnswer>();
    public DbSet<SurveyAnswerOption> SurveyAnswerOptions => Set<SurveyAnswerOption>();
    public DbSet<VotingSession> VotingSessions => Set<VotingSession>();
    public DbSet<VotingOption> VotingOptions => Set<VotingOption>();
    public DbSet<VoteEligibility> VoteEligibilities => Set<VoteEligibility>();
    public DbSet<VoteParticipation> VoteParticipations => Set<VoteParticipation>();
    public DbSet<Ballot> Ballots => Set<Ballot>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<EventScheduleItem> EventScheduleItems => Set<EventScheduleItem>();
    public DbSet<EventRegistration> EventRegistrations => Set<EventRegistration>();
    public DbSet<Domain.CheckIn.CheckInToken> CheckInTokens => Set<Domain.CheckIn.CheckInToken>();
    public DbSet<Domain.CheckIn.Attendance> Attendances => Set<Domain.CheckIn.Attendance>();
    public DbSet<Domain.CheckIn.OfflineCheckInOperation> OfflineCheckInOperations => Set<Domain.CheckIn.OfflineCheckInOperation>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CommunityEventDbContext).Assembly);
        foreach (var entity in modelBuilder.Model.GetEntityTypes()
                     .Where(e => typeof(IVersionedEntity).IsAssignableFrom(e.ClrType)))
            modelBuilder.Entity(entity.ClrType).Property<long>(nameof(IVersionedEntity.Version))
                .HasColumnName("version").HasColumnType("bigint").IsConcurrencyToken();
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AdvanceVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AdvanceVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    private void AdvanceVersions()
    {
        // Pure domain entities cannot reference the Application-layer marker.
        foreach (var entry in ChangeTracker.Entries().Where(e => e.Entity is IVersionedEntity or Article or Event or EventRegistration))
        {
            var version = entry.Property(nameof(IVersionedEntity.Version));
            if (entry.State == EntityState.Added) version.CurrentValue = 1L;
            if (entry.State == EntityState.Modified)
                version.CurrentValue = checked((long)version.OriginalValue! + 1);
        }
    }
}

