using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.UnitTests;
public static class Time
{
    public static readonly DateTimeOffset T0 = new(2026, 10, 31, 3, 0, 0, TimeSpan.Zero);
}

public sealed class FixedTime(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

public sealed class TestActor : ICurrentActor
{
    public bool IsAuthenticated { get; init; } = true;
    public Guid? AccountId { get; init; } = Guid.NewGuid();
    public string? Role { get; init; } = "BUSINESS_OWNER";
    public IReadOnlySet<string> Permissions { get; init; } = new HashSet<string>();
    public Guid? TenantId { get; init; }
    public Guid? CompanyId { get; init; } = Guid.NewGuid();
    public string? Scope { get; init; } = "COMPANY";

    public static TestActor Admin(Guid tenant) => new()
    {
        TenantId = tenant,
        Role = "ASSOCIATION_ADMIN",
        Scope = "TENANT",
        CompanyId = null
    };
    public static TestActor Owner(Guid tenant) => new()
    {
        TenantId = tenant
    };
    public static TestActor Custom(Guid tenant, params string[] permissions) => new()
    {
        TenantId = tenant,
        Role = "CUSTOM",
        Scope = "TENANT",
        CompanyId = null,
        Permissions = permissions.ToHashSet()
    };
    public static TestActor Anonymous(Guid tenant) => new()
    {
        IsAuthenticated = false,
        AccountId = null,
        TenantId = tenant
    };
}

/// <summary>Membership answers come from a fixed flag instead of the Company-Membership service.</summary>
public sealed class Membership(bool active = true) : IContentMembershipBoundary
{
    public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) => Task.FromResult(true);
    public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct) => Task.FromResult(new ContentReaderContext(tenantId, accountId, companyId, true, active, active ? [Guid.NewGuid()] : []));
}

public sealed class Participants(bool usable = true, bool member = true) : IEventParticipantBoundary
{
    public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) => Task.FromResult(new EventParticipantContext(tenantId, accountId, companyId, usable, member ? Guid.NewGuid() : null, member));
}

public sealed class VotingGate(bool enabled = true) : IVotingFeatureGate
{
    public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(enabled);
}

public sealed class VotingMembers(Guid membership) : IVotingMembershipResolver
{
    public Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) => Task.FromResult<VotingMembershipIdentity?>(membership == Guid.Empty ? null : new VotingMembershipIdentity(tenantId, accountId, companyId, membership));
}

public sealed class NoUnit : ICommunityUnitOfWork
{
    public int Saves { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Saves++;
        return Task.FromResult(1);
    }
}

/// <summary>In-memory article repository and workspace (files, revisions, reads).</summary>
public sealed class ArticleStore : IContentStore, IArticleFileStore, IArticleRevisionStore, IArticleReadStore, IArticleUploadMaintenanceStore
{
    public readonly List<Article> Articles = new();
    public readonly Dictionary<Guid, (ArticleFile File, byte[] Content)> Files = new();
    public readonly List<ArticleRevision> Revisions = new();
    public readonly List<ArticleRead> Reads = new();
    public void Add(Article article) => Articles.Add(article);
    public void ExpectVersion(Article article, long version)
    {
    }

    public Task<Article?> FindArticleAsync(Guid tenantId, Guid articleId, CancellationToken ct) => Task.FromResult(Articles.FirstOrDefault(a => a.TenantId == tenantId && a.ArticleId == articleId));
    public Task<PageResult<ArticleSummary>> ArticlesAsync(Guid tenantId, ContentQuery filter, PageRequest page, ContentReaderContext? reader, CancellationToken ct) => throw new NotSupportedException();
    public Task<bool> NeedsReaderVerificationAsync(Guid tenantId, ContentQuery filter, CancellationToken ct) => throw new NotSupportedException();
    public Task AddFileAsync(ArticleFile file, byte[] content, CancellationToken ct)
    {
        Files[file.FileId] = (file, content);
        return Task.CompletedTask;
    }

