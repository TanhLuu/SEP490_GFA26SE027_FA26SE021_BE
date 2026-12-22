using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class AnnouncementObjectStore(CommunityEventDbContext db) : IAnnouncementObjectStore
{
    public Task<Event?> EventAsync(Guid tenant, Guid id, CancellationToken ct) => db.Events.AsNoTracking().SingleOrDefaultAsync(e => e.TenantId == tenant && e.EventId == id, ct);
    public Task<Article?> ArticleAsync(Guid tenant, Guid id, CancellationToken ct) => db.Articles.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.ArticleId == id, ct);
    public Task<Survey?> SurveyAsync(Guid tenant, Guid id, CancellationToken ct) => db.Surveys.AsNoTracking().Include(s => s.Audiences).SingleOrDefaultAsync(s => s.TenantId == tenant && s.SurveyId == id, ct);
    public Task<VotingSession?> VotingAsync(Guid tenant, Guid id, CancellationToken ct) => db.VotingSessions.AsNoTracking().SingleOrDefaultAsync(s => s.TenantId == tenant && s.VotingSessionId == id, ct);
}
