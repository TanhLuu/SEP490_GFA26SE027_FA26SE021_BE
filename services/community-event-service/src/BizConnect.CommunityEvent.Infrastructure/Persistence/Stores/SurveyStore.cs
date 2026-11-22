using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class SurveyStore(CommunityEventDbContext db) : ISurveyStore, ISurveyResultStore
{
    public async Task CreateAsync(Survey survey, CancellationToken ct)
    {
        db.Surveys.Add(survey);
        await db.SaveChangesAsync(ct);
    }

    public Task<Survey?> FindAsync(Guid tenantId, Guid surveyId, CancellationToken ct) => db.Surveys.AsNoTracking().AsSplitQuery().Include(s => s.Audiences).Include(s => s.Questions).ThenInclude(q => q.Options).SingleOrDefaultAsync(s => s.TenantId == tenantId && s.SurveyId == surveyId, ct);
    public Task<T> WithLockedAsync<T>(Guid tenantId, Guid surveyId, Func<Survey?, Task<T>> action, CancellationToken ct) => WithRootLockAsync(tenantId, surveyId, action, true, ct);
    public Task<T> WithReadLockAsync<T>(Guid tenantId, Guid surveyId, Func<Survey?, Task<T>> query, CancellationToken ct) => WithRootLockAsync(tenantId, surveyId, query, false, ct);
    private async Task<T> WithRootLockAsync<T>(Guid tenantId, Guid surveyId, Func<Survey?, Task<T>> action, bool saveChanges, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        Survey? survey;
        if (db.Database.IsNpgsql())
            survey = await db.Surveys.FromSqlInterpolated($"""
                SELECT * FROM surveys WHERE tenant_id = {tenantId} AND survey_id = {surveyId} FOR UPDATE
                """).SingleOrDefaultAsync(ct);
        else if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            survey = await db.Surveys.SingleOrDefaultAsync(s => s.TenantId == tenantId && s.SurveyId == surveyId, ct);
        else
            throw new NotSupportedException("A supported relational provider is required.");
        if (survey is not null)
        {
            await db.Entry(survey).Collection(s => s.Audiences).LoadAsync(ct);
            await db.Entry(survey).Collection(s => s.Questions).Query().Include(q => q.Options).LoadAsync(ct);
        }

        var result = await action(survey);
        if (saveChanges)
            await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    public void AddResponse(SurveyResponse response) => db.SurveyResponses.Add(response);
    public Task<bool> HasParticipatedAsync(Guid surveyId, Guid companyId, CancellationToken ct) => db.SurveyParticipations.AnyAsync(x => x.SurveyId == surveyId && x.CompanyId == companyId, ct);
    public void AddParticipation(SurveyParticipation participation) => db.SurveyParticipations.Add(participation);
    public async Task<SurveyOwnResponse?> FindCompanyResponseAsync(Guid surveyId, Guid companyId, CancellationToken ct)
    {
        var response = await db.SurveyResponses.AsNoTracking().Where(r => r.SurveyId == surveyId && r.CompanyId == companyId).OrderByDescending(r => r.SubmittedAt).Select(r => new { r.ResponseId, r.SubmittedAt }).FirstOrDefaultAsync(ct);
        if (response is null)
            return null;
        var answers = await db.SurveyAnswers.AsNoTracking().Where(a => a.ResponseId == response.ResponseId).Select(a => new SurveyOwnAnswerDto(a.QuestionId, a.TextValue, a.NumberValue, a.Options.Select(o => o.OptionId).ToList())).ToListAsync(ct);
        return new(response.SubmittedAt, answers);
    }
    public async Task<PageResult<SurveySummary>> ListAsync(Guid tenantId, PageRequest page, string? status, ContentReaderContext? reader, DateTimeOffset now, CancellationToken ct, string? view = null)
    {
        var query = db.Surveys.AsNoTracking().Where(s => s.TenantId == tenantId);
        if (status == "SCHEDULED")
            query = query.Where(s => s.Status == SurveyStatus.OPEN && s.OpensAt > now && (s.ClosesAt == null || s.ClosesAt > now));
        else if (status == nameof(SurveyStatus.CLOSED))
            query = query.Where(s => s.Status == SurveyStatus.CLOSED || s.Status == SurveyStatus.OPEN && s.ClosesAt <= now);
        else if (status == nameof(SurveyStatus.OPEN))
            query = query.Where(s => s.Status == SurveyStatus.OPEN && (s.OpensAt == null || s.OpensAt <= now) && (s.ClosesAt == null || s.ClosesAt > now));
        else if (status is not null)
        {
            var parsed = EnumText.Parse<SurveyStatus>(status);
            query = query.Where(s => s.Status == parsed);
        }

        if (reader is not null)
        {
            var packages = reader.MembershipPackageIds.ToArray();
            query = query.Where(s => (view == "submitted" ? (s.Status == SurveyStatus.OPEN || s.Status == SurveyStatus.CLOSED) && db.SurveyParticipations.Any(p => p.SurveyId == s.SurveyId && p.CompanyId == reader.CompanyId) : s.Status == SurveyStatus.OPEN && (s.OpensAt == null || s.OpensAt <= now) && (s.ClosesAt == null || now < s.ClosesAt)) && s.TenantId == reader.TenantId && reader.ActiveMembership && reader.CompanyUsable && reader.CompanyId != null && s.Audiences.Any(a => a.AudienceType == SurveyAudienceType.ALL_MEMBERS || (a.AudienceType == SurveyAudienceType.MEMBERSHIP_PACKAGE && packages.Contains(a.AudienceId!.Value))));
        }

        if (reader is not null && view == "pending")
            query = query.Where(s => !db.SurveyParticipations.Any(p => p.SurveyId == s.SurveyId && p.CompanyId == reader.CompanyId));
        var total = await query.LongCountAsync(ct);
        var participantCompany = reader?.CompanyId;
        var ordered = view == "pending" ? query.OrderBy(s => s.ClosesAt).ThenByDescending(s => s.CreatedAt).ThenBy(s => s.SurveyId) : query.OrderByDescending(s => s.CreatedAt).ThenBy(s => s.SurveyId);
        var items = await ordered.Skip(page.Offset).Take(page.PageSize).Select(s => new SurveySummary(s.SurveyId, s.TenantId, s.Title, s.Status == SurveyStatus.OPEN ? (s.ClosesAt <= now ? nameof(SurveyStatus.CLOSED) : s.OpensAt > now ? "SCHEDULED" : nameof(SurveyStatus.OPEN)) : s.Status.ToString(), s.AnonymousResponse, s.OpensAt, s.ClosesAt, s.CreatedAt, participantCompany != null && db.SurveyParticipations.Any(p => p.SurveyId == s.SurveyId && p.CompanyId == participantCompany), s.Questions.Count)).ToListAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }

    public async Task<PageResult<SurveyTextAnswer>> TextAnswersAsync(Guid surveyId, Guid questionId, PageRequest page, CancellationToken ct)
    {
        var query = db.SurveyAnswers.AsNoTracking().Where(a => a.QuestionId == questionId && a.TextValue != null && db.SurveyResponses.Any(r => r.SurveyId == surveyId && r.ResponseId == a.ResponseId));
        var total = await query.LongCountAsync(ct);
        // No identity, response id or precise submission time is exposed, including for anonymous surveys.
        var items = await query.OrderBy(a => a.AnswerId).Skip(page.Offset).Take(page.PageSize).Select(a => new SurveyTextAnswer(a.TextValue!)).ToListAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }

    public async Task<PageResult<SurveyResponseDetail>> ResponsesAsync(Guid tenantId, Guid surveyId, PageRequest page, CancellationToken ct)
    {
        var query = db.SurveyResponses.AsNoTracking().Where(r => r.SurveyId == surveyId &&
            db.Surveys.Any(s => s.TenantId == tenantId && s.SurveyId == r.SurveyId && !s.AnonymousResponse));
        var total = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(r => r.SubmittedAt).ThenBy(r => r.ResponseId)
            .Skip(page.Offset).Take(page.PageSize).Select(r => new SurveyResponseDetail(r.ResponseId, r.AccountId,
                r.CompanyId, r.SubmittedAt, r.Answers.Select(a => new SurveyOwnAnswerDto(a.QuestionId,
                    a.TextValue, a.NumberValue, a.Options.Select(o => o.OptionId).ToList())).ToList(), null, null)).ToListAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }

    public async Task<SurveyResultData> ReadResultsAsync(Guid surveyId, IReadOnlyList<Guid>? eligible, CancellationToken ct)
    {
        var responses = db.SurveyResponses.Where(r => r.SurveyId == surveyId);
        var total = await responses.LongCountAsync(ct);
        var answers = db.SurveyAnswers.Where(a => responses.Any(r => r.ResponseId == a.ResponseId));
        var stats = await answers.GroupBy(a => a.QuestionId).Select(g => new { QuestionId = g.Key, Answered = g.LongCount(), Numeric = g.LongCount(a => a.NumberValue != null), Average = g.Average(a => (double? )a.NumberValue) }).ToDictionaryAsync(x => x.QuestionId, ct);
        var choices = await answers.SelectMany(a => a.Options).GroupBy(o => o.OptionId).Select(g => new { OptionId = g.Key, Count = g.LongCount() }).ToDictionaryAsync(x => x.OptionId, x => x.Count, ct);
        var participants = db.SurveyParticipations.Where(p => p.SurveyId == surveyId);
        var participating = await participants.LongCountAsync(ct);
        var eligibleIds = eligible?.Distinct().ToArray();
        long? eligibleParticipating = eligibleIds is null ? null : await participants.LongCountAsync(p => eligibleIds.Contains(p.CompanyId), ct);
        return new(total, stats.ToDictionary(x => x.Key, x => new SurveyAnswerAggregate(x.Value.Answered, x.Value.Numeric, x.Value.Average)), choices, participating, eligibleParticipating);
    }
}
