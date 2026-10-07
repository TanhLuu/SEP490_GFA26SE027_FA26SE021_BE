using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Surveys;
using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

public sealed class SurveyRepository(CommunityEventDbContext db) : ISurveyRepository
{
    public async Task CreateAsync(Survey survey, CancellationToken ct)
    {
        db.Surveys.Add(survey);
        await db.SaveChangesAsync(ct);
    }

    public Task<Survey?> FindAsync(Guid tenantId, Guid surveyId, CancellationToken ct) =>
        db.Surveys.AsNoTracking().AsSplitQuery().Include(s => s.Audiences).Include(s => s.Questions).ThenInclude(q => q.Options)
            .SingleOrDefaultAsync(s => s.TenantId == tenantId && s.SurveyId == surveyId, ct);

    public Task<T> WithLockedAsync<T>(Guid tenantId, Guid surveyId, Func<Survey, Task<T>> action, CancellationToken ct) =>
        WithRootLockAsync(tenantId, surveyId, action, true, ct);

    public Task<T> WithReadLockAsync<T>(Guid tenantId, Guid surveyId, Func<Survey, Task<T>> query, CancellationToken ct) =>
        WithRootLockAsync(tenantId, surveyId, query, false, ct);

    private async Task<T> WithRootLockAsync<T>(Guid tenantId, Guid surveyId, Func<Survey, Task<T>> action,
        bool saveChanges, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        Survey? survey;
        if (db.Database.IsNpgsql())
            survey = await db.Surveys.FromSqlInterpolated($"""
                SELECT * FROM surveys WHERE tenant_id = {tenantId} AND survey_id = {surveyId} FOR UPDATE
                """).SingleOrDefaultAsync(ct);
        else if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            survey = await db.Surveys.SingleOrDefaultAsync(s => s.TenantId == tenantId && s.SurveyId == surveyId, ct);
        else throw new NotSupportedException("A supported relational provider is required.");
        if (survey is null) throw new NotFoundException();
        await db.Entry(survey).Collection(s => s.Audiences).LoadAsync(ct);
        await db.Entry(survey).Collection(s => s.Questions).Query().Include(q => q.Options).LoadAsync(ct);
        var result = await action(survey);
        if (saveChanges) await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    public void AddResponse(SurveyResponse response) => db.SurveyResponses.Add(response);

    public async Task<PageResult<SurveySummary>> ListAsync(Guid tenantId, PageRequest page, string? status,
        ContentReaderContext? reader, DateTimeOffset now, CancellationToken ct)
    {
        var query = db.Surveys.AsNoTracking().Where(s => s.TenantId == tenantId);
        if (status is not null) query = query.Where(s => s.Status == status);
        if (reader is not null)
        {
            if (reader.ActiveMembership && reader.CompanyUsable && !reader.OrganizationUnitsVerified && await query.AnyAsync(s =>
                s.Status == "OPEN" && (s.OpensAt == null || s.OpensAt <= now) && (s.ClosesAt == null || now < s.ClosesAt) &&
                s.Audiences.Any(a => a.AudienceType == "ORGANIZATION_UNIT"), ct))
                throw new ExternalDependencyUnavailableException();
            var tiers = reader.MembershipTierIds.ToArray();
            var units = reader.OrganizationUnitIds.ToArray();
            query = query.Where(s => s.Status == "OPEN" && (s.OpensAt == null || s.OpensAt <= now) &&
                (s.ClosesAt == null || now < s.ClosesAt) && s.TenantId == reader.TenantId &&
                reader.ActiveMembership && reader.CompanyUsable && reader.CompanyId != null &&
                s.Audiences.Any(a => a.AudienceType == "ALL_MEMBERS" ||
                    (a.AudienceType == "COMPANY" && a.AudienceId == reader.CompanyId) ||
                    (a.AudienceType == "MEMBERSHIP_TIER" && tiers.Contains(a.AudienceId!.Value)) ||
                    (a.AudienceType == "ORGANIZATION_UNIT" && units.Contains(a.AudienceId!.Value))));
        }
        var total = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(s => s.CreatedAt).ThenBy(s => s.SurveyId).Skip(page.Offset).Take(page.PageSize)
            .Select(s => new SurveySummary(s.SurveyId, s.TenantId, s.Title, s.Status, s.AnonymousResponse,
                s.OpensAt, s.ClosesAt, s.CreatedAt)).ToListAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }

    public async Task<SurveyResults> ResultsAsync(Survey survey, CancellationToken ct)
    {
        var responses = db.SurveyResponses.Where(r => r.SurveyId == survey.SurveyId);
        var total = await responses.LongCountAsync(ct);
        var answers = db.SurveyAnswers.Where(a => responses.Any(r => r.ResponseId == a.ResponseId));
        var stats = await answers.GroupBy(a => a.QuestionId).Select(g => new
        {
            QuestionId = g.Key,
            Answered = g.LongCount(),
            Numeric = g.LongCount(a => a.NumberValue != null),
            Average = g.Average(a => (double?)a.NumberValue)
        }).ToDictionaryAsync(x => x.QuestionId, ct);
        var choices = await answers.SelectMany(a => a.Options)
            .GroupBy(o => o.OptionId).Select(g => new { OptionId = g.Key, Count = g.LongCount() })
            .ToDictionaryAsync(x => x.OptionId, x => x.Count, ct);
        // Only bounded questionnaire and SQL aggregates are materialized. No raw response identities/text.
        var questions = survey.Questions.OrderBy(q => q.SortOrder).ThenBy(q => q.QuestionId).Select(q =>
        {
            stats.TryGetValue(q.QuestionId, out var stat);
            var options = q.Options.OrderBy(o => o.SortOrder).ThenBy(o => o.OptionId).Select(o =>
            {
                var count = choices.GetValueOrDefault(o.OptionId);
                return new SurveyOptionResult(o.OptionId, o.OptionText, count,
                    stat?.Answered > 0 ? 100m * count / stat.Answered : null);
            }).ToArray();
            return new SurveyQuestionResult(q.QuestionId, q.QuestionText, q.QuestionType, stat?.Answered ?? 0,
                stat?.Numeric ?? 0, stat?.Average, options);
        }).ToArray();
        return new(survey.SurveyId, total, questions);
    }
}
