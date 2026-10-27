using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class SurveyConfiguration : IEntityTypeConfiguration<Survey>
{
    public void Configure(EntityTypeBuilder<Survey> builder)
    {
        builder.ToTable("surveys");
        builder.ToTable("surveys", t => {
            t.HasCheckConstraint("ck_survey_description_length", "description IS NULL OR length(description) <= 10000");
        });
        builder.HasKey(x => x.SurveyId);
        builder.Property(x => x.SurveyId).ValueGeneratedNever();
        builder.Property(x => x.SurveyId).HasColumnName("survey_id").HasColumnType("uuid");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id").HasColumnType("uuid");
        builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(250).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(x => x.Status).HasConversion<string>().HasColumnName("status").HasMaxLength(20).IsRequired();
        builder.Property(x => x.AnonymousResponse).HasColumnName("anonymous_response").HasColumnType("boolean");
        builder.Property(x => x.OpensAt).HasColumnName("opens_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.ClosesAt).HasColumnName("closes_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CreatedByAccountId).HasColumnName("created_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.ToTable("surveys", t => t.HasCheckConstraint("ck_surveys_status", "status IN ('DRAFT', 'OPEN', 'CLOSED', 'CANCELLED')"));
        builder.HasMany(x => x.Audiences).WithOne().HasForeignKey(x => x.SurveyId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Audiences).HasField("_audiences").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.Questions).WithOne().HasForeignKey(x => x.SurveyId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Questions).HasField("_questions").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt }).HasDatabaseName("ix_surveys_tenant_status_created_at");
    }
}

public sealed class SurveyAudienceConfiguration : IEntityTypeConfiguration<SurveyAudience>
{
    public void Configure(EntityTypeBuilder<SurveyAudience> builder)
    {
        builder.ToTable("survey_audiences");
        builder.HasKey(x => x.SurveyAudienceId);
        builder.Property(x => x.SurveyAudienceId).ValueGeneratedNever();
        builder.Property(x => x.SurveyAudienceId).HasColumnName("survey_audience_id").HasColumnType("uuid");
        builder.Property(x => x.SurveyId).HasColumnName("survey_id").HasColumnType("uuid");
        builder.Property(x => x.AudienceType).HasConversion<string>().HasColumnName("audience_type").HasMaxLength(30).IsRequired();
        builder.Property(x => x.AudienceId).HasColumnName("audience_id").HasColumnType("uuid");
        builder.ToTable("survey_audiences", t => t.HasCheckConstraint("ck_survey_audience",
            "(audience_type = 'ALL_MEMBERS' AND audience_id IS NULL) OR (audience_type = 'MEMBERSHIP_PACKAGE' AND audience_id IS NOT NULL)"));
    }
}

