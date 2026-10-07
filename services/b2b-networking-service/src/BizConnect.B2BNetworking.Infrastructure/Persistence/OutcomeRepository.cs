using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Outcomes;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class OutcomeRepository(B2BNetworkingDbContext db) : IOutcomeRepository
{
    private IQueryable<Connection> OwnConnections(Guid company) => db.Connections.AsNoTracking()
        .Where(x => x.CompanyAId == company || x.CompanyBId == company);
    private IQueryable<ConnectionOutcome> Own(Guid company) => db.ConnectionOutcomes.AsNoTracking()
        .Where(x => db.Connections.Any(c => c.ConnectionId == x.ConnectionId && (c.CompanyAId == company || c.CompanyBId == company)));
    public Task<Connection?> ConnectionAsync(Guid company, Guid id, CancellationToken ct) =>
        OwnConnections(company).SingleOrDefaultAsync(x => x.ConnectionId == id, ct);
    public Task<ConnectionOutcome?> GetAsync(Guid company, Guid id, CancellationToken ct) => Own(company).SingleOrDefaultAsync(x => x.ConnectionOutcomeId == id, ct);
    public Task<bool> HasResponseAsync(Guid outcome, Guid company, CancellationToken ct) =>
        db.OutcomeConfirmations.AsNoTracking().AnyAsync(x => x.ConnectionOutcomeId == outcome && x.CompanyId == company, ct);
    public void Add(ConnectionOutcome outcome) => db.ConnectionOutcomes.Add(outcome);
    public void Add(OutcomeConfirmation confirmation) => db.OutcomeConfirmations.Add(confirmation);
    public async Task<OutcomeView?> DetailAsync(Guid company, Guid id, CancellationToken ct)
    {
        var outcome = await GetAsync(company, id, ct);
        if (outcome is null) return null;
        return (await EnrichAsync([outcome], ct))[0];
    }
    public async Task<PagedResult<OutcomeView>> ListAsync(Guid company, Guid connection, int page, int size, CancellationToken ct)
    {
        var query = Own(company).Where(x => x.ConnectionId == connection);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(x => x.ReportedAt).ThenBy(x => x.ConnectionOutcomeId).Skip(new Pagination(page, size).Offset).Take(size).ToListAsync(ct);
        return new(await EnrichAsync(rows, ct), page, size, total);
    }
    private async Task<IReadOnlyList<OutcomeView>> EnrichAsync(IReadOnlyList<ConnectionOutcome> rows, CancellationToken ct)
    {
        var ids = rows.Select(x => x.ConnectionOutcomeId).ToArray(); var connections = rows.Select(x => x.ConnectionId).Distinct().ToArray();
        var responses = await db.OutcomeConfirmations.AsNoTracking().Where(x => ids.Contains(x.ConnectionOutcomeId))
            .OrderBy(x => x.ConfirmedAt).ThenBy(x => x.OutcomeConfirmationId).ToListAsync(ct);
        var pairs = await db.Connections.AsNoTracking().Where(x => connections.Contains(x.ConnectionId))
            .Select(x => new { x.ConnectionId, x.CompanyAId, x.CompanyBId }).ToDictionaryAsync(x => x.ConnectionId, ct);
        return rows.Select(x =>
        {
            var pair = pairs[x.ConnectionId]; var confirmations = responses.Where(c => c.ConnectionOutcomeId == x.ConnectionOutcomeId).ToArray();
            var counterpart = x.ReportedByCompanyId == pair.CompanyAId ? pair.CompanyBId : pair.CompanyAId;
            return new OutcomeView(x.ConnectionOutcomeId, x.ConnectionId, x.ReportedByCompanyId, x.OutcomeType, x.Summary, x.ReportedAt,
                confirmations.Select(OutcomeConfirmationView.From).ToArray(), confirmations.SingleOrDefault(c => c.CompanyId == counterpart)?.Status,
                OutcomePolicy.Bilateral(x.ReportedByCompanyId, pair.CompanyAId, pair.CompanyBId, confirmations));
        }).ToArray();
    }
}