    public Task<int> CleanupFilesAsync(DateTimeOffset cutoff, CancellationToken ct) => Task.FromResult(0);
    public Task<int> PendingFilesAsync(Guid tenant, Guid actor, DateTimeOffset cutoff, CancellationToken ct) => Task.FromResult(Files.Values.Count(f => f.File.TenantId == tenant && f.File.UploadedByAccountId == actor && !f.File.Retained));
    public Task<ArticleFile?> FindUploadAsync(Guid tenant, Guid id, Guid actor, string? name, bool image, CancellationToken ct) => Task.FromResult(Files.TryGetValue(id, out var value) && value.File.TenantId == tenant && value.File.UploadedByAccountId == actor && value.File.FileName == name && (image ? value.File.ContentType.StartsWith("image/") : !value.File.ContentType.StartsWith("image/")) ? value.File : null);
    public Task<ArticleFileDownload?> FileAsync(Guid tenant, Guid file, CancellationToken ct) => Task.FromResult(Files.TryGetValue(file, out var f) && f.File.TenantId == tenant ? new ArticleFileDownload(f.File.FileName, f.File.ContentType, f.Content) : null);
    public Task<bool> OwnFileAsync(Guid tenant, Guid file, Guid actor, CancellationToken ct) => Task.FromResult(Files.TryGetValue(file, out var f) && f.File.TenantId == tenant && f.File.UploadedByAccountId == actor);
    public void Capture(Article article, Guid editor, DateTimeOffset now) => AddRevision(ArticleRevisionRules.Capture(article, editor, now));
    public void AddRevision(ArticleRevision revision) => Revisions.Add(revision);
    public void Delete(Article article) => Articles.Remove(article);
    public Task<IReadOnlyList<ArticleRevisionSummary>> RevisionsAsync(Guid article, int page, CancellationToken ct) => Task.FromResult<IReadOnlyList<ArticleRevisionSummary>>(Revisions.Where(r => r.ArticleId == article).OrderByDescending(r => r.Version).Skip((page - 1) * 20).Take(20).Select(r => new ArticleRevisionSummary(r.RevisionId, r.Version, r.SavedAt, r.EditedByAccountId)).ToList());
    public Task<ArticleRevisionView?> RevisionAsync(Guid article, Guid revision, CancellationToken ct)
    {
        var row = Revisions.FirstOrDefault(r => r.ArticleId == article && r.RevisionId == revision);
        var current = Articles.First(a => a.ArticleId == article);
        return Task.FromResult(row is null ? null : new ArticleRevisionView(row.RevisionId, row.Version, row.SavedAt, row.EditedByAccountId, ArticleResponse.From(current)));
    }

    public Task RecordReadAsync(Guid article, Guid account, DateTimeOffset now, CancellationToken ct)
    {
        var read = Reads.FirstOrDefault(r => r.ArticleId == article && r.AccountId == account);
        if (read is null)
            Reads.Add(new ArticleRead { ArticleId = article, AccountId = account, FirstReadAt = now, LastReadAt = now });
        else
            read.LastReadAt = now;
        return Task.CompletedTask;
    }

    public Task<ArticleStatistics> StatisticsAsync(Guid article, CancellationToken ct)
    {
        var rows = Reads.Where(r => r.ArticleId == article).ToList();
        return Task.FromResult(new ArticleStatistics(rows.Count, rows.Count == 0 ? null : rows.Max(r => r.LastReadAt)));
    }
}

/// <summary>Holds surveys and submitted responses; results are aggregated in memory.</summary>
public sealed class SurveyStore : ISurveyStore, ISurveyResultStore
{
    public readonly List<Survey> Surveys = new();
    public readonly List<SurveyResponse> Responses = new();
    public Task CreateAsync(Survey survey, CancellationToken ct)
    {
        Surveys.Add(survey);
        return Task.CompletedTask;
    }

