using MediatR;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Community.Queries;

/// <param name="Interruptions">Every time the association stopped operating, oldest first; null unless asked for.</param>
/// <param name="LastClosedAt">The newest close, also after the association was reopened; null when never closed or when the interruptions are not asked for.</param>
public sealed record CommunityTenantStatus(Guid TenantId, string TenantStatus, DateTimeOffset EvaluatedAt, DateTimeOffset ValidUntil, IReadOnlyList<TenantInterruption>? Interruptions, DateTimeOffset? LastClosedAt = null);
/// <summary>From leaving ACTIVE until being ACTIVE again (<paramref name="To"/> is null while it lasts). Closing and reopening
/// in between belongs to the same interruption, because the association comes back suspended.</summary>
public sealed record TenantInterruption(DateTimeOffset From, DateTimeOffset? To);
public sealed record GetCommunityTenantStatusQuery(Guid TenantId, bool WithInterruptions = false) : IRequest<CommunityTenantStatus>;

/// <summary>Public content needs the current tenant status, not a subscription/quota calculation.</summary>
public sealed class GetCommunityTenantStatusQueryHandler(ITenantPolicyStore store, ITenantOperationsReader operations, TimeProvider clock)
    : IRequestHandler<GetCommunityTenantStatusQuery, CommunityTenantStatus>
{
    /// <summary>The newest ones are kept, so the answer stays small whatever the history holds.</summary>
    private const int MaxInterruptions = 100;

    public async Task<CommunityTenantStatus> Handle(GetCommunityTenantStatusQuery request, CancellationToken ct)
    {
        if (request.WithInterruptions)
        {
            var operation = await operations.OperationAsync(request.TenantId, ct);
            return Answer(operation?.Status, operation is null ? [] : Interruptions(operation).TakeLast(MaxInterruptions).ToArray(), operation?.LastClosedAt);
        }

        return Answer((await store.TenantAsync(request.TenantId, ct))?.Status, null);

        CommunityTenantStatus Answer(TenantStatus? status, IReadOnlyList<TenantInterruption>? interruptions, DateTimeOffset? lastClosedAt = null)
        {
            var at = clock.GetUtcNow();
            return new(request.TenantId, status?.ToString() ?? "NOT_FOUND", at, at.AddSeconds(10), interruptions, lastClosedAt);
        }
    }

    public static IReadOnlyList<TenantInterruption> Interruptions(TenantOperation operation)
    {
        var rows = new List<TenantInterruption>();
        DateTimeOffset? since = null;
        foreach (var change in operation.Changes)
            if (!change.Active)
                since ??= change.At;
            else if (since is { } from)
            {
                rows.Add(new(from, change.At));
                since = null;
            }

        if (since is { } current)
            rows.Add(new(current, null));
        // Not operating without a recorded start: nothing since the last return to work can be trusted.
        else if (operation.Status != TenantStatus.ACTIVE && operation.ActivatedAt is { } activated)
            rows.Add(new(rows.Count > 0 ? rows[^1].To!.Value : activated, null));
        return rows;
    }
}
