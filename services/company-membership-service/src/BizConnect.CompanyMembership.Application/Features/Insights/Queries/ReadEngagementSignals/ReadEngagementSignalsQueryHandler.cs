using MediatR;

using BizConnect.CompanyMembership.Application.Features.Insights;
namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;
public sealed class ReadEngagementSignalsQueryHandler(IEngagementSignalReader reader) : IRequestHandler<ReadEngagementSignalsQuery, EngagementSignals>
{
    public Task<EngagementSignals> Handle(ReadEngagementSignalsQuery r, CancellationToken ct) => reader.ReadAsync(r, terms => EngagementSignalRules.VersionIds(r, terms), data => EngagementSignalRules.Project(r, data), ct);
}
