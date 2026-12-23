using BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class B2BNetworkingDbContext(DbContextOptions<B2BNetworkingDbContext> options) : DbContext(options)
{
    public DbSet<CompanySearchProjection> Companies => Set<CompanySearchProjection>();
    public DbSet<CompanyIndustryProjection> Industries => Set<CompanyIndustryProjection>();
    public DbSet<CompanyMembershipProjection> Memberships => Set<CompanyMembershipProjection>();
    public DbSet<InboxMessage> Inbox => Set<InboxMessage>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<MeasurementUnit> MeasurementUnits => Set<MeasurementUnit>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<BusinessNeed> BusinessNeeds => Set<BusinessNeed>();
    public DbSet<BusinessNeedScope> BusinessNeedScopes => Set<BusinessNeedScope>();
    public DbSet<BusinessIntroduction> BusinessIntroductions => Set<BusinessIntroduction>();
    public DbSet<Connection> Connections => Set<Connection>();
    public DbSet<ConnectionContext> ConnectionContexts => Set<ConnectionContext>();
    public DbSet<ConnectionHistory> ConnectionHistories => Set<ConnectionHistory>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<ConversationHistoryClear> ConversationHistoryClears => Set<ConversationHistoryClear>();
    public DbSet<MessageAttachment> MessageAttachments => Set<MessageAttachment>();
    public DbSet<MessageReceipt> MessageReceipts => Set<MessageReceipt>();
    public DbSet<Meeting> Meetings => Set<Meeting>();
    public DbSet<MeetingParticipant> MeetingParticipants => Set<MeetingParticipant>();
    public DbSet<MeetingHistory> MeetingHistories => Set<MeetingHistory>();
    public DbSet<NeedRecommendationSet> NeedRecommendationSets => Set<NeedRecommendationSet>();
    public DbSet<NeedRecommendationItem> NeedRecommendationItems => Set<NeedRecommendationItem>();
    public DbSet<NeedRecommendationFeedback> NeedRecommendationFeedback => Set<NeedRecommendationFeedback>();
    public DbSet<AiCandidateSync> AiCandidateSync => Set<AiCandidateSync>();
    public DbSet<AdminActivity> AdminActivities => Set<AdminActivity>();
    [DbFunction("translate", IsBuiltIn = true)]
    public static string Translate(string text, string from, string to) =>
        throw new NotSupportedException("For PostgreSQL queries only.");
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(B2BNetworkingDbContext).Assembly);
        ConfigurationConventions.Apply(modelBuilder);
        BizConnect.Persistence.EnumCheckConstraints.Apply(modelBuilder);
    }

    /// <summary>Every domain enum is stored by its name, the values the existing text columns already hold.</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        foreach (var type in typeof(ConnectionStatus).Assembly.GetTypes().Where(t => t.IsEnum && t.IsPublic && t.Namespace == typeof(ConnectionStatus).Namespace))
            configurationBuilder.Properties(type).HaveConversion<string>();
    }
}