    public Task<Survey?> FindAsync(Guid tenantId, Guid surveyId, CancellationToken ct) => Task.FromResult(Surveys.FirstOrDefault(s => s.TenantId == tenantId && s.SurveyId == surveyId));
    public async Task<T> WithLockedAsync<T>(Guid tenantId, Guid surveyId, Func<Survey?, Task<T>> action, CancellationToken ct) => await action((await FindAsync(tenantId, surveyId, ct))!);
    public async Task<T> WithReadLockAsync<T>(Guid tenantId, Guid surveyId, Func<Survey?, Task<T>> query, CancellationToken ct) => await query((await FindAsync(tenantId, surveyId, ct))!);
    public void AddResponse(SurveyResponse response) => Responses.Add(response);
    public Task<bool> HasParticipatedAsync(Guid surveyId, Guid companyId, CancellationToken ct) => Task.FromResult(Participations.Any(p => p.SurveyId == surveyId && p.CompanyId == companyId));
    public readonly List<SurveyParticipation> Participations = new();
    public void AddParticipation(SurveyParticipation participation) => Participations.Add(participation);
    public Task<PageResult<SurveyTextAnswer>> TextAnswersAsync(Guid surveyId, Guid questionId, PageRequest page, CancellationToken ct) => throw new NotSupportedException();
    public Task<PageResult<SurveySummary>> ListAsync(Guid tenantId, PageRequest page, string? status, ContentReaderContext? reader, DateTimeOffset now, CancellationToken ct, string? view = null) => throw new NotSupportedException();
    public Task<SurveyResultData> ReadResultsAsync(Guid surveyId, IReadOnlyList<Guid>? eligible, CancellationToken ct)
    {
        var responses = Responses.Where(r => r.SurveyId == surveyId).ToArray();
        var answers = responses.SelectMany(r => r.Answers).ToArray();
        var statistics = answers.GroupBy(a => a.QuestionId).ToDictionary(g => g.Key, g => new SurveyAnswerAggregate(g.LongCount(), g.LongCount(a => a.NumberValue is not null), g.Average(a => (double? )a.NumberValue)));
        var choices = answers.SelectMany(a => a.Options).GroupBy(o => o.OptionId).ToDictionary(g => g.Key, g => g.LongCount());
        var participating = Participations.Where(p => p.SurveyId == surveyId).ToArray();
        return Task.FromResult(new SurveyResultData(responses.LongLength, statistics, choices, participating.LongLength, eligible is null ? null : participating.LongCount(p => eligible.Contains(p.CompanyId))));
    }
}

public sealed class AudienceDirectory(params Guid[] companies) : ISurveyAudienceDirectory
{
    public bool Unavailable { get; init; }

    public Task<IReadOnlyList<Guid>> CompaniesAsync(Survey survey, CancellationToken ct) => Unavailable ? throw new ExternalDependencyUnavailableException() : Task.FromResult<IReadOnlyList<Guid>>(companies);
}

public sealed class AttendanceStore : ICheckInStore
{
    public readonly List<Attendance> Rows = new();
    public Task<Attendance?> AttendanceAsync(Guid eventId, Guid registration, CancellationToken ct) => Task.FromResult(Rows.FirstOrDefault(a => a.EventId == eventId && a.RegistrationId == registration));
    public Task<(Attendance Attendance, bool Duplicate)> InsertAttendanceAsync(Attendance attendance, CancellationToken ct)
    {
        Rows.Add(attendance);
        return Task.FromResult((attendance, false));
    }

    public Task<OfflineCheckInOperation?> OperationAsync(Guid id, CancellationToken ct) => Task.FromResult<OfflineCheckInOperation?>(null);
    public void AddOperation(OfflineCheckInOperation operation)
    {
    }

    public Task<bool> RegistrationInTenantAsync(Guid tenant, Guid registration, CancellationToken ct) => Task.FromResult(true);
    public Task<PageResult<AttendanceDto>> ListAsync(Guid eventId, PageRequest page, string? method, CancellationToken ct) => throw new NotSupportedException();
    public Task<PageResult<RegistrationCheckInDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, bool? checkedIn, Guid? account, Guid? company, CancellationToken ct) => throw new NotSupportedException();
}

