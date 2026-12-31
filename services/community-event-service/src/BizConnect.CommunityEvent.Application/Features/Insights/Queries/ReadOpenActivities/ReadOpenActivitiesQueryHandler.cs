using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadOpenActivities;
public sealed class ReadOpenActivitiesQueryHandler(IOpenActivityStore reader) : IRequestHandler<ReadOpenActivitiesQuery, OpenActivities>
{
    public async Task<OpenActivities> Handle(ReadOpenActivitiesQuery r, CancellationToken ct) =>
        new(r.Tenant, r.Company, await reader.ReadAsync(r, ct));
}