public sealed class SurveyQuestionConfiguration : IEntityTypeConfiguration<SurveyQuestion>
{
    public void Configure(EntityTypeBuilder<SurveyQuestion> builder)
    {
        builder.ToTable("survey_questions");
        builder.HasKey(x => x.QuestionId);
        builder.Property(x => x.QuestionId).ValueGeneratedNever();
        builder.Property(x => x.QuestionId).HasColumnName("question_id").HasColumnType("uuid");
        builder.Property(x => x.SurveyId).HasColumnName("survey_id").HasColumnType("uuid");
        builder.Property(x => x.QuestionText).HasColumnName("question_text").HasColumnType("text").IsRequired();
        builder.Property(x => x.QuestionType).HasConversion<string>().HasColumnName("question_type").HasMaxLength(20).IsRequired();
        builder.Property(x => x.IsRequired).HasColumnName("is_required").HasColumnType("boolean");
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasColumnType("integer");
        builder.ToTable("survey_questions", t => t.HasCheckConstraint("ck_survey_question_type", "question_type IN ('SINGLE_CHOICE', 'MULTIPLE_CHOICE', 'TEXT', 'RATING', 'NUMBER')"));
        builder.HasMany(x => x.Options).WithOne().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Options).HasField("_options").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class SurveyOptionConfiguration : IEntityTypeConfiguration<SurveyOption>
{
    public void Configure(EntityTypeBuilder<SurveyOption> builder)
    {
        builder.ToTable("survey_options");
        builder.HasKey(x => x.OptionId);
        builder.Property(x => x.OptionId).ValueGeneratedNever();
        builder.Property(x => x.OptionId).HasColumnName("option_id").HasColumnType("uuid");
        builder.Property(x => x.QuestionId).HasColumnName("question_id").HasColumnType("uuid");
        builder.Property(x => x.OptionText).HasColumnName("option_text").HasMaxLength(500).IsRequired();
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasColumnType("integer");

    }
}

public sealed class SurveyResponseConfiguration : IEntityTypeConfiguration<SurveyResponse>
{
    public void Configure(EntityTypeBuilder<SurveyResponse> builder)
    {
        builder.ToTable("survey_responses");
        builder.HasKey(x => x.ResponseId);
        builder.Property(x => x.ResponseId).ValueGeneratedNever();
        builder.Property(x => x.ResponseId).HasColumnName("response_id").HasColumnType("uuid");
        builder.Property(x => x.SurveyId).HasColumnName("survey_id").HasColumnType("uuid");
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid");
        builder.Property(x => x.CompanyId).HasColumnName("company_id").HasColumnType("uuid");
        builder.Property(x => x.SubmittedAt).HasColumnName("submitted_at").HasColumnType("timestamp with time zone");
        builder.HasOne<Survey>().WithMany().HasForeignKey(x => x.SurveyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Answers).WithOne().HasForeignKey(x => x.ResponseId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Answers).HasField("_answers").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(x => new { x.SurveyId, x.SubmittedAt }).HasDatabaseName("ix_survey_responses_survey_submitted_at");
    }
}

public sealed class SurveyAnswerConfiguration : IEntityTypeConfiguration<SurveyAnswer>
{
    public void Configure(EntityTypeBuilder<SurveyAnswer> builder)
    {
        builder.ToTable("survey_answers");
        builder.HasKey(x => x.AnswerId);
        builder.Property(x => x.AnswerId).ValueGeneratedNever();
        builder.Property(x => x.AnswerId).HasColumnName("answer_id").HasColumnType("uuid");
        builder.Property(x => x.ResponseId).HasColumnName("response_id").HasColumnType("uuid");
        builder.Property(x => x.QuestionId).HasColumnName("question_id").HasColumnType("uuid");
        builder.Property(x => x.TextValue).HasColumnName("text_value").HasColumnType("text");
        builder.Property(x => x.NumberValue).HasColumnName("number_value").HasColumnType("numeric(20,4)");
        builder.Property(x => x.NumberValue).HasPrecision(20, 4);
        builder.HasOne<SurveyQuestion>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Options).WithOne().HasForeignKey(x => x.AnswerId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Options).HasField("_options").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(x => new { x.ResponseId, x.QuestionId }).IsUnique().HasDatabaseName("ux_survey_answers_response_question");
    }
}

public sealed class SurveyAnswerOptionConfiguration : IEntityTypeConfiguration<SurveyAnswerOption>
{
    public void Configure(EntityTypeBuilder<SurveyAnswerOption> builder)
    {
        builder.ToTable("survey_answer_options");

        builder.Property(x => x.AnswerId).HasColumnName("answer_id").HasColumnType("uuid");
        builder.Property(x => x.OptionId).HasColumnName("option_id").HasColumnType("uuid");
        builder.HasKey(x => new { x.AnswerId, x.OptionId });
        builder.HasOne<SurveyOption>().WithMany().HasForeignKey(x => x.OptionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SurveyParticipationConfiguration : IEntityTypeConfiguration<SurveyParticipation>
{
    public void Configure(EntityTypeBuilder<SurveyParticipation> builder)
    {
        builder.ToTable("survey_participations");
        builder.HasKey(x => new { x.SurveyId, x.CompanyId });
        builder.Property(x => x.SurveyId).HasColumnName("survey_id").HasColumnType("uuid");
        builder.Property(x => x.CompanyId).HasColumnName("company_id").HasColumnType("uuid");
        builder.HasOne<Survey>().WithMany().HasForeignKey(x => x.SurveyId).OnDelete(DeleteBehavior.Restrict);
    }
}