/// <summary>Builders for valid aggregates; tests change one field at a time from these defaults.</summary>
public static class Build
{
    private static readonly DateTimeOffset T0 = Time.T0;
    public static Article Article(Guid tenant, ContentVisibility visibility = ContentVisibility.PUBLIC, bool published = true, IReadOnlyCollection<MediaMetadata>? media = null)
    {
        var article = ArticleRules.Create(tenant, Guid.NewGuid(), "Annual meeting notice", "Summary", "Agenda and venue details", visibility, media ?? [], T0.AddDays(-1));
        if (published)
            ArticleRules.Publish(article, T0.AddHours(-1));
        typeof(Article).GetProperty(nameof(Domain.Content.Article.Version))!.SetValue(article, 2L);
        return article;
    }

    public static EventConfiguration EventConfig(bool paid = false, int? capacity = 10, ContentVisibility visibility = ContentVisibility.PUBLIC) => new("Trade networking night", T0.AddHours(2), T0.AddHours(4), visibility, paid, capacity, T0.AddHours(-1), T0.AddHours(1), "Description", "Hall A");
    public static Event OpenEvent(bool paid = false, int? capacity = 10, ContentVisibility visibility = ContentVisibility.PUBLIC, Guid? tenant = null)
    {
        var evt = EventRules.Create(tenant ?? Guid.NewGuid(), Guid.NewGuid(), EventConfig(paid, capacity, visibility), T0.AddHours(-2));
        EventRules.Transition(evt, "publish", T0.AddHours(-2));
        EventRules.Transition(evt, "open", T0.AddHours(-1));
        return evt;
    }

    public static readonly SurveyAudienceInput AllMembers = new(SurveyAudienceType.ALL_MEMBERS);
    public static Survey Survey(Guid? tenant = null, bool anonymous = false, bool open = false, DateTimeOffset? closesAt = null, params SurveyQuestionInput[] questions)
    {
        var survey = SurveyRules.Create(tenant ?? Guid.NewGuid(), Guid.NewGuid(), "Post-event satisfaction", null, anonymous, T0.AddHours(-1), closesAt ?? T0.AddDays(2), [AllMembers], questions.Length > 0 ? questions : [new SurveyQuestionInput("Overall rating", SurveyQuestionType.RATING, true)], T0.AddHours(-2));
        if (open)
            SurveyRules.Open(survey, T0.AddHours(-1));
        return survey;
    }

    public static VotingConfiguration Voting(string rule = "HIGHEST_VOTES", decimal? threshold = null, decimal? turnout = null, VotingResultVisibility visibility = VotingResultVisibility.INTERNAL_ONLY, IReadOnlyList<VotingOptionInput>? options = null, DateTimeOffset? opens = null, DateTimeOffset? closes = null) => new("Board election 2026", null, opens ?? T0.AddHours(1), closes ?? T0.AddHours(3), visibility, rule, threshold, options ?? [new VotingOptionInput("Option A"), new VotingOptionInput("Option B")], turnout);
    public static VotingSession ClosedSession(VotingConfiguration config)
    {
        var session = VotingSessionRules.Create(Guid.NewGuid(), Guid.NewGuid(), config, T0);
        VotingSessionRules.Open(session, [Guid.NewGuid()], T0);
        VotingSessionRules.Close(session, T0.AddMinutes(30));
        return session;
    }

    public static byte[] Png(int width = 64, int height = 64)
    {
        var bytes = new byte[32];
        new byte[]
        {
            137,
            80,
            78,
            71,
            13,
            10,
            26,
            10,
            0,
            0,
            0,
            13
        }.CopyTo(bytes, 0);
        "IHDR"u8.ToArray().CopyTo(bytes, 12);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16, 4), (uint)width);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20, 4), (uint)height);
        return bytes;
    }
}
