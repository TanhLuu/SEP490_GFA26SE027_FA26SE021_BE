using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetEngagementSignals;

public sealed class GetEngagementSignalsQueryHandler(IEngagementSignalReader reader) : IRequestHandler<GetEngagementSignalsQuery, EngagementSignals>
{
    public Task<EngagementSignals> Handle(GetEngagementSignalsQuery r, CancellationToken ct) => reader.ReadAsync(r, ct);
}
